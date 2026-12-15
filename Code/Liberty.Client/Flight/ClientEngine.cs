using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Audio;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Common.Notifications;

namespace Liberty.Client.Flight;

public class ClientEngine : ClientEquip
{
    public void RemoveEffects()
    {
        foreach (EngineNozzle nozzle in Nozzles)
        {
            if (nozzle.Flame.ToEffect() is { } flame)
            {
                flame.Stop();
                nozzle.Flame.Release();
            }
            if (nozzle.Trail.ToEffect() is { } trail)
            {
                trail.Stop();
                nozzle.Trail.Release();
            }
        }
        Nozzles.Clear();
    }

    public Archetype.Engine EngineArchetype()
    {
        return (Archetype.Engine)RequiredEquipment.GetArchetype();
    }

    public List<EngineNozzle> Nozzles = [];

    public float EffectThrottle;

    public float SteadyTime;

    public float CruiseTime;

    public float CharacterLoopAttenuation;

    public float MaxSpeed;

    public EngineEquip.CruiseState CruiseState;

    public EngineSource? Rumble;

    public EngineSource? CharacterStart;

    public EngineSource? CharacterLoop;

    public EngineSource? EngineKill;

    public EngineSource? CruiseStart;

    public EngineSource? CruiseLoop;

    public EngineSource? CruiseStop;

    public EngineSource? CruiseDisrupt;

    public EngineSource? CruiseBackfire;

    public EffectArchetype? DisruptEffect;

    internal static readonly uint s_engineDestroyed = NicknameId.Create("engine_destroyed");

    internal const int AudioThrusterSpeed = 2;

    internal static void RestartSound(EngineSource? sound)
    {
        if (sound != null)
        {
            if (sound.IsOn())
            {
                sound.SetOffset(0);
            }
            else
            {
                sound.Play();
            }
        }
    }

    internal static void StopSound(EngineSource? sound)
    {
        if (sound != null)
        {
            sound.Stop();
        }
    }

    internal static void EnsurePlaying(EngineSource? sound)
    {
        if (sound != null && !sound.IsOn())
        {
            sound.Play();
        }
    }

    internal static void ReleaseSound(ref EngineSource? sound)
    {
        if (sound != null)
        {
            sound.Stop();
            sound.Release();
            sound = null;
        }
    }

    internal static float TargetThrottle(ClientEngine engine)
    {
        if (!engine.RequiredEquipment.IsActive())
        {
            return 0.0f;
        }
        if (engine.RequiredEngine.IsCruiseEngaged())
        {
            return 1.0f;
        }
        return ((Ship)engine.Owner.RequiredCommonObject).GetThrottle();
    }

    public ClientEngine(Equip equipment, ClientGameObject owner) : base(equipment, owner)
    {
        EffectThrottle = 0.0f;
        SteadyTime = 0.0f;
        CruiseTime = 0.0f;
        CharacterLoopAttenuation = 0.0f;
        MaxSpeed = 0.0f;
        CruiseState = EngineEquip.CruiseState.Off;
        Rumble = null;
        CharacterStart = null;
        CharacterLoop = null;
        EngineKill = null;
        CruiseStart = null;
        CruiseLoop = null;
        CruiseStop = null;
        CruiseDisrupt = null;
        CruiseBackfire = null;
        DisruptEffect = null;

        MaxSpeed = ((Ship)this.Owner.RequiredCommonObject).GetSpeed(1.0f, MotionEstimate.ThrustEquipType.Normal);
        if (ClientConfig.GetOption(ConfigOption.Audio) == AudioThrusterSpeed)
        {
            MaxSpeed = ((Ship)this.Owner.RequiredCommonObject).GetSpeed(1.0f, MotionEstimate.ThrustEquipType.Thruster);
        }

        if (!RequiredClientArchetype.CruiseDisruptEffect.IsEmpty())
        {
            DisruptEffect = Require(EffectArchetype.Find(RequiredClientArchetype.CruiseDisruptEffect.Id));
            DisruptEffect.AddRef();
        }

        CreateEffects();
        CreateSounds();
    }

