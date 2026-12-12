using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class EngineSound
{
    protected virtual void Destruct()
    {
        Stop();
    }

    public void Delete() => Destruct();

    public void Play(in IdString id)
    {
        PlayOptions parameters = new PlayOptions();
        parameters.Position = EngineHost.Engine.GetPosition(Instance);
        parameters.Loop = true;
        parameters.Is3d = true;
        Sound.Play(ArchetypeClient.IniSound.Find(id), parameters, ref Source, false);
    }

    public void Stop()
    {
        if (Source != null)
        {
            Source.SetLoop(false);
        }
    }

    public void SetVolume(float volume)
    {
        if (Source != null)
        {
            Source.SetVolume(volume);
        }
    }

    public void Update()
    {
        if (Instance != -1 && Source != null)
        {
            Source.SetPosition(EngineHost.Engine.GetPosition(Instance));
        }
    }

    public int Instance = -1;

    public Sound.Source? Source;
}
