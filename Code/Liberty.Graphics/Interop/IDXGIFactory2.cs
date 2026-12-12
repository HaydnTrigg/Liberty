using System;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed unsafe class IDXGIFactory2(nint pointer) : ComObject(pointer), IComObject<IDXGIFactory2>
{
    public static Guid Iid { get; } = new("50c83a1c-e072-4c48-87b0-3630fa36a6d0");

    public static IDXGIFactory2 Wrap(nint pointer) => new(pointer);

    public const uint NoWindowChanges = 0x1;

    public const uint NoAltEnter = 0x2;

    public void MakeWindowAssociation(nint window, uint flags) =>
        ((delegate* unmanaged[Stdcall]<nint, nint, uint, int>)Method(8))(Pointer, window, flags);

    public int CreateSwapChainForHwnd(ComObject device, nint window, in SwapChainDescription description, out IDXGISwapChain1? swapChain)
    {
        nint created = 0;
        int result;
        fixed (SwapChainDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, nint, nint, SwapChainDescription*, void*, void*, nint*, int>)Method(15))(
                Pointer, device.Pointer, window, values, null, null, &created);
        }
        swapChain = Com.Wrap<IDXGISwapChain1>(created);
        return result;
    }
}
