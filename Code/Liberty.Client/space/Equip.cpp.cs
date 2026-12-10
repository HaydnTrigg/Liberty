
namespace Liberty.Client;
using static Liberty.Client.Equip_cpp;

public partial class ClientEquip
{
    public ClientEquip(CEquip? equip, GameObject? owner)
    {
        this.equip = equip;
        this.owner = owner;
        explosion = null;

        equip!.ConnectClientEquip(this);
        CAttachedEquip? attached = CAttachedEquip.cast(equip);
        if (attached != null && !attached.AttachedEquipArch()!.separationExplosion.IsEmpty())
        {
            explosion = Archetype.GetExplosion(attached.AttachedEquipArch()!.separationExplosion);
            if (explosion != null)
            {
                Explosion_AddRef(explosion);
            }
        }
    }

    protected virtual void Destruct()
    {
        if (equip != null)
        {
            equip.NotifyDisconnecting(this);
        }
        if (explosion != null)
        {
            Explosion_Release(explosion);
        }
    }

    public void Delete() => Destruct();

    public virtual void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING)
        {
            equip!.NotifyDisconnecting(this);
            equip = null;
        }
    }

    public virtual bool update(float dt)
    {
        return equip != null;
    }

    public bool owner_is_living_player()
    {
        return owner == Space_GetPlayer() && !owner!.is_vanished() && CShip.cast(owner)!.get_hit_pts() > 0.0f;
    }
}

public partial class CliRunningLight
{
    public CliRunningLight(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        if (equip!.IsActive())
        {
            create_light();
        }
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_DEACTIVATED:
                if (light.alive())
                {
                    owner!.effects.remove(light);
                }
                break;

            case INotify.Event.EQUIP_ACTIVATED:
                if (!light.alive())
                {
                    create_light();
                }
                break;

            case INotify.Event.EQUIP_DISCONNECTING:
                owner!.effects.remove(light);
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }

    public bool create_light()
    {
        CELightEquip? lightEquip = (CELightEquip?)equip;
        FlashLight flash = new FlashLight(owner == Space_GetPlayer());
        global::Liberty.Engine.Scene.HardpointInfo info = default;
        bool ok = false;
        if (lightEquip!.GetHardPointInfo(ref info))
        {
            flash.attach(owner, lightEquip.GetParentConnector(false), new Transform(info.Orientation, info.Point));
            ok = flash.init(cliarch());
            if (ok)
            {
                EffectInstance temporary = new EffectInstance(flash);
                light.CopyFrom(temporary);
                temporary.Delete();
                owner!.effects.add(light);
            }
        }
        flash.release();
        return ok;
    }
}

public partial class CliCloakingDevice
{
    public CliCloakingDevice(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
    }

    protected override void Destruct()
    {
        Appearance_Restore(owner!.get_index());
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        CECloakingDevice? cloak = (CECloakingDevice?)equip;
        switch (@event)
        {
            case INotify.Event.EQUIP_DEACTIVATED:
                Appearance_Restore(owner!.get_index());
                basicEffectFactory.create(cloak!.CloakArch()!.cloakinFx, owner.get_transform(), owner.get_velocity(),
                    null);
                break;

            case INotify.Event.EQUIP_ACTIVATED:
                basicEffectFactory.create(cloak!.CloakArch()!.cloakoutFx, owner, cloak.GetRootIndex(), Transform.Identity, null);
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }
}

public partial class CliAttachedFX
{

    public CliAttachedFX(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        if (!cliarch()!.particles.IsEmpty())
        {
            CEAttachedFX? fx = (CEAttachedFX?)this.equip;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            if (fx!.GetHardPointInfo(ref info))
            {
                basicEffectFactory.create(cliarch()!.particles, this.owner, fx.GetParentConnector(false),
                    new Transform(info.Orientation, info.Point), effect);
            }
        }
    }

    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING)
        {
            owner!.effects.remove(effect);
        }

        base.notify(@event, data);
    }

    public override bool update(float dt)
    {
        if (equip != null && !equip.IsDestroyed() && effect.effect != null && cliarch()!.useThrottle && CShip.cast(owner) != null)
        {
            effect.effect.set_strength(CShip.cast(owner)!.get_throttle());
        }
        return base.update(dt);
    }
}

public partial class CliInternalFX
{

    public CliInternalFX(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        sound = null;

        if (!cliarch()!.useSound.IsEmpty())
        {
            Archetype_Client.ISound? arch = SoundArch_Find(cliarch()!.useSound);
            if (arch != null)
            {
                sound = new Sound.Source3D();
                sound.set_loop(true);
                sound.attach(owner!.get_index(), Transform.Identity);
                sound.play(arch, 0);
            }
        }
    }

    protected override void Destruct()
    {
        if (sound != null)
        {
            sound.stop();
            sound.Release();
            sound = null;
        }
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        if (@event == INotify.Event.EQUIP_DISCONNECTING && sound != null)
        {
            sound.stop();
        }

        base.notify(@event, data);
    }
}

public partial class CliRepairDroid
{
    public CliRepairDroid(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
    }

    protected override void Destruct()
    {
        effect.Delete();
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_DEACTIVATED:
                owner!.effects.remove(effect);
                if (Space_GetPlayer() == owner && !owner.is_vanished())
                {
                    Messaging_Say(equip!.GetHitPoints() > 0.0f ? REPAIR_DROID_DEACTIVATED : REPAIR_DROID_EXHAUSTED, false);
                }
                break;

            case INotify.Event.EQUIP_ACTIVATED:
                effect.stop();
                basicEffectFactory.create(cliarch()!.activeEffect, owner, owner!.get_index(), Transform.Identity, effect);
                if (Space_GetPlayer() == owner && !owner.is_vanished())
                {
                    Messaging_Say(REPAIR_DROID_ACTIVATED, false);
                }
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }
}

internal static partial class Equip_cpp
{
    internal static readonly uint REPAIR_DROID_ACTIVATED = CreateID("repair_droid_activated");
    internal static readonly uint REPAIR_DROID_DEACTIVATED = CreateID("repair_droid_deactivated");
    internal static readonly uint REPAIR_DROID_EXHAUSTED = CreateID("repair_droid_exhausted");
}
