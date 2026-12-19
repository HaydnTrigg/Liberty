using System;
using System.IO;
using Liberty.Files.Utf;

namespace Liberty.Files;

public static class DataFolder
{
    public static string Root { get; private set; } = "";

    public static void Open(string path) => Root = Directory.Exists(path) ? path.EndsWith('\\') ? path[..^1] : path : "";

    public static void Close() => Root = "";

    public static string Path(string? name) =>
        name == null ? "" :
        name.StartsWith('\\') || name.Length > 1 && name[1] == ':' ? name :
        Root.Length == 0 ? "" : System.IO.Path.Join(Root, name);

    public static string FullPath(string? name) => System.IO.Path.GetFullPath(System.IO.Path.Join(Root, name));

    public static bool Exists(string name) => System.IO.Path.Exists(Path(name));

    public static byte[]? ReadAllBytes(string? name)
    {
        try
        {
            return File.ReadAllBytes(Path(name));
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    public static UtfArchive? OpenArchive(string? name) => UtfArchive.Open(Path(name));
}
