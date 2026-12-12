using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct SampleDescription
{
    public uint Count;
    public uint Quality;
}
