using Liberty.Client.Common;
using Liberty.Files.Ini;

namespace Liberty.Client.Flight;

public class StartCameraParticlesAction : ClientFuseAction
{
    public StartCameraParticlesAction() => LoadedEffect = null;

    public override FuseAction Clone()
    {
        StartCameraParticlesAction action = new StartCameraParticlesAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    protected IdString Effect = new();
    protected EffectArchetype? LoadedEffect;

    public override bool Read(IniReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ReadFuseActionValue(ini) && ini.IsValue("effect"))
            {
                Effect = new IdString(ini.Value);
            }
        }
        return true;
    }

    protected virtual void CopyArchetypeProperties(StartCameraParticlesAction source)
    {
        base.CopyArchetypeProperties(source);
        Effect = source.Effect;
    }

    public override void Trigger(ObjectId id, ushort subObject)
    {
        if (!IsTriggered())
        {
            CreateEffectFactory.Camera.Create(Effect, Owner.GetTransform(), new Vector(0.0f, 0.0f, 0.0f), null);
        }
        base.Trigger(id, subObject);
    }

    public override void Untrigger(ushort subObject)
    {
        base.Untrigger(subObject);
        if (TriggeredSubObjects.Count == 0)
        {
            Triggered = false;
        }
    }

    public override int Load()
    {
        LoadedEffect = EffectArchetype.Find(Effect.Id);
        LoadedEffect?.AddRef();
        return base.Load();
    }

    public override int Unload()
    {
        LoadedEffect?.Release();
        return base.Unload();
    }
}
