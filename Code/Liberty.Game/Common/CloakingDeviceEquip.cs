namespace Liberty.Game.Common;

public class CloakingDeviceEquip : AttachedEquip
{
    public float Timer;
    public bool Cloaking;
    public bool Cloaked;

    public CloakingDeviceEquip(EquippedObject? owner, ushort id, Archetype.CloakingDevice? archetype, bool temporary) : base(EquipType.CloakingDevice, owner, id, archetype, temporary)
    {
        Cloaking = false;
        Cloaked = false;
        ActivateOwn(true);
        Timer = CloakingDeviceArchetype()!.CloakoutTime;
    }

    protected override void Destruct()
    {
        base.Destroy();
        base.Destruct();
    }

    public Archetype.CloakingDevice? CloakingDeviceArchetype()
    {
        return (Archetype.CloakingDevice?)archetype;
    }

    public float CloakPercent()
    {
        if (Cloaking == Cloaked)
        {
            return Cloaked ? 1.0f : 0.0f;
        }
        if (Cloaking)
        {
            float cloakOutTime = CloakingDeviceArchetype()!.CloakoutTime;
            float percent = 1.0f;
            if (cloakOutTime > 0.001)
            {
                percent = Timer / cloakOutTime;
            }
            return percent;
        }
        float cloakInTime = CloakingDeviceArchetype()!.CloakinTime;
        float uncloakedPercent = 0.0f;
        if (cloakInTime > 0.001)
        {
            uncloakedPercent = Timer / cloakInTime;
        }
        return (float)(1.0 - uncloakedPercent);
    }

    public override bool Update(float delta, UpdateFlags flags)
    {
        if (!IsDestroyed() && Cloaking != Cloaked)
        {
            float duration = Cloaking ? CloakingDeviceArchetype()!.CloakoutTime : CloakingDeviceArchetype()!.CloakinTime;
            Timer += delta;
            if (Timer > duration)
            {
                Cloaked = Cloaking;
                Timer = 0.0f;
            }
            if (Owner != null)
            {
                Owner.CloakPercentage = CloakPercent();
            }
        }
        return base.Update(delta, flags);
    }

    public override bool Activate(bool activate)
    {
        return ActivateOwn(activate);
    }

    private bool ActivateOwn(bool activate)
    {
        if (IsActive() == activate)
        {
            return activate;
        }
        bool result = base.Activate(activate);
        if (Cloaking != Active)
        {
            if (Cloaking == Cloaked)
            {
                Cloaking = Active;
                Timer = 0.0f;
            }
            else
            {
                float percent = CloakPercent();
                if (Cloaking)
                {
                    Timer = (float)((1.0 - percent) * CloakingDeviceArchetype()!.CloakinTime);
                }
                else
                {
                    Timer = percent * CloakingDeviceArchetype()!.CloakoutTime;
                }
                Cloaking = Active;
            }
        }
        return result;
    }
}
