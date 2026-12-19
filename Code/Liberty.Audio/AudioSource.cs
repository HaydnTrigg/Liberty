namespace Liberty.Audio;

public abstract class AudioSource
{
    internal SoundInstance? Instance;

    public abstract void Describe(ref SoundSourceState state);

    protected internal abstract void InstanceStarted();

    protected internal abstract void InstanceReleased();
}
