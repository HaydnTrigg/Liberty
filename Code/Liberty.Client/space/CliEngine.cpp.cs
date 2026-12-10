
namespace Liberty.Client;
using static Liberty.Client.CliEngine_cpp;

public partial class EngineSource
{
    public EngineSource(Archetype_Client.ISound? sound)
    {
        this.sound = sound;
        sound!.AddRef();
    }

    protected override void Destruct()
    {
        base.stop();
        sound!.Release();
        base.Destruct();
    }
}

public partial class CliEngine
{

    public CliEngine(CEquip? equip, GameObject? owner) : base(equip, owner)
    {
        throttle = 0.0f;
        steadyTime = 0.0f;
        cruiseTime = 0.0f;
        attenuation = 0.0f;
        maxSpeed = 0.0f;
        cruiseState = CRUISE_OFF;
        rumble = null;
        characterStart = null;
        characterLoop = null;
        engineKill = null;
        cruiseStart = null;
        cruiseLoop = null;
        cruiseStop = null;
        cruiseDisrupt = null;
        cruiseBackfire = null;
        disruptEffect = null;

        maxSpeed = CShip.cast(this.owner)!.get_speed(1.0f, IObject.ThrustEquipType.ThrustEquipType_Normal);
        if (GetConfigOption((int)CONFIG_AUDIO) == AUDIO_THRUSTER_SPEED)
        {
            maxSpeed = CShip.cast(this.owner)!.get_speed(1.0f, IObject.ThrustEquipType.ThrustEquipType_Thruster);
        }

        if (!cliarch()!.cruiseDisruptEffect.IsEmpty())
        {
            disruptEffect = EffectArch_Find(cliarch()!.cruiseDisruptEffect.id);
            disruptEffect!.AddRef(false);
        }

        create_effects();
        create_sounds();
    }

    protected override void Destruct()
    {
        remove_effects();
        release_sounds();
        if (disruptEffect != null)
        {
            disruptEffect.Release();
        }
        base.Destruct();
    }

    public override void notify(INotify.Event @event, object? data)
    {
        switch (@event)
        {
            case INotify.Event.EQUIP_DEACTIVATED:
                set_killed(true);
                break;

            case INotify.Event.EQUIP_ACTIVATED:
                set_killed(false);
                break;

            case INotify.Event.EQUIP_DISCONNECTING:
                remove_effects();
                release_sounds();
                if (owner_is_living_player())
                {
                    Messaging_Say(ENGINE_DESTROYED, false);
                }
                break;

            case INotify.Event.ARCH_GROUP_DESTROYED:
            {
                ushort group = (ushort)(long)data!;
                foreach (EngineNozzle nozzle in nozzles)
                {
                    if (nozzle.archGroup == group)
                    {
                        if (nozzle.flame.ToEffect() != null)
                        {
                            nozzle.flame.Arrow()!.stop();
                            nozzle.flame.release();
                        }
                        if (nozzle.trail.ToEffect() != null)
                        {
                            nozzle.trail.Arrow()!.stop();
                            nozzle.trail.release();
                        }
                    }
                }
                update_sound_offsets();
                break;
            }

            case INotify.Event.CRUISE_STATE:
                set_cruise_state((int)data!);
                break;

            default:
                break;
        }

        base.notify(@event, data);
    }

    public float next_throttle(float target, float dt)
    {
        float delta = (target - throttle) * dt;
        float maxDelta = dt * EngineEquipConsts.MAX_DELTA_FX_THROTTLE;
        if (global::System.MathF.Abs(delta) < maxDelta)
        {
            return target;
        }
        if (delta > 0.0f)
        {
            return maxDelta + throttle;
        }
        return throttle - maxDelta;
    }

    public override bool update(float dt)
    {
        if (equip != null)
        {
            float value = next_throttle(TargetThrottle(this), dt);

            if (value == throttle)
            {
                steadyTime += dt;
            }
            else
            {
                steadyTime = 0.0f;
            }

            float strength = value * EngineEquipConsts.MAX_ENGINE_FX_THROTTLE;
            if (engine()!.IsCruiseEngaged())
            {
                float elapsed = engine()!.cruiseChargeTimeElapsed;
                if (elapsed > 0.0f)
                {
                    float chargeTime = engine()!.EngineArch()!.cruiseChargeTime;
                    if (chargeTime > 0.0f)
                    {
                        strength = (1.0f - EngineEquipConsts.MAX_ENGINE_FX_THROTTLE) * (elapsed / chargeTime) +
                            value * EngineEquipConsts.MAX_ENGINE_FX_THROTTLE;
                    }
                    else
                    {
                        strength = value;
                    }
                }
            }

            foreach (EngineNozzle nozzle in nozzles)
            {
                if (nozzle.flame.ToEffect() != null)
                {
                    nozzle.flame.Arrow()!.set_strength(strength < 0.0f ? 0.0f : strength);
                }
                if (nozzle.trail.ToEffect() != null)
                {
                    nozzle.trail.Arrow()!.set_strength(strength < 0.0f ? 0.0f : strength);
                }
            }

            update_sounds(value, dt);
            throttle = value;
        }

        return base.update(dt);
    }

