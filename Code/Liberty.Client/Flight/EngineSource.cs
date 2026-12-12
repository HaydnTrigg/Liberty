using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class EngineSource : Sound.Source3D
{
    public void Play()
    {
        base.PlayFrom(Sound, 0);
    }

    public ArchetypeClient.SoundArchetype? Sound;

    public EngineSource(ArchetypeClient.SoundArchetype? sound)
    {
        this.Sound = sound;
        sound!.AddRef();
    }

    protected override void Destruct()
    {
        base.Stop();
        Sound!.Release();
        base.Destruct();
    }

    internal static EngineSource? Create(in IdString name)
    {
        if (!name.IsEmpty())
        {
            ArchetypeClient.SoundArchetype? sound = ArchetypeClient.IniSound.Find(name);
            if (sound != null)
            {
                return new EngineSource(sound);
            }
        }
        return null;
    }
}
