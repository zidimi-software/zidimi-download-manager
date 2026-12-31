using System.IO.Pipes;
using System.Text.Json;

namespace Zidimi.DownloadManager.Services;

/// <summary>
/// Named-pipe server hosted by the GUI instance. Host-mode processes (spawned
/// by the browser) connect and relay one JSON request per connection.
/// </summary>
public sealed class InterprocessServer(Func<InteropRequest, InteropResponse> handler)
{
    private const int MaxLineBytes = 64 * 1024;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            var pipe = new NamedPipeServerStream(
                AppInterop.PipeName,
                PipeDirection.InOut,
                NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);

            try
            {
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                pipe.Dispose();
                break;
            }
            catch (Exception)
            {
                // A stale client can make WaitForConnection fail; recycle and retry.
                pipe.Dispose();
                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
                continue;
            }

            _ = Task.Run(() => ServeAsync(pipe, cancellationToken), cancellationToken);
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(pipe, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
            using var writer = new StreamWriter(pipe, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), bufferSize: 1024, leaveOpen: true) { AutoFlush = true };

            while (pipe.IsConnected && !cancellationToken.IsCancellationRequested)
            {
                var line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);

                if (line is null)
                {
                    break;
                }

                if (line.Length > MaxLineBytes)
                {
                    break;
                }

                var response = Handle(line);
                await writer.WriteLineAsync(response).ConfigureAwait(false);
                break;
            }
        }
        catch (Exception)
        {
            // Client disconnected mid-handshake; nothing to answer.
        }
        finally
        {
            pipe.Dispose();
        }
    }

    private string Handle(string line)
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

        try
        {
            var response = handler(request);
            return JsonSerializer.Serialize(response, InteropJson.Options);
        }
        catch (Exception exception)
        {
            return Fail(exception.Message);
        }
    }

    private static string Fail(string error) =>
        JsonSerializer.Serialize(new InteropResponse { Ok = false, Error = error }, InteropJson.Options);
}
