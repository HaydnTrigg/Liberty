using System;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public static unsafe partial class Direct3D11
{
    public const uint SdkVersion = 7;

    public const int DriverTypeHardware = 1;

    public const int DriverTypeWarp = 5;

    public const uint CreateDeviceBgraSupport = 0x20;

    public const uint CreateDeviceDebug = 0x2;

    public const int FeatureLevel100 = 0xA000;

    public const int FeatureLevel101 = 0xA100;

    public const int FeatureLevel110 = 0xB000;

    public static int CreateDevice(int driverType, uint flags, ReadOnlySpan<int> featureLevels, out ID3D11Device? device, out int featureLevel,
        out ID3D11DeviceContext? context)
    {
        nint createdDevice = 0;
        nint createdContext = 0;
        int level = 0;
        int result;
        fixed (int* levels = featureLevels)
        {
            result = D3D11CreateDevice(null, driverType, 0, flags, levels, (uint)featureLevels.Length, SdkVersion, &createdDevice, &level,
                &createdContext);
        }
        device = Com.Wrap<ID3D11Device>(createdDevice);
        context = Com.Wrap<ID3D11DeviceContext>(createdContext);
        featureLevel = level;
        return result;
    }

    [LibraryImport("d3d11.dll")]
    private static partial int D3D11CreateDevice(void* adapter, int driverType, nint software, uint flags, int* featureLevels,
        uint featureLevelCount, uint sdkVersion, nint* device, int* featureLevel, nint* context);

    internal static void Pointers<T>(ReadOnlySpan<T?> objects, Span<nint> pointers) where T : ComObject
    {
        for (int index = 0; index < objects.Length; index++)
        {
            pointers[index] = objects[index]?.Pointer ?? 0;
        }
    }
}
