using System;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Rendering.Alchemy;

namespace Liberty.Client.Flight;

public class ParticleEffect : Effect
{
    public override bool IsActive() => true;

    public FxEffect? AlchemyEffect;
    public FxNode? Node;
    public float Radius;
    public float RunTimeLeft;
    public bool Shown;
    public bool OwnsAlchemy;
    public bool OwnsLook;
    public bool Started;
    public float Lod;

    public ParticleEffect(EffectType kind) : base(kind)
    {
        RunTimeLeft = -1.0f;
        Lod = 1.0f;
    }

    public override void Delete()
    {
        if (OwnsAlchemy)
        {
            ReleaseAlchemy();
        }
        if (OwnsLook && Look != null)
        {
            Look.Release();
        }
        base.Delete();
    }

    public void ReleaseAlchemy()
    {
        if (AlchemyEffect != null)
        {
            AlchemyEffect.RemoveNodes();
            AlchemyEffect.Dispose();
            AlchemyEffect = null;
        }
        if (Node != null)
        {
            RenderHost.Alchemy.RemoveNode(Node);
            Node.Release();
            Node = null;
        }
    }

    public override bool StartEffect(EffectArchetype? archetype)
    {
        Stopped = true;
        Started = false;
        if (archetype == null)
        {
            Log.Warning("ParticleEffect.StartEffect: archetype invalid (no archetype passed)");
            Stop();
            return false;
        }
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles) || !RenderHost.Started)
        {
            Stop();
            return false;
        }

        base.StartEffect(archetype);
        if (EffectTypes.Get(Kind) is not { } effectType)
        {
            Log.Warning($"no type info specified for {archetype.Nickname.GetString()}");
            Stop();
            return false;
        }

        if (effectType.Priority < EffectSystem.MinimumPriority && effectType.GenericPriority >= EffectSystem.MinimumPriority && archetype.GenericEffect != null)
        {
            Look = archetype.GenericEffect;
            Priority = effectType.GenericPriority;
        }
        else
        {
            Look = archetype.VisualEffect;
            Priority = effectType.Priority;
        }
        if (Look == null)
        {
            Log.Warning("ParticleEffect.StartEffect: archetype invalid (no visual effect archetype specified)");
            Stop();
            return false;
        }

        Started = true;
        Stopped = false;
        RunTimeLeft = effectType.RunTime;
        Radius = effectType.Radius;
        if (IsActive())
        {
            AddToKindList();
        }
        return Started;
    }

    public bool CreateAlchemy()
    {
        if (OwnsAlchemy)
        {
            return true;
        }
        if (!Started)
        {
            return false;
        }

        Node = RenderHost.Alchemy.CreateNode();
        if (Node == null)
        {
            Log.Warning($"ParticleEffect.CreateAlchemy: could not create the effect tree for {Require(Look).Nickname.GetString()}");
            Started = false;
            return false;
        }

        VisualEffectArchetype look = Require(Look);
        look.AddRef();
        OwnsLook = true;
        AlchemyEffect = RenderHost.Alchemy.Runtime.EffectLibrary.Create(Node, (uint)look.EffectCrc);
        if (AlchemyEffect == null)
        {
            Node.Release();
            Node = null;
            if (RenderHost.Alchemy.Runtime.EffectLibrary.Get((uint)look.EffectCrc) == null)
            {
                Log.Error($"could not find alchemy effect ({look.Nickname.GetString()}) in file ({(string)look.Alchemy})");
                return false;
            }
            Log.Error(
                $"ParticleEffect.CreateAlchemy: could not create effect ({look.Nickname.GetString()}) in file ({(string)look.Alchemy}) ... Effect is most likely corrupted");
            Started = false;
            return false;
        }

        FxNode root = RenderHost.Alchemy.Root;
        RenderHost.Alchemy.AddNode(root, Node);
        OwnsAlchemy = true;
        return true;
    }

    public override void Stop()
    {
        if (AlchemyEffect == null)
        {
            base.Stop();
            return;
        }
        AddToKindList();
        Detach();
        if (RunTimeLeft < 0.0f || RunTimeLeft > 1.0f)
        {
            RunTimeLeft = 1.0f;
        }
        AlchemyEffect.RemoveEmitters();
    }

    public override float GetSphere(ref Vector center)
    {
        Transform world = GetWorldTransform();
        center = world.Translation;
        return Radius;
    }

    public override bool UpdateVisibility(float seconds, IRenderCamera camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return false;
        }

        if (Owner.Get() is { } @object)
        {
            ClientGameObject gameObject = (ClientGameObject)@object;
            if (gameObject.Kind == ObjectKind.Ship || gameObject.Kind == ObjectKind.Solar)
            {
                EquippedObject? equippedObject = EquippedObject.Cast(gameObject.Link.CommonObject);
                if (equippedObject != null && equippedObject.CloakPercentage >= 1.0f)
                {
                    return false;
                }
                if (CameraNebula.Current != null)
                {
                    float immersion = 0.0f;
                    Nebulae.Nebula? nebula = gameObject.GetZone(ref immersion);
                    if (nebula == null)
                    {
                        if (CameraNebula.State == NebulaView.Inside)
                        {
                            return false;
                        }
                    }
                    else if (nebula != CameraNebula.Current)
                    {
                        return false;
                    }
                    else
                    {
                        Transform world = Transform.Identity;
                        GetWorldTransform(ref world);
                        if ((world.Translation - camera.Position).MagnitudeSquared() > CameraNebula.FadeDistanceSquared)
                        {
                            return false;
                        }
                    }
                }
            }
        }

        if (Priority >= EffectSystem.MinimumPriority)
        {
            Vector center = default;
            float radius = GetSphere(ref center);
            Vector view = camera.InverseTransform.RotateTranslate(center);
            float depth = -view.Z;
            if (depth + radius > camera.ZNear)
            {
                EffectTypeInfo effectType = EffectTypes.Require(Kind);
                float distance = (effectType.DrawDistanceRange[1] - effectType.DrawDistanceRange[0]) * (1.0f - EffectSystem.MinimumPriority) + effectType.DrawDistanceRange[0];
                if (depth - radius < distance)
                {
                    if (ClientConfig.IsOptionOn(ConfigOption.AlchemyLod))
                    {
                        if (!EffectLods.GetScale(Kind, camera, depth, ref Lod))
                        {
                            Lod = 0.0f;
                            return Shown;
                        }
                    }
                    EngineCamera engineCamera = (EngineCamera)camera;
                    Shown = radius >= MathF.Abs(view.X) * engineCamera.Right.X + view.Z * engineCamera.Right.Z &&
                        radius >= MathF.Abs(view.Y) * engineCamera.Top.Y + view.Z * engineCamera.Top.Z;
                }
            }
        }
        return Shown;
    }

    public override bool Update(float seconds, IRenderCamera camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return false;
        }
        if (FrameTiming.IsGameSuspended())
        {
            return true;
        }

        if (!Started || (RunTimeLeft > 0.0f && (RunTimeLeft -= seconds) <= 0.0f) ||
            (OwnsAlchemy && !Require(AlchemyEffect).HasAppearances()))
        {
            base.Stop();
            return false;
        }

        if (EffectTypes.Get(Kind) is not { } effectType)
        {
            Log.Warning("effect shouldnt have gotten created w/o type info");
            return false;
        }

        if (!effectType.UpdateOffscreen && !Shown)
        {
            return false;
        }
        if (!CreateAlchemy())
        {
            Stop();
            return false;
        }
        if (AlchemyEffect != null)
        {
            Transform world = GetWorldTransform();
            SetLod(Lod);
            AlchemyEffect.SetTransform(FxTransformSelector.World, world);
            AlchemyEffect.UpdateTransforms();
            AlchemyEffect.Update(seconds);
        }
        return true;
    }

    public override void Draw(IRenderCamera camera)
    {
        Shown = false;
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return;
        }
        AlchemyEffect?.Draw(camera);
    }

    public override void SetStrength(float strength)
    {
        if (AlchemyEffect != null)
        {
            if (strength < 0.0f)
            {
                strength = 0.0f;
            }
            else if (strength > 1.0f)
            {
                strength = 1.0f;
            }
            AlchemyEffect.SetParameter(strength);
        }
    }

    public virtual void SetLod(float level)
    {
        if (AlchemyEffect != null)
        {
            if (level < 0.0f)
            {
                level = 0.0f;
            }
            else if (level > 1.0f)
            {
                level = 1.0f;
            }
            AlchemyEffect.SetLod(level);
        }
        else
        {
            Log.Warning("Trying to set LOD on effect that does not exist");
        }
    }
}
