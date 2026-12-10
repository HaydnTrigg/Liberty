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
        using ComPtr<DeviceEnumerator> enumerator = Com.CreateInstance<DeviceEnumerator>(DeviceEnumeratorClass, ClassContext.All);
        if (enumerator.IsNull)
        {
            return 0;
        }
        Device* devicePointer = null;
        if (enumerator.Pointer->GetDefaultAudioEndpoint(DeviceEnumerator.Render, DeviceEnumerator.Console, &devicePointer) < 0)
        {
            return 0;
        }
        using ComPtr<Device> device = new(devicePointer);
        Guid clientIid = AudioClient.Iid;
        AudioClient* clientPointer = null;
        if (device.Pointer->Activate(&clientIid, ClassContext.All, null, (void**)&clientPointer) < 0)
        {
            return 0;
        }
        using ComPtr<AudioClient> client = new(clientPointer);
        WaveFormatEx* format = null;
        if (client.Pointer->GetMixFormat(&format) < 0 || format == null)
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

    [StructLayout(LayoutKind.Sequential)]
    private struct DeviceEnumerator : IComInterface
    {
        public void** Vtable;

        public static Guid Iid => new("a95664d2-9614-4f35-a746-de8db63617e6");

        public const int Render = 0;

        public const int Console = 0;

        private const int GetDefaultAudioEndpointSlot = 4;

        public int GetDefaultAudioEndpoint(int dataFlow, int role, Device** device)
        {
            fixed (DeviceEnumerator* self = &this)
            {
                return ((delegate* unmanaged[Stdcall]<DeviceEnumerator*, int, int, Device**, int>)Com.Method(self, GetDefaultAudioEndpointSlot))(
                    self, dataFlow, role, device);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Device : IComInterface
    {
        public void** Vtable;

        public static Guid Iid => new("d666063f-1587-4e43-81f1-b948e807363f");

        private const int ActivateSlot = 3;

        public int Activate(Guid* iid, ClassContext context, void* parameters, void** result)
        {
            fixed (Device* self = &this)
            {
                return ((delegate* unmanaged[Stdcall]<Device*, Guid*, ClassContext, void*, void**, int>)Com.Method(self, ActivateSlot))(
                    self, iid, context, parameters, result);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AudioClient : IComInterface
    {
        public void** Vtable;

        public static Guid Iid => new("1cb9ad4c-dbfa-4c32-b178-c2f568a703b2");

        private const int GetMixFormatSlot = 8;

        public int GetMixFormat(WaveFormatEx** format)
        {
            fixed (AudioClient* self = &this)
            {
                return ((delegate* unmanaged[Stdcall]<AudioClient*, WaveFormatEx**, int>)Com.Method(self, GetMixFormatSlot))(self, format);
            }
        }
    }
}