    protected override void Destruct()
    {
        RemoveEffects();
        ReleaseSounds();
        if (DisruptEffect != null)
        {
            DisruptEffect.Release();
        }
        base.Destruct();
    }

    public override void Notify(Notification notification)
    {
        switch (notification)
        {
            case EquipDeactivatedNotification:
                SetKilled(true);
                break;

            case EquipActivatedNotification:
                SetKilled(false);
                break;

            case EquipDisconnectingNotification:
                RemoveEffects();
                ReleaseSounds();
                if (OwnerIsLivingPlayer())
                {
                    Messaging.Say(s_engineDestroyed);
                }
                break;

            case CollisionGroupDestroyedNotification destroyed:
                foreach (EngineNozzle nozzle in Nozzles)
                {
                    if (nozzle.ArchetypeGroup == destroyed.Group)
                    {
                        if (nozzle.Flame.ToEffect() is { } flame)
                        {
                            flame.Stop();
                            nozzle.Flame.Release();
                        }
                        if (nozzle.Trail.ToEffect() is { } trail)
                        {
                            trail.Stop();
                            nozzle.Trail.Release();
                        }
                    }
                }
                UpdateSoundOffsets();
                break;

            case CruiseStateNotification cruise:
                SetCruiseState(cruise.State);
                break;

            default:
                break;
        }

        base.Notify(notification);
    }

    public float NextThrottle(float target, float deltaTime)
    {
        float delta = (target - EffectThrottle) * deltaTime;
        float maxDelta = deltaTime * EngineConstants.MaxDeltaFxThrottle;
        if (global::System.MathF.Abs(delta) < maxDelta)
        {
            return target;
        }
        if (delta > 0.0f)
        {
            return maxDelta + EffectThrottle;
        }
        return EffectThrottle - maxDelta;
    }

    public override bool Update(float deltaTime)
    {
        if (Equipment != null)
        {
            float throttle = NextThrottle(TargetThrottle(this), deltaTime);

            if (throttle == EffectThrottle)
            {
                SteadyTime += deltaTime;
            }
            else
            {
                SteadyTime = 0.0f;
            }

            float strength = throttle * EngineConstants.MaxEngineFxThrottle;
            if (RequiredEngine.IsCruiseEngaged())
            {
                float elapsed = RequiredEngine.CruiseChargeTimeElapsed;
                if (elapsed > 0.0f)
                {
                    float chargeTime = RequiredEngine.EngineArchetype().CruiseChargeTime;
                    if (chargeTime > 0.0f)
                    {
                        strength = (1.0f - EngineConstants.MaxEngineFxThrottle) * (elapsed / chargeTime) +
                            throttle * EngineConstants.MaxEngineFxThrottle;
                    }
                    else
                    {
                        strength = throttle;
                    }
                }
            }

            foreach (EngineNozzle nozzle in Nozzles)
            {
                if (nozzle.Flame.ToEffect() is { } flame)
                {
                    flame.SetStrength(strength < 0.0f ? 0.0f : strength);
                }
                if (nozzle.Trail.ToEffect() is { } trail)
                {
                    trail.SetStrength(strength < 0.0f ? 0.0f : strength);
                }
            }

            UpdateSounds(throttle, deltaTime);
            EffectThrottle = throttle;
        }

        return base.Update(deltaTime);
    }

