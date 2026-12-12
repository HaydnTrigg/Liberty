using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct CandidateForm
{
    public uint Index;
    public uint Style;
    public Point CurrentPosition;
    public Rect Area;
}