    public void update_sounds(float throttle, float dt)
    {
        if (!equip!.IsActive())
        {
            return;
        }

        Archetype_Client.CliEQEngine? cli = cliarch();
        if (!engine()!.IsCruiseEngaged())
        {
            if (rumble != null)
            {
                bool inLane = false;
                owner!.is_using_tradelane(ref inLane);
                float speed = owner.get_velocity().Magnitude();
                if (speed > 0.001 && !inLane)
                {
                    PlaySoundA(rumble);

                    speed = speed / maxSpeed;
                    if (GetConfigOption((int)CONFIG_AUDIO) == AUDIO_THRUSTER_SPEED)
                    {
                        speed = 1.0f < speed ? 1.0f : speed;
                    }
                    double pitchRange = cli!.rumblePitchMax - cli.rumblePitchMin;
                    rumble.set_pitch((float)(pitchRange * speed) + cli.rumblePitchMin);
                    double attenRange = cli.rumbleAttenMax - cli.rumbleAttenMin;
                    rumble.set_volume((float)(attenRange * speed) + cli.rumbleAttenMin);
                }
                else if (rumble.IsOn())
                {
                    rumble.stop();
                }
            }

            if (characterLoop != null)
            {
                PlaySoundA(characterLoop);
                if (characterLoop.IsOn())
                {
                    double pitchRange = cli!.characterPitchMax - cli.characterPitchMin;
                    characterLoop.set_pitch((float)(pitchRange * throttle) + cli.characterPitchMin);
                }
                if (steadyTime < EngineEquipConsts.THROTTLE_STEADY_TIME)
                {
                    attenuation += dt * EngineEquipConsts.DELTA_THROTTLE_ATTEN_MOD_CHANGING;
                    attenuation = attenuation < 0.0f ? attenuation : 0.0f;
                }
                else
                {
                    attenuation += dt * EngineEquipConsts.DELTA_THROTTLE_ATTEN_MOD_STEADY;
                    attenuation = -EngineEquipConsts.THROTTLE_ATTEN_MOD_RANGE < attenuation ? attenuation : -EngineEquipConsts.THROTTLE_ATTEN_MOD_RANGE;
                }
                characterLoop.set_volume(attenuation);
            }
        }
        else if (cruiseLoop != null && cruiseLoop.IsOn())
        {
            cruiseTime += dt;
            float volume = 0.0f;
            if (cruiseTime > EngineEquipConsts.CRUISE_STEADY_TIME)
            {
                volume = (cruiseTime - EngineEquipConsts.CRUISE_STEADY_TIME) *
                    EngineEquipConsts.DELTA_CRUISE_ATTEN_MOD_STEADY;
                volume = -EngineEquipConsts.CRUISE_ATTEN_MOD_RANGE < volume ? volume : -EngineEquipConsts.CRUISE_ATTEN_MOD_RANGE;
            }
            cruiseLoop.set_volume(volume);
        }
        else
        {
            cruiseTime = 0.0f;
        }
    }

