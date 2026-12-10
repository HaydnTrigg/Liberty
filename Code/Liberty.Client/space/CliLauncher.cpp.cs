
namespace Liberty.Client;
using static Liberty.Client.CliLauncher_cpp;

public partial class CliLauncher
{
    public CliLauncher(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        dryFireSound = null;
        oneShotSound = null;
        source = null;
        constEffect = null;
        explosion = null;
        sparksArch = null;

        Archetype.Launcher? arch = (Archetype.Launcher?)this.equip!.EquipArch();
        if (arch!.useAnimation.value.Length != 0)
        {
            script.create(arch.scriptIndex, launcher()!.GetRootIndex(), arch.useAnimation.value);
        }

        if (!cliarch()!.dryFireSound.IsEmpty())
        {
            dryFireSound = SoundArch_Find(cliarch()!.dryFireSound);
            if (dryFireSound != null)
            {
                dryFireSound.AddRef();
            }
        }

        Archetype_Client.CliProj? proj = cliproj();
        if (!proj!.oneShotSound.IsEmpty())
        {
            oneShotSound = SoundArch_Find(proj.oneShotSound);
            if (oneShotSound != null)
            {
                oneShotSound.AddRef();
            }
        }
        if (!proj.constEffect.IsEmpty())
        {
            constEffect = EffectArch_Find(proj.constEffect.id);
            if (constEffect != null)
            {
                constEffect.AddRef(true);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR),
                    "%s(%d) : *** ERROR: %s: [Effect] const_effect_name %s is missing from effects.ini.", "Lancer/space/CliLauncher.cpp", 106,
                    projarch()!.archID.get_string(), proj.constEffect.get_string());
            }
        }

        if (!projarch()!.explosionArch.IsEmpty())
        {
            explosion = Archetype.GetExplosion(projarch()!.explosionArch);
            if (explosion != null)
            {
                Explosion_AddRef(explosion);
            }
        }

        sparksArch = EffectArch_Find(MULTI_SPARKS);
        if (sparksArch != null)
        {
            sparksArch.AddRef(true);
        }
    }

    protected override void Destruct()
    {
        if (source != null)
        {
            source.stop();
            source.Release();
            source = null;
        }
        foreach (ParticleEffect flash in flashes)
        {
            flash.attach(null, -1, Transform.Identity);
            flash.stop();
            flash.release();
        }
        flashes.clear();
        if (explosion != null)
        {
            Explosion_Release(explosion);
        }
        if (constEffect != null)
        {
            constEffect.Release();
        }
        if (oneShotSound != null)
        {
            oneShotSound.Release();
        }
        if (dryFireSound != null)
        {
            dryFireSound.Release();
        }
        AnimDB.Rem(script.handle);
        script.release();
        if (sparksArch != null)
        {
            sparksArch.Release();
        }
        sparks.release();
        sparks.Delete();
        script.Delete();
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING)
        {
            AnimDB.Rem(script.handle);
            script.release();
            owner!.effects.remove(sparks);
            foreach (ParticleEffect flash in flashes)
            {
                flash.stop();
                flash.release();
            }
            flashes.clear();
        }

        base.notify(@event, data);
    }

    public override bool update(float dt)
    {
        if (!global::Liberty.Game.Common.Globals.SinglePlayer() && equip != null)
        {
            CELauncher? launcher = this.launcher();
            if (launcher!.IsConnected() && launcher.IsDisabled())
            {
                if (!sparks.alive())
                {
                    Transform transform = Transform.Identity;
                    basicEffectFactory.create(EffectArch_Find(MULTI_SPARKS), owner, launcher.GetRootIndex(), transform, sparks);
                }
            }
            else if (sparks.alive())
            {
                owner!.effects.remove(sparks);
            }
        }

        return base.update(dt);
    }

    public void play_one_shot(in Vector position, int count)
    {
        if (oneShotSound == null)
        {
            return;
        }

        if (source == null)
        {
            source = new Sound.Source3D();
        }
        source.set_position(position);
        source.set_volume((float)(-(oneShotSound.get_attenuation() * (count - 1))));
        source.set_pitch(oneShotSound.get_pitch());
        if (!source.IsOn())
        {
            source.play(oneShotSound, 0);
        }
        else
        {
            source.set_offset(0);
        }
    }

    public ID_String one_shot_sound()
    {
        ID_String name = new ID_String();
        if (oneShotSound != null)
        {
            Archetype_Client.ISound? sound = oneShotSound.get_lod_sound();
            if (sound != null)
            {
                name = sound.nickname;
            }
        }
        return name;
    }

    public void fire_effects()
    {
        Archetype_Client.CliEQLauncher? cli = cliarch();
        if (equip == null || equip.IsDestroyed())
        {
            return;
        }
        Vector position = launcher()!.GetBarrelPosWS(0);

        if (script.handle != -1)
        {
            DALib.Anim.ScriptStart(script.handle, 0, 0.0f, 1.0f, 0.0f, 1.0f, 1.0f, null);
            AnimDB.Add(script.handle);
        }

        if (CShip.cast(Space_GetPlayer()) == equip.GetOwner())
        {
            if (cli!.lightAnim.Length == 0)
            {
                return;
            }

            Light.AnimationArch? anim = Light.FindAnimation(cli.lightAnim);
            if (anim == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: light animation (%s) is not defined\n",
                    "Lancer/space/CliLauncher.cpp", 283, cli.lightAnim);
                return;
            }

            GameLight? light = GameLight_Create(position, new RGBA(255, 255, 255, 255), cli.flashRadius);
            if (light == null)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Light creation for gun failed: %s\n",
                    "Lancer/space/CliLauncher.cpp", 291, equip.EquipArch()!.archID.get_string());
                return;
            }

            light.set_velocity(owner!.get_velocity());
            if (!light.play(anim, 1.0f, 1.0f, 0.0f))
            {
                light.disable();
            }
            light.release();
        }

        if (cli!.flashParticleName.IsEmpty())
        {
            return;
        }

        foreach (ParticleEffect old in flashes)
        {
            old.release_alchemy();
            old.stop();
            old.release();
        }
        flashes.clear();

        foreach (CELauncher.Barrel barrel in launcher()!.barrels)
        {
            EffectArch? arch = EffectArch_Find(cli.flashParticleName.id);
            ParticleEffect flash = new ParticleEffect(0);
            flash.attach(owner, barrel.hardpoint, new Transform(barrel.orientation, barrel.position));
            if (flash.start_effect(arch))
            {
                flashes.push_back(flash);
            }
            else
            {
                flash.release();
            }
        }
    }

    public virtual bool fire_ahead()
    {
        Vector position = launcher()!.GetAvgBarrelPosWS();
        Vector direction = launcher()!.GetAvgBarrelDirWS();
        direction.Resize(FIRE_AHEAD_DISTANCE);
        Vector target = position + direction;
        bool fired = fire(target);
        if (fired)
        {
            XFireWeaponInfo info = new XFireWeaponInfo();
            info.@object = owner!.get_id();
            info.hpIds.push_back(equip!.GetID());
            info.target = target;
            Globals.g_pServer!.FireWeapon(clientID, info);
        }
        return fired;
    }

    public virtual bool fire(in Vector target)
    {
        CELauncher? launcher = this.launcher();
        FireResult result = launcher!.Fire(target);
        if (result == FIRE_SUCCESS)
        {
            fire_effects();
            launcher.ConsumeFireResources();
            if (Space_IsPlayerShip(owner!.get_id()) && launcher.projectileArch!.requiresAmmo)
            {
                EquipDesc? ammo = Player_FindCargo(launcher.projectileArch.get_id());
                if (ammo != null)
                {
                    int count = (int)launcher.GetProjectilesPerFire();
                    Player_RemoveItem((uint)(ammo.count > count ? 1 : 0), ammo.id, count);
                }
            }
            StarSys_OnPlayerFired(owner.get_id());
            return true;
        }

        switch (result)
        {
            case FIRE_CRUISE_ACTIVE:
            case FIRE_TRADELANE:
            case FIRE_CLOAK_ACTIVE:
                if (owner == Space_GetPlayer())
                {
                    ((Ship)owner!).fire_failed();
                }
                break;

            case FIRE_AMMO_REQUIREMENTS:
                if (owner == Space_GetPlayer() && Space_IsInside())
                {
                    Sound_Play(dryFireSound, null, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Sound.Source?>(), false);
                }
                break;

            default:
                break;
        }
        return false;
    }

    public virtual void fired(in Vector target)
    {
        CELauncher? launcher = this.launcher();
        if (launcher != null)
        {
            fire_effects();
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                launcher.ConsumeFireResources();
            }
            StarSys_OnPlayerFired(owner!.get_id());
        }
    }
}

