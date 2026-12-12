using System.Runtime.InteropServices;

namespace Liberty.Platform.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct RawMouse
{
    public ushort Flags;
    private readonly ushort alignment;
    public ushort ButtonFlags;
    public short ButtonData;
    public uint RawButtons;
    public int LastX;
    public int LastY;
    public uint ExtraInformation;
}
