using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
public struct BufferDescription
{
    public uint ByteWidth;
    public Usage Usage;
    public BindFlags BindFlags;
    public CpuAccessFlags CpuAccessFlags;
    public uint MiscFlags;
    public uint StructureByteStride;
}
