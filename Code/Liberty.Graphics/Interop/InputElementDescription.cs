using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct InputElementDescription
{
    public byte* SemanticName;
    public uint SemanticIndex;
    public DxgiFormat Format;
    public uint InputSlot;
    public uint AlignedByteOffset;
    public uint InputSlotClass;
    public uint InstanceDataStepRate;
}
