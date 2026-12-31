namespace Zidimi.DownloadManager.ViewModels;

/// <summary>Tabs of the details panel under the download list.</summary>
public enum DetailTab
{
    General,
    Progress,
    Files,
    Log
}

/// <summary>Bandwidth preset picked from the status bar (Cao / Vừa / Chậm).</summary>
public enum BandwidthMode
{
    High,
    Medium,
    Low
}
