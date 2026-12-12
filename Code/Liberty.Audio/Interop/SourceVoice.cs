using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Liberty.Audio.Interop;

internal sealed unsafe class SourceVoice(nint pointer) : XAudio2Voice(pointer)
{
    private const int StartSlot = DerivedSlot;
    private const int StopSlot = DerivedSlot + 1;
    private const int SubmitSourceBufferSlot = DerivedSlot + 2;
    private const int FlushSourceBuffersSlot = DerivedSlot + 3;
    private const int GetStateSlot = DerivedSlot + 6;
    private const int SetFrequencyRatioSlot = DerivedSlot + 7;

    private const int InvalidArgument = unchecked((int)0x80070057);

    public void Start(uint flags = 0, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)Method(StartSlot))(Pointer, flags, operationSet);

    public void Stop(uint flags = 0, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, uint, uint, int>)Method(StopSlot))(Pointer, flags, operationSet);

    public int SubmitSourceBuffer<T>(T[] samples, uint bytes, uint flags, uint playBegin, uint loopBegin, uint loopLength, uint loopCount)
        where T : unmanaged
    {
        if (bytes > (ulong)samples.Length * (ulong)sizeof(T))
        {
            return InvalidArgument;
        }
        XAudio2Buffer buffer = new()
        {
            Flags = flags,
            AudioBytes = bytes,
            AudioData = (byte*)Unsafe.AsPointer(ref MemoryMarshal.GetArrayDataReference(samples)),
            PlayBegin = playBegin,
            LoopBegin = loopBegin,
            LoopLength = loopLength,
            LoopCount = loopCount,
        };
        return ((delegate* unmanaged[Stdcall]<nint, XAudio2Buffer*, void*, int>)Method(SubmitSourceBufferSlot))(Pointer, &buffer, null);
    }

    public void FlushSourceBuffers() =>
        ((delegate* unmanaged[Stdcall]<nint, int>)Method(FlushSourceBuffersSlot))(Pointer);

    public VoiceState GetState(uint flags)
    {
        VoiceState state;
        ((delegate* unmanaged[Stdcall]<nint, VoiceState*, uint, void>)Method(GetStateSlot))(Pointer, &state, flags);
        return state;
    }

    public void SetFrequencyRatio(float ratio, uint operationSet = 0) =>
        ((delegate* unmanaged[Stdcall]<nint, float, uint, int>)Method(SetFrequencyRatioSlot))(Pointer, ratio, operationSet);
}
