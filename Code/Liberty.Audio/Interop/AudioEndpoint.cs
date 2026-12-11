using System;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Audio.Interop;

internal static unsafe class AudioEndpoint
{
    private static readonly Guid DeviceEnumeratorClass = new("bcde0395-e52f-467c-8e3d-c4579291692e");

    public static int MixChannels(out uint mask)
    {
        mask = 0;
        using DeviceEnumerator? enumerator = Com.Create<DeviceEnumerator>(DeviceEnumeratorClass, ClassContext.All);
        if (enumerator == null)
        {
            return 0;
        }
        using Device? device = enumerator.GetDefaultAudioEndpoint(DeviceEnumerator.Render, DeviceEnumerator.Console);
        using AudioClient? client = device?.Activate<AudioClient>(ClassContext.All);
        WaveFormatEx* format = null;
        if (client == null || client.GetMixFormat(&format) < 0 || format == null)
        {
            return 0;
        }
        int channels = format->Channels;
        if (format->FormatTag == WaveFormatEx.Extensible && format->ExtraSize >= sizeof(WaveFormatExtensible) - sizeof(WaveFormatEx))
        {
            mask = ((WaveFormatExtensible*)format)->ChannelMask;
        }
        Com.FreeTaskMemory(format);
        return channels;
    }

    private sealed class DeviceEnumerator(nint pointer) : ComObject(pointer), IComObject<DeviceEnumerator>
    {
        public static Guid Iid => new("a95664d2-9614-4f35-a746-de8db63617e6");

        public static DeviceEnumerator Wrap(nint pointer) => new(pointer);

        public const int Render = 0;

        public const int Console = 0;

        private const int GetDefaultAudioEndpointSlot = 4;

        public Device? GetDefaultAudioEndpoint(int dataFlow, int role)
        {
            nint device = 0;
            int result = ((delegate* unmanaged[Stdcall]<nint, int, int, nint*, int>)Method(GetDefaultAudioEndpointSlot))(
                Pointer, dataFlow, role, &device);
            return result >= 0 ? Com.Wrap<Device>(device) : null;
        }
    }

    private sealed class Device(nint pointer) : ComObject(pointer), IComObject<Device>
    {
        public static Guid Iid => new("d666063f-1587-4e43-81f1-b948e807363f");

        public static Device Wrap(nint pointer) => new(pointer);

        private const int ActivateSlot = 3;

        public T? Activate<T>(ClassContext context) where T : ComObject, IComObject<T>
        {
            Guid iid = T.Iid;
            nint result = 0;
            int status = ((delegate* unmanaged[Stdcall]<nint, Guid*, ClassContext, void*, nint*, int>)Method(ActivateSlot))(
                Pointer, &iid, context, null, &result);
            return status >= 0 ? Com.Wrap<T>(result) : null;
        }
    }

    private sealed class AudioClient(nint pointer) : ComObject(pointer), IComObject<AudioClient>
    {
        public static Guid Iid => new("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2");

        public static AudioClient Wrap(nint pointer) => new(pointer);

        private const int GetMixFormatSlot = 8;

        public int GetMixFormat(WaveFormatEx** format) =>
            ((delegate* unmanaged[Stdcall]<nint, WaveFormatEx**, int>)Method(GetMixFormatSlot))(Pointer, format);
    }
}
