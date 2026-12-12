using System.Runtime.InteropServices;

namespace Liberty.Graphics.Interop;

[StructLayout(LayoutKind.Sequential)]
internal unsafe struct SubresourceData
{
    public void* SystemMemory;
    public uint SystemMemoryPitch;
    public uint SystemMemorySlicePitch;
}