public partial class CliMineDropper
{
    public CliMineDropper(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
    }

    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING && owner_is_living_player())
        {
            Messaging_Say(MINE_DROPPER_DESTROYED, false);
        }

        base.notify(@event, data);
    }
}

public partial class CliCounterMeasureDropper
{
    public CliCounterMeasureDropper(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.COUNTERMEASURE_AUTOFIRE:
                if (owner!.owner_player() == clientID)
                {
                    ushort id = equip!.GetID();
                    owner.fire_weapons(new global::System.ReadOnlySpan<ushort>(in id), 1, in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>(), (int)clientID);
                }
                break;

            case INotify.Event.EQUIP_DISCONNECTING:
                if (owner_is_living_player())
                {
                    Messaging_Say(COUNTERMEASURE_DROPPER_DESTROYED, false);
                }
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }
}

public partial class CliGun
{
    public CliGun(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        turretSound = null;

        if (!cliarch()!.turretSound.IsEmpty() && ClientDALib.Sound != null)
        {
            Sound_AddRef(cliarch()!.turretSound, 1);
            turretSound = new Sound.Source3D();
            turretSound.set_loop(true);
            turretSound.attach(gun()!.GetRootIndex(), Transform.Identity);
        }
    }

    protected override void Destruct()
    {
        if (turretSound != null)
        {
            turretSound.stop();
            turretSound.Release();
        }
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING)
        {
            if (owner_is_living_player())
            {
                CEGun? gun = this.gun();
                if (gun!.GunArch()!.autoTurret)
                {
                    Messaging_Say(TURRET_DESTROYED, false);
                }
                else if (gun.MunitionArch()!.is_guided())
                {
                    Messaging_Say(LAUNCHER_DESTROYED, false);
                }
                else
                {
                    Messaging_Say(GUN_DESTROYED, false);
                }
            }
            if (turretSound != null)
            {
                turretSound.stop();
                turretSound.attach(-1, Transform.Identity);
                if (!cliarch()!.turretSound.IsEmpty())
                {
                    Sound_Release(cliarch()!.turretSound);
                }
            }
        }

