using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct RawMouseInput
{
    public RawInputHeader Header;
    public RawMouse Mouse;
}
