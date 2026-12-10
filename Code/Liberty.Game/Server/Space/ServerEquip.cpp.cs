
namespace Liberty.Game.Server;
using static Liberty.Game.Server.ServerEquip_cpp;

public partial class ServerEquip
{
    public ServerEquip(CEquip? equip, EqObj? owner)
    {
        this.equip = equip;
        this.owner = owner;
        equip.ConnectServerEquip(this);
    }

    protected virtual void Destruct()
    {
        if (equip != null)
        {
            equip.NotifyDisconnecting(this);
        }
    }

    public void Delete() => Destruct();

    public virtual bool update(float arg0)
    {
        return equip != null;
    }

    public virtual void notify(INotify.Event @event, object? arg1)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING)
        {
            equip.NotifyDisconnecting(this);
            equip = null;
        }
    }
}

public partial class SrvThruster
{
    public override void notify(INotify.Event @event, object? data)
    {
        if (@event != INotify.Event.NOT_ENOUGH_POWER)
        {
            base.notify(@event, data);
            return;
        }

        if (owner.csimple().GetOwnerPlayer() == 0)
        {
            owner.toggle_thrusters(false, 0);
        }
    }
}

public partial class SrvTractor
{
    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.TRACTORED_LOOT_ARRIVED)
        {
            CLoot? loot = ((TractorArm)data).GetTarget();
            if (loot != null)
            {
                int count = CObjectCast<CShip>(owner).get_space_for_cargo_type(loot.contents_arch());
                if (count != 0)
                {
                    GameObject? @object = owner.starSystem.find(loot.get_id(), OBJ_LOOT);
                    if (@object != null && !@object.is_dead())
                    {
                        owner.starSystem.tractor_in(@object, owner, count, equip.GetID());
                    }
                }
            }
        }

        base.notify(@event, data);
    }
}

public partial class SrvRepairDroid
{
    public override bool update(float delta)
    {
        CERepairDroid? droid = (CERepairDroid?)equip;
        if (droid == null)
        {
            return false;
        }

        if (!droid.IsActive())
        {
            return true;
        }

        if (target == SUBOBJ_ID_NONE)
        {
            target = find_target();
        }
        if (target == SUBOBJ_ID_NONE)
        {
            return true;
        }

        timer += delta;
        if (timer <= REPAIR_INTERVAL)
        {
            return true;
        }

        CEqObj? eqobj = equip.GetOwner();
        float relativeHealth = 0.0f;
        float hitPts = 0.0f;
        if (!eqobj.get_sub_obj_relative_health(target, ref relativeHealth) || relativeHealth >= 1.0f ||
            !eqobj.get_sub_obj_hit_pts(target, ref hitPts))
        {
            target = SUBOBJ_ID_NONE;
            timer = 0.0f;
            return true;
        }

        DamageList damage = new DamageList();
        damage.set_cause(DC_REPAIR);
        damage.set_inflictor_id(owner.get_id());
        damage.set_inflictor_owner_player(owner.csimple().GetOwnerPlayer());

        float repair = droid.RepairDroidArch().repairRate * timer;
        float left = droid.GetHitPoints() - repair;
        damage.add_damage_entry(droid.GetID(), left < 0.0f ? 0.0f : left, DamageEntry.SubObjFate.SOF_ALIVE);

        float maxHitPts = 0.0f;
        if (relativeHealth > 0.0f)
        {
            maxHitPts = hitPts / relativeHealth;
        }
        else
        {
            eqobj.get_sub_obj_max_hit_pts(target, ref maxHitPts);
        }
        damage.add_damage_entry(target, maxHitPts < repair + hitPts ? maxHitPts : repair + hitPts, DamageEntry.SubObjFate.SOF_ALIVE);

        owner.apply_damage_list(damage);
        timer = 0.0f;
        return true;
    }

    public ushort find_target()
    {
        float lowest = 1.0f;
        ushort part = SUBOBJ_ID_NONE;
        CEqObj? eqobj = equip.GetOwner();

        CEquipTraverser traverser = new CEquipTraverser();
        for (CEquip? e = eqobj.equipManager.Traverse(traverser); e != null; e = eqobj.equipManager.Traverse(traverser))
        {
            if (CAttachedEquip.cast(e) != null && e.GetType() != EQUIP_SHIELD)
            {
                float health = e.GetRelativeHealth();
                if (health < lowest)
                {
                    lowest = health;
                    part = e.GetID();
                }
            }
        }

        CArchGrpTraverser groups = new CArchGrpTraverser();
        for (CArchGroup? group = eqobj.archGroupManager.Traverse(groups); group != null;
            group = eqobj.archGroupManager.Traverse(groups))
        {
            float health = group.GetRelativeHealth();
            if (health < lowest)
            {
                lowest = health;
                part = group.GetID();
            }
        }

        return part;
    }
}

