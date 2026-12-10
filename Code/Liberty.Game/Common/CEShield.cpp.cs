
namespace Liberty.Game.Common;
using static Liberty.Game.Common.CEShield_cpp;

public partial class CEShieldIntruderChecker : PhySys.CObjectCB
{
    protected virtual void Destruct()
    {
        if (phantom != null)
        {
            PhySys.DestroyPhantom(phantom);
        }
    }

    public void Delete() => Destruct();

    public void detach()
    {
        intruders = -1;
        PhySys.DestroyPhantom(phantom);
        phantom = null;
    }

    public virtual void enter(CObject? arg0)
    {
        intruders++;
    }

    public virtual void leave(CObject? arg0)
    {
        intruders--;
    }

    public object? phantom = null;
    public int intruders = -1;
}

public partial class CEShieldIntruderChecker
{
    public void attach(CEShield? shield)
    {
        if (phantom != null)
        {
            detach();
        }
        if (shield == null)
        {
            return;
        }
        CObject? owner = shield.GetPhysicsOwner();
        if (owner == null)
        {
            return;
        }
        PhySys.PhantomParms parms = new();
        parms.collisionGroup = PhySys.GetCollisionGroup(owner)!;
        parms.system = owner.system;
        shield.GetConnectionPosition(ref parms.position, ref parms.orientation);
        parms.callback = this;
        parms.fullCollision = true;

        global::Liberty.Engine.Scene.PartName name = DALib.Engine.GetInstancePartName(shield.GetRootIndex());
        PhyArch.Part? part = shield.AttachedEquipArch()!.get_phy_part(name.Crc);
        if (part != null)
        {
            PhySys.CreatePhantom(parms, part, ref phantom);
            PhySys.AttachPhantom(owner, phantom);
            intruders = 0;
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Couldn't find shield geometry for shield intruder-checker: %s.",
                "Common/CEShield.cpp", 96, owner.get_archetype()!.archID.get_string());
        }
    }
}

public static partial class ShieldEquipConsts
{
}

public partial class CEShield
{
    public CEShield(CEqObj? owner, ushort id, Archetype.Shield? archetype, bool temporary) : base(SHIELD_TYPE, owner, id, archetype, temporary)
    {
        online = false;
        hitPoints = 0.0f;
        rebuildTime = 0.0;
        shieldGenArch = null;
        offlineThreshold = 0.0f;
        offlineRebuildTime = 0.0f;
        maxHitPoints = 0.0f;
        intruderChecker = null;
        fate = DamageEntry.SubObjFate.SOF_DISAPPEAR;
        Activate(true);
    }

    protected override void Destruct()
    {
        Destroy();
        base.Destruct();
    }

    public Archetype.Shield? ShieldArch()
    {
        return (Archetype.Shield?)archetype;
    }

