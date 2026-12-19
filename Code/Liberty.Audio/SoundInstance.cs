using System;

namespace Liberty.Audio;

internal sealed class SoundInstance(AudioSource source, SoundArchetype archetype, Voice voice) : IDisposable
{
    public AudioSource Source { get; } = source;

    public int SourceIndex;

    public SoundArchetype Archetype { get; } = archetype;

    public Voice Voice { get; } = voice;

    public bool Playing;

    public uint StartTime;

    public float FrequencyRatio = 1.0f;
    public float Pan;

    public SoundEmitter Emitter = new() { MuteAtMaxDistance = archetype.MutesAtMaxDistance };

    public void Dispose() => Voice.Dispose();
}