public partial class SrvLauncher
{
    public virtual bool fire_forward(uint arg0)
    {
        return fire(ForwardTarget(equip));
    }

    public bool can_fire_remote(in Vector arg0)
    {
        if (equip == null || equip.IsDestroyed() || owner.is_dead())
        {
            return false;
        }

        CELauncher launcher = (CELauncher)equip;
        ++shots;
        if (!SinglePlayer())
        {
            if (!launcher.AmmoNeedsMet())
            {
                return false;
            }

            launcher.ConsumeFireResources();
        }

        uint client = owner.csimple().GetOwnerPlayer();
        uint ship = owner.get_id();
        if (Players.is_valid_ship_owner(client, ship))
        {
            Archetype.Projectile? projectile = launcher.ProjectileArch();
            if (projectile.requiresAmmo)
            {
                uint count = launcher.GetProjectilesPerFire();
                Players[client].remove_cargo(projectile.get_id(), (int)count, 1.0f, false);
            }
        }
        return true;
    }
}

public partial class SrvMineDropper
{
    public override bool fire(in Vector target)
    {
        if (equip == null || equip.IsDestroyed() || owner.is_dead())
        {
            return false;
        }

        CEMineDropper dropper = (CEMineDropper)equip;
        if (dropper.Fire(target) != FIRE_SUCCESS)
        {
            return false;
        }
        dropper.ConsumeFireResources();
        ++shots;
        launch(target);
        return true;
    }

    public override bool fire_remote(in Vector target)
    {
        if (!can_fire_remote(target))
        {
            return false;
        }
        launch(target);
        return true;
    }

    public void launch(in Vector target)
    {
        CEMineDropper dropper = (CEMineDropper)equip;

        MineLaunch mine = new MineLaunch();
        mine.ownerPlayer = owner.csimple().GetOwnerPlayer();
        mine.ownerID = owner.get_id();
        mine.mine = dropper.MineArch();
        mine.launcherID = equip.GetID();

        foreach (ProjLaunchInfo info in LaunchInfo(dropper, target))
        {
            FillLaunch(mine, info);
            owner.starSystem.launch_mine(mine);
        }
    }
}

public partial class SrvCounterMeasureDropper
{
    public override void notify(INotify.Event @event, object? data)
    {
        if (@event != INotify.Event.COUNTERMEASURE_AUTOFIRE)
        {
            base.notify(@event, data);
            return;
        }

        if (owner.csimple().GetOwnerPlayer() == 0)
        {
            ushort id = equip.GetID();
            owner.fire_weapons(new global::System.ReadOnlySpan<ushort>(in id), 1, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), -1);
        }
    }

    public override bool fire(in Vector target)
    {
        if (equip == null || equip.IsDestroyed() || owner.is_dead())
        {
            return false;
        }

        CECounterMeasureDropper dropper = (CECounterMeasureDropper)equip;
        if (dropper.Fire(target) != FIRE_SUCCESS)
        {
            return false;
        }
        dropper.ConsumeFireResources();
        ++shots;
        launch(target);
        return true;
    }

    public override bool fire_remote(in Vector target)
    {
        if (!can_fire_remote(target))
        {
            return false;
        }
        launch(target);
        return true;
    }

    public void launch(in Vector target)
    {
        CECounterMeasureDropper dropper = (CECounterMeasureDropper)equip;

        CounterMeasureLaunch counterMeasure = new CounterMeasureLaunch();
        counterMeasure.ownerPlayer = owner.csimple().GetOwnerPlayer();
        counterMeasure.ownerID = owner.get_id();
        counterMeasure.counterMeasure = dropper.CounterMeasureArch();
        counterMeasure.launcherID = equip.GetID();

        foreach (ProjLaunchInfo info in LaunchInfo(dropper, target))
        {
            FillLaunch(counterMeasure, info);
            owner.starSystem.launch_countermeasure(counterMeasure);
        }
    }
}