        base.notify(@event, data);
    }

    public override bool update(float dt)
    {
        if (equip != null && turretSound != null)
        {
            if (gun()!.IsJointInMotion())
            {
                turretSound.play(SoundArch_Find(cliarch()!.turretSound), 0);
            }
            else
            {
                turretSound.stop();
                turretSound.attach(-1, Transform.Identity);
            }
        }

        return base.update(dt);
    }

    public override bool fire(in Vector target)
    {
        bool fired = base.fire(target);
        if (fired && !munition()!.is_guided())
        {
            launch_beams(target);
        }
        return fired;
    }

    public override void fired(in Vector target)
    {
        CELauncher? launcher = this.launcher();
        if (launcher != null)
        {
            fire_effects();
            if (!global::Liberty.Game.Common.Globals.SinglePlayer())
            {
                launcher.ConsumeFireResources();
            }
            StarSys_OnPlayerFired(owner!.get_id());
            if (owner.owner_player() != 0)
            {
                gun()!.SetTargetPoint(target);
            }
            if (!munition()!.is_guided())
            {
                launch_beams(target);
            }
        }
    }

    public void launch_beams(in Vector target)
    {
        StdVector<ProjLaunchInfo> infos = new(() => new ProjLaunchInfo());
        launcher()!.ComputeLaunchInfo(infos, target);
        uint count = (uint)infos.size();
        for (uint i = 0; i < count; i++)
        {
            Beam beam = new Beam();
            Archetype.Projectile? arch = projarch();
            arch!.load();
            beam.make_cobject(arch);
            arch.Release();

            CProjectile.CreateParms parms = new CProjectile.CreateParms();
            parms.objectDB = clientObjDB;
            parms.ownerPlayer = clientID;
            parms.id = 0;
            parms.position = infos[(int)i].position;
            parms.orientation = infos[(int)i].orientation;
            parms.velocity = infos[(int)i].velocity;
            parms.owner = equip!.GetOwner()!.get_id();
            beam.cbeam()!.init(parms);

            bool player = false;
            Vector position = default;
            Vector velocity = default;
            if (owner == Space_GetPlayer())
            {
                player = true;
                launcher()!.ComputeProjectilePosAndVelocity_OneBarrel(ref position, ref velocity, (int)i, target);
            }
            else
            {
                velocity = parms.velocity;
            }
            beam.start(velocity, player);
            ((Archetype_Client.CliRoot)arch.cliObj!).load(true);
            ObjDB_Add(beam, false);
        }
    }
}

internal static partial class CliLauncher_cpp
{
    internal static readonly uint MULTI_SPARKS = CreateID("multi_sparks02");
    internal static readonly uint MINE_DROPPER_DESTROYED = CreateID("mine_dropper_destroyed");
    internal static readonly uint COUNTERMEASURE_DROPPER_DESTROYED = CreateID("countermeasure_dropper_destroyed");
    internal static readonly uint GUN_DESTROYED = CreateID("gun_destroyed");
    internal static readonly uint LAUNCHER_DESTROYED = CreateID("launcher_destroyed");
    internal static readonly uint TURRET_DESTROYED = CreateID("turret_destroyed");
    internal const float FIRE_AHEAD_DISTANCE = 1e10f;
}
