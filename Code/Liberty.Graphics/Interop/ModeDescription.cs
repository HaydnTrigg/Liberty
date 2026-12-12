using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct ModeDescription
{
    public uint Width;
    public uint Height;
    public Rational RefreshRate;
    public DxgiFormat Format;
    public uint ScanlineOrdering;
    public uint Scaling;
}
