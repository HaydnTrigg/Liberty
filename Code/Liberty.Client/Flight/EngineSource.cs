using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class EngineSource : Sound.Source3D
{
    public void Play() => base.PlayFrom(Sound, 0);

    public ArchetypeClient.SoundArchetype Sound;

    public EngineSource(ArchetypeClient.SoundArchetype sound)
    {
        this.Sound = sound;
        sound.AddRef();
    }

    public override void Delete()
    {
        base.Stop();
        Sound.Release();
        base.Delete();
    }

    internal static EngineSource? Create(in IdString name)
    {
        if (!name.IsEmpty())
        {
            if (ArchetypeClient.IniSound.Find(name) is { } sound)
            {
                return new EngineSource(sound);
            }
        }
        return null;
    }
}
