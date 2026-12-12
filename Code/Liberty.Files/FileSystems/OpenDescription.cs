namespace Liberty.Files.FileSystems;

public sealed class OpenDescription(
    string? fileName,
    string? implementation = null,
    uint desiredAccess = OpenDescription.GenericRead,
    uint shareMode = OpenDescription.FileShareRead,
    uint creationDistribution = OpenDescription.OpenExisting,
    uint flagsAndAttributes = 0,
    nint findHandle = FileSystem.InvalidHandle)
{
    public const uint GenericRead = 0x80000000;
    public const uint GenericWrite = 0x40000000;
    public const uint FileShareRead = 1;
    public const uint OpenExisting = 3;

    public string? FileName { get; } = fileName;

    public string? Implementation { get; } = implementation;

    public uint DesiredAccess { get; } = desiredAccess;

    public uint ShareMode { get; } = shareMode;

    public uint CreationDistribution { get; } = creationDistribution;

    public uint FlagsAndAttributes { get; } = flagsAndAttributes;

    public nint FindHandle { get; } = findHandle;

    public OpenDescription WithImplementation(string? kind) =>
        new(FileName, kind, DesiredAccess, ShareMode, CreationDistribution, FlagsAndAttributes, FindHandle);
}