    public void set_cruise_state(int state)
    {
        switch (state)
        {
            case CRUISE_OFF:
                if (cruiseState == CRUISE_ON || cruiseState == CRUISE_CHARGING)
                {
                    if (cruiseState == CRUISE_ON)
                    {
                        RestartSound(cruiseStop);
                        StopSound(cruiseLoop);
                    }
                    else
                    {
                        StopSound(cruiseStart);
                    }
                    PlaySoundA(rumble);
                    PlaySoundA(characterLoop);
                }
                break;

            case CRUISE_DISRUPTED:
                if (cruiseState == CRUISE_ON)
                {
                    StopSound(cruiseLoop);
                    RestartSound(cruiseDisrupt);
                }
                else
                {
                    StopSound(cruiseStart);
                    RestartSound(cruiseBackfire);
                }
                PlaySoundA(rumble);
                PlaySoundA(characterLoop);

                if (disruptEffect != null)
                {
                    Transform offset = Transform.Identity;
                    foreach (ExhaustNozzleInfo nozzle in engine()!.nozzles)
                    {
                        if (nozzle.GetHardpointOffset_NS(ref offset))
                        {
                            basicEffectFactory.create(disruptEffect, owner, nozzle.hardpoint, offset, null);
                        }
                    }
                }
                break;

            case CRUISE_CHARGING:
                StopSound(rumble);
                StopSound(characterStart);
                StopSound(characterLoop);
                StopSound(engineKill);
                RestartSound(cruiseStart);
                break;

            case CRUISE_ON:
                StopSound(rumble);
                StopSound(characterStart);
                StopSound(characterLoop);
                StopSound(engineKill);
                if (cruiseLoop != null)
                {
                    cruiseLoop.play();
                }
                break;

            default:
                break;
        }

        if (state != CRUISE_ON)
        {
            cruiseTime = 0.0f;
        }
        cruiseState = state;
    }

    public void set_killed(bool killed)
    {
        if (killed)
        {
            StopSound(rumble);
            StopSound(characterLoop);
            StopSound(characterStart);
            if (cruiseStop != null && cruiseStop.IsOn())
            {
                return;
            }
            RestartSound(engineKill);
        }
        else
        {
            StopSound(engineKill);
            if (rumble != null)
            {
                rumble.play();
            }
            if (characterLoop != null)
            {
                characterLoop.play();
            }
            RestartSound(characterStart);
        }
    }

    public void create_effects()
    {
        Archetype_Client.CliEQEngine? cli = cliarch();

        EffectArch? flameArch = null;
        if (!cli!.flameEffect.IsEmpty())
        {
            flameArch = EffectArch_Find(cli.flameEffect.id);
        }

        EffectArch? trailArch = null;
        EffectArch? playerTrailArch = null;
        if (owner!.get_id() != playerShip)
        {
            if (!cli.trailEffect.IsEmpty())
            {
                trailArch = EffectArch_Find(cli.trailEffect.id);
            }
        }
        else if (!cli.trailEffectPlayer.IsEmpty())
        {
            playerTrailArch = EffectArch_Find(cli.trailEffectPlayer.id);
        }

        if (flameArch == null && trailArch == null && playerTrailArch == null)
        {
            return;
        }

        void startEffect(Effect effect, EffectArch? arch, ExhaustNozzleInfo info, in Transform offset, EffectRef @ref)
        {
            effect.attach(owner, info.hardpoint, offset);
            if (effect.start_effect(arch))
            {
                @ref.CopyFrom(effect);
            }
            effect.release();
        }

        Transform offset = Transform.Identity;
        foreach (ExhaustNozzleInfo info in engine()!.nozzles)
        {
            if (!info.GetHardpointOffset_NS(ref offset))
            {
                continue;
            }

            nozzles.push_back(new EngineNozzle());
            EngineNozzle nozzle = nozzles.back();
            nozzle.archGroup = info.subObjID;

            if (flameArch != null)
            {
                startEffect(new ParticleEffect(0), flameArch, info, offset, nozzle.flame);
            }
            if (trailArch != null)
            {
                startEffect(new EngineTrailEffect(), trailArch, info, offset, nozzle.trail);
            }
            else if (playerTrailArch != null)
            {
                startEffect(new ParticleEffect(0), playerTrailArch, info, offset, nozzle.trail);
            }
        }
    }

    public int get_nozzle_center(ref Vector center)
    {
        CEEngine? eng = engine();
        if (eng!.nozzles.empty())
        {
            return 0;
        }

        int count = 0;
        Transform offset = Transform.Identity;
        foreach (ExhaustNozzleInfo info in eng.nozzles)
        {
            if (info.GetHardpointOffset_NS(ref offset))
            {
                Transform world = DALib.Engine.GetTransform(info.hardpoint) * offset;
                Transform local = owner!.get_transform().Inverse() * world;
                center += local.Translation;
                count++;
            }
        }

        if (count != 0)
        {
            center /= (float)count;
        }
        return count;
    }