    public void UpdateSounds(float throttle, float deltaTime)
    {
        if (!RequiredEquipment.IsActive())
        {
            return;
        }

        ArchetypeClient.Engine clientArchetype = RequiredClientArchetype;
        if (!RequiredEngine.IsCruiseEngaged())
        {
            if (Rumble != null)
            {
                bool inLane = false;
                Owner.IsUsingTradelane(ref inLane);
                float speed = Owner.GetVelocity().Magnitude();
                if (speed > 0.001 && !inLane)
                {
                    EnsurePlaying(Rumble);

                    speed = speed / MaxSpeed;
                    if (ClientConfig.GetOption(ConfigOption.Audio) == AudioThrusterSpeed)
                    {
                        speed = 1.0f < speed ? 1.0f : speed;
                    }
                    double pitchRange = clientArchetype.RumblePitchMax - clientArchetype.RumblePitchMin;
                    Rumble.SetPitch((float)(pitchRange * speed) + clientArchetype.RumblePitchMin);
                    double attenuationRange = clientArchetype.RumbleAttenuationMax - clientArchetype.RumbleAttenuationMin;
                    Rumble.SetVolume((float)(attenuationRange * speed) + clientArchetype.RumbleAttenuationMin);
                }
                else if (Rumble.IsOn())
                {
                    Rumble.Stop();
                }
            }

            if (CharacterLoop != null)
            {
                EnsurePlaying(CharacterLoop);
                if (CharacterLoop.IsOn())
                {
                    double pitchRange = clientArchetype.CharacterPitchMax - clientArchetype.CharacterPitchMin;
                    CharacterLoop.SetPitch((float)(pitchRange * throttle) + clientArchetype.CharacterPitchMin);
                }
                if (SteadyTime < EngineConstants.ThrottleSteadyTime)
                {
                    CharacterLoopAttenuation += deltaTime * EngineConstants.DeltaThrottleAttenuationChanging;
                    CharacterLoopAttenuation = CharacterLoopAttenuation < 0.0f ? CharacterLoopAttenuation : 0.0f;
                }
                else
                {
                    CharacterLoopAttenuation += deltaTime * EngineConstants.DeltaThrottleAttenuationSteady;
                    CharacterLoopAttenuation = -EngineConstants.ThrottleAttenuationRange < CharacterLoopAttenuation ? CharacterLoopAttenuation : -EngineConstants.ThrottleAttenuationRange;
                }
                CharacterLoop.SetVolume(CharacterLoopAttenuation);
            }
        }
        else if (CruiseLoop != null && CruiseLoop.IsOn())
        {
            CruiseTime += deltaTime;
            float volume = 0.0f;
            if (CruiseTime > EngineConstants.CruiseSteadyTime)
            {
                volume = (CruiseTime - EngineConstants.CruiseSteadyTime) *
                    EngineConstants.DeltaCruiseAttenuationSteady;
                volume = -EngineConstants.CruiseAttenuationRange < volume ? volume : -EngineConstants.CruiseAttenuationRange;
            }
            CruiseLoop.SetVolume(volume);
        }
        else
        {
            CruiseTime = 0.0f;
        }
    }

    public void SetCruiseState(EngineEquip.CruiseState state)
    {
        switch (state)
        {
            case EngineEquip.CruiseState.Off:
                if (CruiseState == EngineEquip.CruiseState.Charged || CruiseState == EngineEquip.CruiseState.Charging)
                {
                    if (CruiseState == EngineEquip.CruiseState.Charged)
                    {
                        RestartSound(CruiseStop);
                        StopSound(CruiseLoop);
                    }
                    else
                    {
                        StopSound(CruiseStart);
                    }
                    EnsurePlaying(Rumble);
                    EnsurePlaying(CharacterLoop);
                }
                break;

            case EngineEquip.CruiseState.Disrupted:
                if (CruiseState == EngineEquip.CruiseState.Charged)
                {
                    StopSound(CruiseLoop);
                    RestartSound(CruiseDisrupt);
                }
                else
                {
                    StopSound(CruiseStart);
                    RestartSound(CruiseBackfire);
                }
                EnsurePlaying(Rumble);
                EnsurePlaying(CharacterLoop);

                if (DisruptEffect != null)
                {
                    Transform offset = Transform.Identity;
                    foreach (ExhaustNozzleInfo nozzle in RequiredEngine.Nozzles)
                    {
                        if (nozzle.GetObjectSpaceFrame(ref offset))
                        {
                            CreateEffectFactory.Basic.Create(DisruptEffect, Owner, nozzle.Hardpoint, offset, null);
                        }
                    }
                }
                break;

            case EngineEquip.CruiseState.Charging:
                StopSound(Rumble);
                StopSound(CharacterStart);
                StopSound(CharacterLoop);
                StopSound(EngineKill);
                RestartSound(CruiseStart);
                break;

            case EngineEquip.CruiseState.Charged:
                StopSound(Rumble);
                StopSound(CharacterStart);
                StopSound(CharacterLoop);
                StopSound(EngineKill);
                if (CruiseLoop != null)
                {
                    CruiseLoop.Play();
                }
                break;

            default:
                break;
        }

        if (state != EngineEquip.CruiseState.Charged)
        {
            CruiseTime = 0.0f;
        }
        CruiseState = state;
    }

