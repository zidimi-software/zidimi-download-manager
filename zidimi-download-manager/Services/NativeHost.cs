using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Headless native-messaging host mode. The browser launches the GUI executable
/// with its extension origin as an argument; this class reads length-prefixed
/// JSON from stdin and forwards every request to the GUI instance over a named
/// pipe, starting the GUI first when it is not running.
/// </summary>
public static class NativeHost
{
    private static readonly TimeSpan QuickPingAttempts = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(15);

    public static async Task<int> RunAsync()
    {
        try
        {
            await using var stdin = Console.OpenStandardInput();
            await using var stdout = Console.OpenStandardOutput();

            while (true)
            {
                var line = await NativeMessagingFrame.ReadAsync(stdin).ConfigureAwait(false);

                if (line is null)
                {
                    return 0;
                }

                var response = await HandleAsync(line).ConfigureAwait(false);
                await NativeMessagingFrame.WriteAsync(stdout, response).ConfigureAwait(false);
            }
        }
        catch (Exception exception)
        {
            try
            {
                await using var stdout = Console.OpenStandardOutput();
                await NativeMessagingFrame
                    .WriteAsync(stdout, JsonSerializer.Serialize(new InteropResponse { Ok = false, Error = exception.Message }))
                    .ConfigureAwait(false);
            }
            catch
            {
                // stdout is gone; the browser has disconnected.
            }

            return 1;
        }
    }

    private static async Task<string> HandleAsync(string line)
    {
        InteropRequest? request;

        try
        {
            request = JsonSerializer.Deserialize<InteropRequest>(line, InteropJson.Options);
        }
        catch (JsonException)
        {
            request = null;
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Type))
        {
            return Fail("Invalid request.");
        }

        switch (request.Type)
        {
            case "ping":
                return JsonSerializer.Serialize(new InteropResponse { Ok = true, Version = AppInterop.AppVersion }, InteropJson.Options);
            case "add":
                return string.IsNullOrWhiteSpace(request.Url) || !AppInterop.IsValidHttpUrl(request.Url)
                    ? Fail("A valid http(s) url is required.")
                    : await ForwardToAppAsync(request).ConfigureAwait(false);
            case "open":
                return await ForwardToAppAsync(request).ConfigureAwait(false);
            default:
                return Fail($"Unknown request type '{request.Type}'.");
        }
    }

    private static async Task<string> ForwardToAppAsync(InteropRequest request)
    {
        if (!await EnsureAppRunningAsync().ConfigureAwait(false))
        {
            return Fail("Zidimi is not running and could not be started.");
        }

        try
        {
            return await ExchangeAsync(request).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            return Fail(exception.Message);
        }
    }

    /// <summary>Sends the request to the GUI instance and returns its serialized reply.</summary>
    private static async Task<string> ExchangeAsync(InteropRequest request)
    {
        await using var pipe = new NamedPipeClientStream(".", AppInterop.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(2000).ConfigureAwait(false);

        using var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
        await using var writer = new StreamWriter(pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 1024, leaveOpen: true) { AutoFlush = true };

        await writer.WriteLineAsync(JsonSerializer.Serialize(request, InteropJson.Options)).ConfigureAwait(false);

        string? line;

        using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
        {
            try
            {
                line = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Fail("Zidimi did not respond in time.");
            }
        }

        return line ?? Fail("Zidimi did not respond.");
    }

    private static async Task<bool> EnsureAppRunningAsync()
    {
        // GUI already up?
        if (await PingUntilAsync(QuickPingAttempts).ConfigureAwait(false))
        {
            return true;
        }

        // Serialise launch attempts so concurrent host processes start one GUI.
        using (var guard = new Mutex(initiallyOwned: true, @"Local\zidimi-dm-launch", out var acquired))
        {
            try
            {
                if (acquired && !await PingUntilAsync(TimeSpan.FromMilliseconds(400)).ConfigureAwait(false))
                {
                    LaunchApp();
                }
            }
            finally
            {
                if (acquired)
                {
                    guard.ReleaseMutex();
                }
            }
        }

        return await PingUntilAsync(StartupWait).ConfigureAwait(false);
    }

    private static void LaunchApp()
    {
        var path = Environment.ProcessPath;

        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception)
        {
            // PingUntilAsync reports the failure if the GUI never comes up.
        }
    }

    private static async Task<bool> PingUntilAsync(TimeSpan window)
    {
        var deadline = DateTime.UtcNow + window;

        while (DateTime.UtcNow < deadline)
        {
            try
            {
                await using var pipe = new NamedPipeClientStream(".", AppInterop.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                await pipe.ConnectAsync(250).ConfigureAwait(false);

                using var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
                await using var writer = new StreamWriter(pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 1024, leaveOpen: true) { AutoFlush = true };

                await writer.WriteLineAsync(
                    JsonSerializer.Serialize(new InteropRequest { Type = "ping" }, InteropJson.Options)).ConfigureAwait(false);

                string? line;

                using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
                {
                    try
                    {
                        line = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        line = null;
                    }
                }

                if (line is not null && line.Contains("\"ok\":true", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch (Exception)
            {
                // Not up yet; retry until the window closes.
            }

            await Task.Delay(200).ConfigureAwait(false);
        }

        return false;
    }

    private static string Fail(string error) =>
        JsonSerializer.Serialize(new InteropResponse { Ok = false, Error = error }, InteropJson.Options);
}
