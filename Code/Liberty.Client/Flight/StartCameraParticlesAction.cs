using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class StartCameraParticlesAction : ClientFuseAction
{
    public StartCameraParticlesAction()
    {
        LoadedEffect = null;
    }

    public override FuseAction Clone()
    {
        StartCameraParticlesAction action = new StartCameraParticlesAction();
        action.CopyArchetypeProperties(this);
        return action;
    }

    protected IdString Effect = new();
    protected EffectArchetype? LoadedEffect;

    public override bool Read(IniFileReader ini)
    {
        while (ini.ReadValue())
        {
            if (!ReadFuseActionValue(ini) && ini.IsValue("effect"))
            {
                Effect = new IdString(ini.GetValueString());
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
        if (LoadedEffect != null)
        {
            LoadedEffect.AddRef();
        }
        return base.Load();
    }

    public override int Unload()
    {
        if (LoadedEffect != null)
        {
            LoadedEffect.Release();
        }
        return base.Unload();
    }
}
