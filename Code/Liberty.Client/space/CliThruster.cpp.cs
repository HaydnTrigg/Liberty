
namespace Liberty.Client;
using static Liberty.Client.CliThruster_cpp;

public partial class CliThruster
{
    public CliThruster(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        CEThruster? thruster = (CEThruster?)this.equip;
        Archetype_Client.CliEQThruster? cli =
            (Archetype_Client.CliEQThruster?)thruster!.EquipArch()!.cliObj;
        if (cli!.hpParticles.value.Length != 0 && !cli.particles.IsEmpty())
        {
            int index = default;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            if (FindHardpoint_PS(thruster.GetRootIndex(), cli.hpParticles, ref index, ref info))
            {
                basicEffectFactory.create(cli.particles, this.owner, index, new Transform(info.Orientation, info.Point),
                    flame);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Thruster hardpoint not found: %s\n",
                    "Lancer/space/CliThruster.cpp", 51, cli.hpParticles.value);
            }
        }
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_DISCONNECTING:
                if (owner_is_living_player())
                {
                    Messaging_Say(THRUSTER_DESTROYED, false);
                }
                owner!.effects.remove(flame);
                break;

            case INotify.Event.EQUIP_ACTIVATED:
                if (flame.effect != null)
                {
                    flame.effect.set_strength(1.0f);
                }
                break;

            case INotify.Event.EQUIP_DEACTIVATED:
                if (flame.effect != null)
                {
                    flame.effect.set_strength(0.0f);
                }
                break;

            case INotify.Event.NOT_ENOUGH_POWER:
                if (owner!.owner_player() == clientID)
                {
                    owner.toggle_thrusters(false, (int)clientID);
                }
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }
}

public partial class CliThrusterSound
{

    public CliThrusterSound(Ship? ship) : base(1)
    {
        this.ship = ship;
        position = new Vector(0.0f, 0.0f, 0.0f);
        unknown40 = 0.0f;
        exterior = true;
        interiorSound = null;
        exteriorSound = null;

        exteriorSound = SoundArch_Find(ThrusterEquipConsts.EXTERIOR_SOUND_NAME);
        if (exteriorSound != null)
        {
            exteriorSound.AddRef();
        }

        if (this.ship!.owner_player() == clientID)
        {
            interiorSound = SoundArch_Find(ThrusterEquipConsts.INTERIOR_SOUND_NAME);
            if (interiorSound != null)
            {
                interiorSound.AddRef();
            }
        }

        looping = 1;
    }

    protected override void Destruct()
    {
        if (exteriorSound != null)
        {
            exteriorSound.Release();
        }
        if (interiorSound != null)
        {
            interiorSound.Release();
        }
        base.Destruct();
    }

    public void update(float dt)
    {
        if (sound() == null)
        {
            return;
        }

        Vector sum = new Vector(0.0f, 0.0f, 0.0f);
        float force = 0.0f;
        int count = 0;
        foreach (ClientEquip? equip in ship!.equipment)
        {
            CEquip? equipment = equip!.equip;
            if (equipment!.GetType() == CEquip.THRUSTER_TYPE && equipment.IsFunctioning() && ((CEThruster)equipment).CouldThrust())
            {
                CEThruster thruster = (CEThruster)equipment;
                float thrust = thruster.GetThrust();
                Vector point = default;
                thruster.GetConnectionPosition(ref point, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<Matrix3>());
                count++;
                sum += point;
                force += thrust;
            }
        }

        if (count != 0 && force > 0.0f)
        {
            sum /= (float)count;
            position = sum;
            if (!IsOn())
            {
                play(sound(), 0);
            }

            float level;
            if (force < ThrusterEquipConsts.MIN_VOLUME_FORCE)
            {
                level = 0.0f;
            }
            else if (force > ThrusterEquipConsts.MAX_VOLUME_FORCE)
            {
                level = 1.0f;
            }
            else
            {
                level = (force - ThrusterEquipConsts.MIN_VOLUME_FORCE) /
                    (ThrusterEquipConsts.MAX_VOLUME_FORCE - ThrusterEquipConsts.MIN_VOLUME_FORCE);
            }
            set_volume((float)(global::System.Math.Log10(level * 0.8 + 0.2) * 10.0));

            set_exterior(!(ship.get_id() == playerShip && Space_IsInside()));
        }
        else if (IsOn())
        {
            stop();
        }
    }

    public override bool Is3D()
    {
        return exterior;
    }

    public override bool GetPosition(out Vector position)
    {
        position = this.position;
        return true;
    }

    public override bool GetVelocity(out Vector velocity)
    {
        velocity = ship!.get_velocity();
        return true;
    }

    public override bool GetConeAngles(out uint inside, out uint outside)
    {
        inside = (uint)FloatToLong(ThrusterEquipConsts.INSIDE_CONE_ANGLE);
        outside = (uint)FloatToLong(ThrusterEquipConsts.OUTSIDE_CONE_ANGLE);
        return true;
    }

    public override bool GetConeOrientation(out Vector orientation)
    {
        orientation = ship!.get_orientation().GetK();
        return true;
    }

    public override bool GetConeOutsideAttenuation(out float attenuation)
    {
        attenuation = ThrusterEquipConsts.OUTSIDE_CONE_ATTENUATION;
        return true;
    }
}

internal static partial class CliThruster_cpp
{
    internal static readonly uint THRUSTER_DESTROYED = CreateID("thruster_destroyed");
}