    public void SetKilled(bool killed)
    {
        if (killed)
        {
            StopSound(Rumble);
            StopSound(CharacterLoop);
            StopSound(CharacterStart);
            if (CruiseStop != null && CruiseStop.IsOn())
            {
                return;
            }
            RestartSound(EngineKill);
        }
        else
        {
            StopSound(EngineKill);
            if (Rumble != null)
            {
                Rumble.Play();
            }
            if (CharacterLoop != null)
            {
                CharacterLoop.Play();
            }
            RestartSound(CharacterStart);
        }
    }

    public void CreateEffects()
    {
        ArchetypeClient.Engine clientArchetype = RequiredClientArchetype;

        EffectArchetype? flameArchetype = null;
        if (!clientArchetype.FlameEffect.IsEmpty())
        {
            flameArchetype = EffectArchetype.Find(clientArchetype.FlameEffect.Id);
        }

        EffectArchetype? trailArchetype = null;
        EffectArchetype? playerTrailArchetype = null;
        if (Owner.GetId() != Player.ShipId)
        {
            if (!clientArchetype.TrailEffect.IsEmpty())
            {
                trailArchetype = EffectArchetype.Find(clientArchetype.TrailEffect.Id);
            }
        }
        else if (!clientArchetype.TrailEffectPlayer.IsEmpty())
        {
            playerTrailArchetype = EffectArchetype.Find(clientArchetype.TrailEffectPlayer.Id);
        }

        if (flameArchetype == null && trailArchetype == null && playerTrailArchetype == null)
        {
            return;
        }

        void StartEffect(Effect effect, EffectArchetype? archetype, ExhaustNozzleInfo exhaustNozzle, in Transform offset, EffectReference reference)
        {
            effect.Attach(Owner, exhaustNozzle.Hardpoint, offset);
            if (effect.StartEffect(archetype))
            {
                reference.CopyFrom(effect);
            }
            effect.Release();
        }

        Transform offset = Transform.Identity;
        foreach (ExhaustNozzleInfo exhaustNozzle in RequiredEngine.Nozzles)
        {
            if (!exhaustNozzle.GetObjectSpaceFrame(ref offset))
            {
                continue;
            }

            EngineNozzle nozzle = new() { ArchetypeGroup = exhaustNozzle.SubObjectId };
            Nozzles.Add(nozzle);

            if (flameArchetype != null)
            {
                StartEffect(new ParticleEffect(EffectType.None), flameArchetype, exhaustNozzle, offset, nozzle.Flame);
            }
            if (trailArchetype != null)
            {
                StartEffect(new EngineTrailEffect(), trailArchetype, exhaustNozzle, offset, nozzle.Trail);
            }
            else if (playerTrailArchetype != null)
            {
                StartEffect(new ParticleEffect(EffectType.None), playerTrailArchetype, exhaustNozzle, offset, nozzle.Trail);
            }
        }
    }

