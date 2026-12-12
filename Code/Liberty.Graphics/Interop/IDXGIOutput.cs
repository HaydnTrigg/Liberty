using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed unsafe class IDXGIOutput(nint pointer) : ComObject(pointer), IComObject<IDXGIOutput>
{
    public static Guid Iid { get; } = new("ae02eedb-c735-4690-8d52-5a8dc20213aa");

    public static IDXGIOutput Wrap(nint pointer) => new(pointer);

    public ModeDescription[]? GetDisplayModeList(DxgiFormat format, uint flags)
    {
        uint count = 0;
        if (((delegate* unmanaged[Stdcall]<nint, DxgiFormat, uint, uint*, ModeDescription*, int>)Method(8))(Pointer, format, flags, &count, null) < 0 ||
            count == 0)
        {
            return null;
        }
        ModeDescription[] modes = new ModeDescription[count];
        fixed (ModeDescription* list = modes)
        {
            if (((delegate* unmanaged[Stdcall]<nint, DxgiFormat, uint, uint*, ModeDescription*, int>)Method(8))(Pointer, format, flags, &count, list) < 0)
            {
                return null;
            }
        }
        return count < modes.Length ? modes[..(int)count] : modes;
    }
}