public partial class SrvGun
{
    public override bool fire(in Vector target)
    {
        if (equip == null || equip.IsDestroyed() || owner.is_dead())
        {
            return false;
        }

        CEGun gun = (CEGun)equip;
        if (gun.Fire(target) != FIRE_SUCCESS)
        {
            return false;
        }
        gun.ConsumeFireResources();
        ++shots;

        if (gun.MunitionArch().seeker != Archetype.Munition.SeekerType.None)
        {
            launch_munitions(target);
        }
        else if (!SinglePlayer())
        {
            launch_projectiles(target);
        }
        return true;
    }

    public override bool fire_forward(uint client)
    {
        Vector target = ForwardTarget(equip);
        bool fired = fire(target);

        StarSystem? system = owner.get_system();
        if (fired && system != null)
        {
            if (!SinglePlayer())
            {
                CSimple? @object = null;
                ushort part = SUBOBJ_ID_NONE;
                ((CEGun)equip).GetTarget(ref @object, ref part);
                if (@object != null)
                {
                    target = @object.get_transform().InverseRotateTranslate(target);
                }
            }

            StdVector<ushort> guns = new StdVector<ushort>();
            guns.push_back(equip.GetID());
            system.guns_fired(owner.get_id(), guns, target, client);
        }
        return fired;
    }

    public override bool fire_remote(in Vector target)
    {
        if (!can_fire_remote(target))
        {
            return false;
        }

        if (((CEGun)equip).MunitionArch().seeker != Archetype.Munition.SeekerType.None)
        {
            launch_munitions(target);
        }
        return true;
    }

    public void launch_munitions(in Vector target)
    {
        CEGun gun = (CEGun)equip;

        MunitionLaunch munition = new MunitionLaunch();
        munition.ownerPlayer = owner.csimple().GetOwnerPlayer();
        munition.ownerID = owner.get_id();
        munition.munition = gun.MunitionArch();
        munition.launcherID = equip.GetID();

        foreach (ProjLaunchInfo info in LaunchInfo(gun, target))
        {
            FillLaunch(munition, info);
            munition.targetID = info.target != null ? info.target.get_id() : 0;
            munition.targetSubObj = info.targetSubObj;
            owner.starSystem.launch_munition(munition);
        }
    }

    public void launch_projectiles(in Vector target)
    {
        CEGun gun = (CEGun)equip;
        StarSystem? system = owner.starSystem;

        ProjectileLaunch projectile = new ProjectileLaunch();
        projectile.ownerID = owner.get_id();
        projectile.munition = gun.MunitionArch();
        projectile.launcherID = equip.GetID();

        foreach (ProjLaunchInfo info in LaunchInfo(gun, target))
        {
            FillLaunch(projectile, info);
            system.launch_projectiles(projectile);
        }
    }
}

internal static partial class ServerEquip_cpp
{
    internal const float REPAIR_INTERVAL = 2.0f;

    internal static Vector ForwardTarget(CEquip? equip)
    {
        CELauncher launcher = (CELauncher)equip;
        Vector direction = launcher.GetAvgBarrelDirWS();
        direction.Resize(1.0e10f);
        return launcher.GetAvgBarrelPosWS() + direction;
    }

    internal static StdVector<ProjLaunchInfo> LaunchInfo(CELauncher? launcher, in Vector target)
    {
        StdVector<ProjLaunchInfo> launches = new StdVector<ProjLaunchInfo>();
        launcher.ComputeLaunchInfo(launches, target);
        return launches;
    }

    internal static void FillLaunch(CounterMeasureLaunch launch, ProjLaunchInfo info)
    {
        launch.position = info.position;
        launch.orientation = info.orientation;
        launch.velocity = info.velocity;
    }

    internal static void FillLaunch(MineLaunch launch, ProjLaunchInfo info)
    {
        launch.position = info.position;
        launch.orientation = info.orientation;
        launch.velocity = info.velocity;
    }

    internal static void FillLaunch(MunitionLaunch launch, ProjLaunchInfo info)
    {
        launch.position = info.position;
        launch.orientation = info.orientation;
        launch.velocity = info.velocity;
    }

    internal static void FillLaunch(ProjectileLaunch launch, ProjLaunchInfo info)
    {
        launch.position = info.position;
        launch.orientation = info.orientation;
        launch.velocity = info.velocity;
    }
}
