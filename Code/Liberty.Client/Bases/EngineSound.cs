using System;
using Liberty.Client.Common;
using Liberty.Engine.Scene;

namespace Liberty.Client.Bases;

public class EngineSound
{
    public virtual void Delete()
    {
        Stop();
        Instance = null;
    }

    public void Play(in IdString id)
    {
        PlayOptions parameters = new PlayOptions();
        parameters.Position = Instance?.Position ?? default;
        parameters.Loop = true;
        parameters.Is3d = true;
        Sound.Play(ArchetypeClient.IniSound.Find(id), parameters, ref Source, false);
    }

    public void Stop() => Source?.SetLoop(false);

    public void SetVolume(float volume) => Source?.SetVolume(volume);

    public void Update()
    {
        if (Instance != null && Source != null)
        {
            Source.SetPosition(Instance.Position);
        }
    }

    public EngineInstance? Instance
    {
        get => _instance;
        set
        {
            _instance?.Destroyed -= InstanceDestroyedHandler;
            _instance = EngineInstance.Live(value);
            _instance?.Destroyed += InstanceDestroyedHandler;
        }
    }

    private EngineInstance? _instance;

    public Sound.Source? Source;

    private Action<EngineInstance>? _instanceDestroyed;

    private Action<EngineInstance> InstanceDestroyedHandler => _instanceDestroyed ??= InstanceDestroyed;

    private void InstanceDestroyed(EngineInstance instance) => _instance = null;
}