    public void create_sounds()
    {
        Vector center = new Vector(0.0f, 0.0f, 0.0f);
        if (get_nozzle_center(ref center) == 0 && !engine_arch()!.indestructible)
        {
            return;
        }
        if (ClientDALib.Sound == null)
        {
            return;
        }

        Transform offset;
        offset = Transform.Identity;
        offset.Translation = center;

        Archetype_Client.CliEQEngine? cli = cliarch();
        float inner = (float)cli!.insideSoundCone;
        float outer = (float)cli.outsideSoundCone;
        float coneAttenuation = cli.outsideConeAttenuation;

        EngineSource? createSound(in ID_String name, bool cone, bool loop)
        {
            EngineSource? sound = CreateEngineSound(name);
            if (sound != null)
            {
                if (cone)
                {
                    sound.set_cone_angles(inner, outer);
                    sound.set_cone_outside_volume(coneAttenuation);
                }
                sound.attach(owner!.get_index(), offset);
                sound.set_loop(loop);
            }
            return sound;
        }

        rumble = createSound(cli.rumbleSound, true, true);
        characterStart = createSound(cli.characterStartSound, true, false);
        characterLoop = createSound(cli.characterLoopSound, true, true);
        engineKill = createSound(cli.engineKillSound, false, false);
        cruiseStart = createSound(cli.cruiseStartSound, true, false);
        cruiseLoop = createSound(cli.cruiseLoopSound, true, true);
        cruiseStop = createSound(cli.cruiseStopSound, true, false);
        cruiseDisrupt = createSound(cli.cruiseDisruptSound, false, false);
        cruiseBackfire = createSound(cli.cruiseBackfireSound, false, false);

        if (engine()!.IsCruiseEngaged())
        {
            if (cruiseLoop != null)
            {
                cruiseLoop.play();
            }
        }
        else
        {
            if (rumble != null)
            {
                rumble.play();
            }
            if (characterStart != null)
            {
                characterStart.play();
            }
            if (characterLoop != null)
            {
                characterLoop.play();
            }
        }
    }

    public void release_sounds()
    {
        ReleaseSound(ref rumble);
        ReleaseSound(ref characterStart);
        ReleaseSound(ref characterLoop);
        ReleaseSound(ref engineKill);
        ReleaseSound(ref cruiseStart);
        ReleaseSound(ref cruiseLoop);
        ReleaseSound(ref cruiseStop);
        ReleaseSound(ref cruiseDisrupt);
        ReleaseSound(ref cruiseBackfire);
    }

    public void update_sound_offsets()
    {
        Vector center = new Vector(0.0f, 0.0f, 0.0f);
        if (get_nozzle_center(ref center) == 0 && !engine_arch()!.indestructible)
        {
            release_sounds();
        }

        Transform offset = new Transform(center);
        foreach (EngineSource? sound in new EngineSource?[] { rumble, characterStart, characterLoop, engineKill, cruiseStart, cruiseLoop, cruiseStop,
            cruiseDisrupt, cruiseBackfire })
        {
            if (sound != null)
            {
                sound.attach(owner!.get_index(), offset);
            }
        }
    }
}

internal static partial class CliEngine_cpp
{
    internal static readonly uint ENGINE_DESTROYED = CreateID("engine_destroyed");
    internal const int AUDIO_THRUSTER_SPEED = 2;

    internal static EngineSource? CreateEngineSound(in ID_String name)
    {
        if (!name.IsEmpty())
        {
            Archetype_Client.ISound? sound = SoundArch_Find(name);
            if (sound != null)
            {
                return new EngineSource(sound);
            }
        }
        return null;
    }

    internal static void RestartSound(EngineSource? sound)
    {
        if (sound != null)
        {
            if (sound.IsOn())
            {
                sound.set_offset(0);
            }
            else
            {
                sound.play();
            }
        }
    }

    internal static void StopSound(EngineSource? sound)
    {
        if (sound != null)
        {
            sound.stop();
        }
    }

    internal static void PlaySoundA(EngineSource? sound)
    {
        if (sound != null && !sound.IsOn())
        {
            sound.play();
        }
    }

    internal static void ReleaseSound(ref EngineSource? sound)
    {
        if (sound != null)
        {
            sound.stop();
            sound.Release();
            sound = null;
        }
    }

    internal static float TargetThrottle(CliEngine? engine)
    {
        if (!engine!.equip!.IsActive())
        {
            return 0.0f;
        }
        if (engine.engine()!.IsCruiseEngaged())
        {
            return 1.0f;
        }
        return CShip.cast(engine.owner)!.get_throttle();
    }
}
