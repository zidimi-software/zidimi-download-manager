using System.Collections.Frozen;
using DownloadCategory = Zidimi.DownloadManager.Models.DownloadCategory;

namespace Zidimi.DownloadManager.Services;

public static class CategoryResolver
{
    private static readonly FrozenDictionary<string, DownloadCategory> ExtensionMap =
        new Dictionary<string, DownloadCategory>(StringComparer.OrdinalIgnoreCase)
        {
            // Video
            ["mp4"] = DownloadCategory.Video,
            ["mkv"] = DownloadCategory.Video,
            ["avi"] = DownloadCategory.Video,
            ["mov"] = DownloadCategory.Video,
            ["wmv"] = DownloadCategory.Video,
            ["flv"] = DownloadCategory.Video,
            ["webm"] = DownloadCategory.Video,
            ["m4v"] = DownloadCategory.Video,
            ["mpg"] = DownloadCategory.Video,
            ["mpeg"] = DownloadCategory.Video,
            ["3gp"] = DownloadCategory.Video,
            ["ts"] = DownloadCategory.Video,
            ["vob"] = DownloadCategory.Video,

            // Music
            ["mp3"] = DownloadCategory.Music,
            ["wav"] = DownloadCategory.Music,
            ["flac"] = DownloadCategory.Music,
            ["aac"] = DownloadCategory.Music,
            ["ogg"] = DownloadCategory.Music,
            ["wma"] = DownloadCategory.Music,
            ["m4a"] = DownloadCategory.Music,
            ["opus"] = DownloadCategory.Music,
            ["mid"] = DownloadCategory.Music,
            ["midi"] = DownloadCategory.Music,

            // Documents
            ["pdf"] = DownloadCategory.Documents,
            ["doc"] = DownloadCategory.Documents,
            ["docx"] = DownloadCategory.Documents,
            ["xls"] = DownloadCategory.Documents,
            ["xlsx"] = DownloadCategory.Documents,
            ["ppt"] = DownloadCategory.Documents,
            ["pptx"] = DownloadCategory.Documents,
            ["txt"] = DownloadCategory.Documents,
            ["rtf"] = DownloadCategory.Documents,
            ["odt"] = DownloadCategory.Documents,
            ["ods"] = DownloadCategory.Documents,
            ["odp"] = DownloadCategory.Documents,
            ["csv"] = DownloadCategory.Documents,
            ["md"] = DownloadCategory.Documents,
            ["epub"] = DownloadCategory.Documents,
            ["mobi"] = DownloadCategory.Documents,
            ["chm"] = DownloadCategory.Documents,

            // Programs
            ["exe"] = DownloadCategory.Programs,
            ["msi"] = DownloadCategory.Programs,
            ["msix"] = DownloadCategory.Programs,
            ["appx"] = DownloadCategory.Programs,
            ["bat"] = DownloadCategory.Programs,
            ["cmd"] = DownloadCategory.Programs,
            ["ps1"] = DownloadCategory.Programs,
            ["apk"] = DownloadCategory.Programs,
            ["jar"] = DownloadCategory.Programs,
            ["dmg"] = DownloadCategory.Programs,
            ["deb"] = DownloadCategory.Programs,
            ["rpm"] = DownloadCategory.Programs,

            // Archives
            ["zip"] = DownloadCategory.Archives,
            ["rar"] = DownloadCategory.Archives,
            ["7z"] = DownloadCategory.Archives,
            ["tar"] = DownloadCategory.Archives,
            ["gz"] = DownloadCategory.Archives,
            ["bz2"] = DownloadCategory.Archives,
            ["xz"] = DownloadCategory.Archives,
            ["zst"] = DownloadCategory.Archives,
            ["iso"] = DownloadCategory.Archives,
            ["cab"] = DownloadCategory.Archives,

            // Torrent
            ["torrent"] = DownloadCategory.Torrent,

            // Images
            ["jpg"] = DownloadCategory.Images,
            ["jpeg"] = DownloadCategory.Images,
            ["png"] = DownloadCategory.Images,
            ["gif"] = DownloadCategory.Images,
            ["bmp"] = DownloadCategory.Images,
            ["webp"] = DownloadCategory.Images,
            ["svg"] = DownloadCategory.Images,
            ["ico"] = DownloadCategory.Images,
            ["tif"] = DownloadCategory.Images,
            ["tiff"] = DownloadCategory.Images,
            ["heic"] = DownloadCategory.Images,
            ["psd"] = DownloadCategory.Images
        }.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);

    public static DownloadCategory FromFileName(string fileName)
    {
        var extension = Path.GetExtension(fileName)?.TrimStart('.');

        return string.IsNullOrEmpty(extension)
            ? DownloadCategory.Others
            : ExtensionMap.GetValueOrDefault(extension, DownloadCategory.Others);
    }

    public static string GetIconKey(DownloadCategory category) => category switch
    {
        DownloadCategory.Video => "Icon.File.Video.Outline",
        DownloadCategory.Music => "Icon.Media.Music.Outline",
        DownloadCategory.Documents => "Icon.File.Text",
        DownloadCategory.Programs => "Icon.Hardware.Cpu.Outline",
        DownloadCategory.Archives => "Icon.Content.Archive.Outline",
        DownloadCategory.Images => "Icon.File.Image.Outline",
        DownloadCategory.Torrent => "Icon.Action.Download",
        _ => "Icon.Action.File.Outline"
    };

    public static string GetTargetDirectory(
        DownloadCategory category,
        string baseFolder,
        Zidimi.DownloadManager.Models.AppSettings settings)
    {
        if (!settings.OrganizeByCategoryFolders)
        {
            return baseFolder;
        }

        var customPath = category switch
        {
            DownloadCategory.Video => settings.VideoFolder,
            DownloadCategory.Music => settings.MusicFolder,
            DownloadCategory.Documents => settings.DocumentsFolder,
            DownloadCategory.Programs => settings.ProgramsFolder,
            DownloadCategory.Archives => settings.ArchivesFolder,
            DownloadCategory.Images => settings.ImagesFolder,
            DownloadCategory.Torrent => settings.TorrentFolder,
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(customPath))
        {
            return customPath;
        }

        var subfolderName = category switch
        {
            DownloadCategory.Video => "Video",
            DownloadCategory.Music => "Music",
            DownloadCategory.Documents => "Documents",
            DownloadCategory.Programs => "Programs",
            DownloadCategory.Archives => "Compressed",
            DownloadCategory.Images => "Images",
            DownloadCategory.Torrent => "Torrent",
            _ => "Others"
        };

        return Path.Combine(baseFolder, subfolderName);
    }

    public static string GetExtensionsForCategory(DownloadCategory category) => category switch
    {
        DownloadCategory.Video => "mp4, mkv, avi, mov, wmv, flv, webm, m4v, ts",
        DownloadCategory.Music => "mp3, wav, flac, aac, ogg, wma, m4a, opus",
        DownloadCategory.Documents => "pdf, doc, docx, xls, xlsx, ppt, pptx, txt, epub",
        DownloadCategory.Programs => "exe, msi, msix, apk, bat, cmd, ps1, jar, iso",
        DownloadCategory.Archives => "zip, rar, 7z, tar, gz, bz2, xz, zst",
        DownloadCategory.Images => "jpg, jpeg, png, gif, bmp, webp, svg, ico, psd",
        DownloadCategory.Torrent => "torrent",
        _ => "*"
    };
}
