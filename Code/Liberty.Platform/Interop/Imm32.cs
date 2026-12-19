using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

public static partial class Imm32
{
    public const uint StylePoint = 0x2;

    public const uint StyleExclude = 0x80;

    public const uint AssociateDefault = 0x10;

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

    [LibraryImport("imm32.dll")]
    public static partial nint ImmGetContext(nint window);

    [LibraryImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ImmReleaseContext(nint window, nint context);

    [LibraryImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ImmSetCompositionWindow(nint context, in CompositionForm form);

    [LibraryImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ImmSetCandidateWindow(nint context, in CandidateForm form);

    [LibraryImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool ImmAssociateContextEx(nint window, nint context, uint flags);
}