    public new static CEShield? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == SHIELD_TYPE)
        {
            return (CEShield)equip;
        }
        return null;
    }

    public override void SetFate(DamageEntry.SubObjFate arg0)
    {
    }

    public override bool IsFunctioning()
    {
        return base.IsFunctioning() && online;
    }

    public override bool Update(float delta, uint flags)
    {
        if (!IsFunctioning() && IsActive() && CanActivate())
        {
            Notify(INotify.Event.UPDATE_SHIELD_HEALTH, null);
            Activate_Internal(true);
        }
        return base.Update(delta, flags);
    }

    public override void Destroy()
    {
        foreach (var generator in generators)
        {
            generator!.shield = null;
        }
        generators.clear();
        if (intruderChecker != null)
        {
            intruderChecker.Delete();
        }
        intruderChecker = null;
        base.Destroy();
    }

    public override bool Activate(bool on)
    {
        base.Activate(on);
        if (!IsActive())
        {
            Activate_Internal(false);
            return false;
        }
        if (CanActivate())
        {
            Activate_Internal(true);
        }
        return true;
    }

    public override void SetHitPoints(float hit_pts)
    {
        if (hit_pts > maxHitPoints)
        {
            hit_pts = maxHitPoints;
        }
        hitPoints = hit_pts;
        if (IsFunctioning())
        {
            if (GetOfflineThreshold() >= GetRelativeHealth())
            {
                Notify(INotify.Event.SHIELD_OFFLINE, null);
                rebuildTime = GetOfflineRebuildTime() + Timing.GetGlobalTime();
                Activate_Internal(false);
            }
        }
        else if (IsActive() && CanActivate())
        {
            Notify(INotify.Event.UPDATE_SHIELD_HEALTH, null);
            Activate_Internal(true);
        }
    }

    public override bool Connect(string? hardpoint)
    {
        bool result = base.Connect(hardpoint);
        if (result)
        {
            CObject? @object = attachment!.GetPhysicsOwner();
            @object!.flag_part_as_shield(@object.inst_to_part(attachment.GetRootIndex()));
            attachment.EnableCollisions(online);
            AttachIntruderChecker();

            int root = attachment.GetRootIndex();
            Vector center = default;
            float radius = attachment.GetPhysicsOwner()!.get_physical_radius_r(ref center);
            center = DALib.Engine.GetTransform(root).InverseRotateTranslate(center);
            DALib.Engine.SetInstanceBoundingSphere(root, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, radius, center);
        }
        return result;
    }

    protected override void Disconnect()
    {
        DestroyIntruderChecker();
        base.Disconnect();
    }

    protected internal void AddGen(CEShieldGenerator? generator)
    {
        Archetype.ShieldGenerator? arch = generator!.ShieldGenArch();
        if (shieldGenArch == null || shieldGenArch.toughness < arch!.toughness)
        {
            shieldGenArch = arch;
        }
        int count = generators.size();
        offlineThreshold = (count * offlineThreshold + arch!.offlineThreshold) / (count + 1);
        if (arch.offlineRebuildTime > offlineRebuildTime)
        {
            offlineRebuildTime = arch.offlineRebuildTime;
        }
        float capacity = arch.maxCapacity;
        maxHitPoints += capacity;
        SetHitPoints(GetHitPoints() + capacity);
        generators.push_back(generator);
        Update(0.0f, 0);
    }

    protected internal void RemGen(CEShieldGenerator? generator)
    {
        Archetype.ShieldGenerator? old_arch = shieldGenArch;
        shieldGenArch = null;
        offlineThreshold = 0.0f;
        offlineRebuildTime = 0.0f;
        maxHitPoints = 0.0f;

        StdVector<CEShieldGenerator?>.Iterator it = generators.begin();
        while (it != generators.end())
        {
            if (it.Value == generator)
            {
                it = generators.erase(it);
            }
            else
            {
                Archetype.ShieldGenerator? arch = it.Value!.ShieldGenArch();
                if (shieldGenArch == null || shieldGenArch.toughness < arch!.toughness)
                {
                    shieldGenArch = arch;
                }
                offlineThreshold += arch!.offlineThreshold;
                if (arch.offlineRebuildTime > offlineRebuildTime)
                {
                    offlineRebuildTime = arch.offlineRebuildTime;
                }
                maxHitPoints += arch.maxCapacity;
                ++it;
            }
        }

        if (shieldGenArch != null && shieldGenArch.get_id() != old_arch!.get_id())
        {
            Notify(INotify.Event.REMOVE_SHIELD_GENERATOR, null);
        }
        if (generators.size() != 0)
        {
            offlineThreshold /= generators.size();
        }
        if (maxHitPoints == 0.0f)
        {
            SetHitPoints(0.0f);
        }
        Update(0.0f, 0);
    }

    public void AttachIntruderChecker()
    {
        if (intruderChecker != null)
        {
            intruderChecker.attach(this);
            PhySys.SetCollisionStatePhantom(intruderChecker.phantom, !online);
        }
    }

    public void DestroyIntruderChecker()
    {
        if (intruderChecker != null)
        {
            intruderChecker.detach();
        }
    }

    public float GetWeaponModifier(in ID_String weapon_type)
    {
        float sum = 0.0f;
        foreach (var generator in generators)
        {
            sum += WeaponModDB_get_modifier(weapon_type, generator!.ShieldGenArch()!.shieldType);
        }
        float count = (float)generators.size();
        if (count != 0.0f)
        {
            return sum / count;
        }
        return 1.0f;
    }

    protected internal bool CanActivate()
    {
        return Timing.GetGlobalTime() >= rebuildTime && GetOfflineThreshold() < GetRelativeHealth() &&
            (intruderChecker == null || intruderChecker.intruders == 0);
    }

    public void ShieldBatteryBoost(float amount)
    {
        if (maxHitPoints > 0.0f)
        {
            rebuildTime = 0.0;
            SetHitPoints(amount);
        }
    }

    protected internal bool Activate_Internal(bool on)
    {
        if (online != on)
        {
            if (attachment != null)
            {
                attachment.EnableCollisions(on);
                if (intruderChecker != null)
                {
                    PhySys.SetCollisionStatePhantom(intruderChecker.phantom, !on);
                }
                online = on;
                Notify(INotify.Event.SET_SHIELD_INTERNAL, online);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Common/CEShield.cpp", 386,
                    "Tried to change change activation state on non-connected shield.");
            }
        }
        return online;
    }
}

public partial class CEShieldGenerator
{
    public CEShieldGenerator(CEqObj? owner, ushort id, Archetype.ShieldGenerator? archetype, bool temporary) : base(SHIELD_GENERATOR_TYPE, owner, id, archetype, temporary)
    {
        shield = null;
        unknown50 = 0;
        lastUpdate = Timing.GetGlobalTime();
        Activate(true);
    }

    protected override void Destruct()
    {
        Destroy();
        base.Destruct();
    }

    public Archetype.ShieldGenerator? ShieldGenArch()
    {
        return (Archetype.ShieldGenerator?)archetype;
    }

    public new static CEShieldGenerator? cast(CEquip? equip)
    {
        if (equip != null && equip.GetType() == SHIELD_GENERATOR_TYPE)
        {
            return (CEShieldGenerator)equip;
        }
        return null;
    }

    public override bool IsFunctioning()
    {
        return base.IsFunctioning() && IsLinked();
    }

    public override bool Update(float delta, uint flags)
    {
        delta = (float)(Timing.GetGlobalTime() - lastUpdate);
        lastUpdate = Timing.GetGlobalTime();
        if (IsFunctioning())
        {
            bool charging = shield!.GetRelativeHealth() < 1.0f;
            float power = delta * ShieldGenArch()!.constantPowerDraw;
            if (charging)
            {
                power += delta * ShieldGenArch()!.rebuildPowerDraw;
            }
            float available = owner!.get_power();
            if (power <= available)
            {
                owner.set_power(available - power);
                if (charging)
                {
                    shield.SetHitPoints(shield.GetHitPoints() + delta * ShieldGenArch()!.regenerationRate);
                }
            }
        }
        return base.Update(delta, flags);
    }

    public override void Destroy()
    {
        UnLinkShield();
        base.Destroy();
    }

    public void LinkShield(CEShield? linked)
    {
        shield = linked;
        linked!.AddGen(this);
    }

    public void UnLinkShield()
    {
        if (shield != null)
        {
            shield.RemGen(this);
            shield = null;
        }
    }
}

internal static partial class CEShield_cpp
{
}
