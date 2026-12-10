using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct CompositionForm
{
    public uint Style;
    public Point CurrentPosition;
    public Rect Area;
}

[StructLayout(LayoutKind.Sequential)]
public struct CandidateForm
{
    public uint Index;
    public uint Style;
    public Point CurrentPosition;
    public Rect Area;
}

public static unsafe partial class Imm32
{
    public const uint StylePoint = 0x2;

    public const uint StyleExclude = 0x80;

    public const uint AssociateDefault = 0x10;

    [LibraryImport("imm32.dll")]
    public static partial nint ImmGetContext(nint window);

    [LibraryImport("imm32.dll")]
    public static partial int ImmReleaseContext(nint window, nint context);

    [LibraryImport("imm32.dll")]
    public static partial int ImmSetCompositionWindow(nint context, CompositionForm* form);

    [LibraryImport("imm32.dll")]
    public static partial int ImmSetCandidateWindow(nint context, CandidateForm* form);

    [LibraryImport("imm32.dll")]
    public static partial int ImmAssociateContextEx(nint window, nint context, uint flags);
}