    public int GetNozzleCenter(ref Vector center)
    {
        EngineEquip engine = RequiredEngine;
        if (engine.Nozzles.Count == 0)
        {
            return 0;
        }

        int count = 0;
        Transform offset = Transform.Identity;
        foreach (ExhaustNozzleInfo exhaustNozzle in engine.Nozzles)
        {
            if (exhaustNozzle.GetObjectSpaceFrame(ref offset))
            {
                Transform world = EngineHost.Engine.GetTransform(exhaustNozzle.Hardpoint) * offset;
                Transform local = Owner.GetTransform().Inverse() * world;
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

    public void CreateSounds()
    {
        Vector center = new Vector(0.0f, 0.0f, 0.0f);
        if (GetNozzleCenter(ref center) == 0 && !EngineArchetype().Indestructible)
        {
            return;
        }
        if (!ClientSoundManager.IsAvailable)
        {
            return;
        }

        Transform offset;
        offset = Transform.Identity;
        offset.Translation = center;

        ArchetypeClient.Engine clientArchetype = RequiredClientArchetype;
        float inner = (float)clientArchetype.InsideSoundCone;
        float outer = (float)clientArchetype.OutsideSoundCone;
        float coneAttenuation = clientArchetype.OutsideConeAttenuation;

        EngineSource? CreateSound(in IdString name, bool cone, bool loop)
        {
            EngineSource? sound = EngineSource.Create(name);
            if (sound != null)
            {
                if (cone)
                {
                    sound.SetConeAngles(inner, outer);
                    sound.SetConeOutsideVolume(coneAttenuation);
                }
                sound.Attach(Owner.GetIndex(), offset);
                sound.SetLoop(loop);
            }
            return sound;
        }

        Rumble = CreateSound(clientArchetype.RumbleSound, true, true);
        CharacterStart = CreateSound(clientArchetype.CharacterStartSound, true, false);
        CharacterLoop = CreateSound(clientArchetype.CharacterLoopSound, true, true);
        EngineKill = CreateSound(clientArchetype.EngineKillSound, false, false);
        CruiseStart = CreateSound(clientArchetype.CruiseStartSound, true, false);
        CruiseLoop = CreateSound(clientArchetype.CruiseLoopSound, true, true);
        CruiseStop = CreateSound(clientArchetype.CruiseStopSound, true, false);
        CruiseDisrupt = CreateSound(clientArchetype.CruiseDisruptSound, false, false);
        CruiseBackfire = CreateSound(clientArchetype.CruiseBackfireSound, false, false);

        if (RequiredEngine.IsCruiseEngaged())
        {
            if (CruiseLoop != null)
            {
                CruiseLoop.Play();
            }
        }
        else
        {
            if (Rumble != null)
            {
                Rumble.Play();
            }
            if (CharacterStart != null)
            {
                CharacterStart.Play();
            }
            if (CharacterLoop != null)
            {
                CharacterLoop.Play();
            }
        }
    }

    public void ReleaseSounds()
    {
        ReleaseSound(ref Rumble);
        ReleaseSound(ref CharacterStart);
        ReleaseSound(ref CharacterLoop);
        ReleaseSound(ref EngineKill);
        ReleaseSound(ref CruiseStart);
        ReleaseSound(ref CruiseLoop);
        ReleaseSound(ref CruiseStop);
        ReleaseSound(ref CruiseDisrupt);
        ReleaseSound(ref CruiseBackfire);
    }

    public void UpdateSoundOffsets()
    {
        Vector center = new Vector(0.0f, 0.0f, 0.0f);
        if (GetNozzleCenter(ref center) == 0 && !EngineArchetype().Indestructible)
        {
            ReleaseSounds();
        }

        Transform offset = new Transform(center);
        foreach (EngineSource? sound in new EngineSource?[] { Rumble, CharacterStart, CharacterLoop, EngineKill, CruiseStart, CruiseLoop, CruiseStop,
            CruiseDisrupt, CruiseBackfire })
        {
            if (sound != null)
            {
                sound.Attach(Owner.GetIndex(), offset);
            }
        }
    }

    public EngineEquip RequiredEngine => (EngineEquip)RequiredEquipment;

    public ArchetypeClient.Engine RequiredClientArchetype => RequiredEquipment.GetArchetype().RequireClientObject<ArchetypeClient.Engine>();
}
