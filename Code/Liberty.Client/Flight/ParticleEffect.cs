using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class ParticleEffect : Effect
{
    public override bool IsActive()
    {
        return true;
    }

    public global::Liberty.Rendering.Alchemy.FxEffect? AlchemyEffect;
    public global::Liberty.Rendering.Alchemy.FxNode? Node;
    public float Radius;
    public float RunTimeLeft;
    public bool Shown;
    public bool OwnsAlchemy;
    public bool OwnsLook;
    public bool Started;
    public float Lod;

    public ParticleEffect(int kind) : base(kind)
    {
        AlchemyEffect = null;
        Node = null;
        RunTimeLeft = -1.0f;
        Shown = false;
        OwnsAlchemy = false;
        OwnsLook = false;
        Started = false;
        Lod = 1.0f;
    }

    protected override void Destruct()
    {
        if (OwnsAlchemy)
        {
            ReleaseAlchemy();
        }
        if (OwnsLook && Look != null)
        {
            Look.Release();
        }
        base.Destruct();
    }

    public void ReleaseAlchemy()
    {
        if (AlchemyEffect != null)
        {
            AlchemyEffect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.All);
            AlchemyEffect.Release();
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
            GameLog.Warning("ParticleEffect.StartEffect: archetype invalid (no archetype passed)");
            Stop();
            return false;
        }
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles) || RenderHost.Alchemy == null)
        {
            Stop();
            return false;
        }

        base.StartEffect(archetype);
        EffectTypeInfo? effectType = EffectTypes.Get(Kind);
        if (effectType == null)
        {
            GameLog.Warning($"no type info specified for {archetype.Nickname.GetString()}");
            Stop();
            return false;
        }

        if (effectType.Priority < EffectSystem.GetMinimumPriority() && effectType.GenericPriority >= EffectSystem.GetMinimumPriority() && archetype.GenericEffect != null)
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
            GameLog.Warning("ParticleEffect.StartEffect: archetype invalid (no visual effect archetype specified)");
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
            GameLog.Warning($"ParticleEffect.CreateAlchemy: could not create the effect tree for {Look.Nickname.GetString()}");
            Started = false;
            return false;
        }

        Look.AddRef();
        OwnsLook = true;
        AlchemyEffect = RenderHost.Alchemy.Runtime.EffectLibrary.Create(Node, (uint)Look.EffectCrc);
        if (AlchemyEffect == null)
        {
            Node.Release();
            Node = null;
            if (RenderHost.Alchemy.Runtime.EffectLibrary.Get((uint)Look.EffectCrc) == null)
            {
                GameLog.Error($"could not find alchemy effect ({Look.Nickname.GetString()}) in file ({(string)Look.Alchemy})");
                return false;
            }
            GameLog.Error(
                $"ParticleEffect.CreateAlchemy: could not create effect ({Look.Nickname.GetString()}) in file ({(string)Look.Alchemy}) ... Effect is most likely corrupted");
            Started = false;
            return false;
        }

        global::Liberty.Rendering.Alchemy.FxNode root = RenderHost.Alchemy.Root;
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
        AlchemyEffect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Emitter);
    }

    public override float GetSphere(ref Vector center)
    {
        Transform world = GetWorldTransform();
        center = world.Translation;
        return Radius;
    }

    public override bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return false;
        }

        SpaceObject? @object = Owner.Get();
        if (@object != null)
        {
            ClientGameObject gameObject = (ClientGameObject)@object;
            if (gameObject.Kind == (int)ObjectKind.Ship || gameObject.Kind == (int)ObjectKind.Solar)
            {
                EquippedObject? equippedObject = EquippedObject.Cast(gameObject.Link.CommonObject);
                if (equippedObject != null && equippedObject.GetCloakPercentage() >= 1.0f)
                {
                    return false;
                }
                if (CameraNebula.Current != null)
                {
                    float immersion = 0.0f;
                    INebula? nebula = gameObject.GetZone(ref immersion);
                    if (nebula == null)
                    {
                        if (CameraNebula.State == CameraNebula.Inside)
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

        if (Priority >= EffectSystem.GetMinimumPriority())
        {
            Vector center = default;
            float radius = GetSphere(ref center);
            Vector view = camera.InverseTransform.RotateTranslate(center);
            float depth = -view.Z;
            if (depth + radius > camera.ZNear)
            {
                EffectTypeInfo? effectType = EffectTypes.Get(Kind);
                float distance = (effectType.DrawDistanceRange[1] - effectType.DrawDistanceRange[0]) * (1.0f - EffectSystem.GetMinimumPriority()) + effectType.DrawDistanceRange[0];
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
                    Shown = radius >= global::System.MathF.Abs(view.X) * engineCamera.Right.X + view.Z * engineCamera.Right.Z &&
                        radius >= global::System.MathF.Abs(view.Y) * engineCamera.Top.Y + view.Z * engineCamera.Top.Z;
                }
            }
        }
        return Shown;
    }

    public override bool Update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera? camera)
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
            (OwnsAlchemy && AlchemyEffect.LacksNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Appearance)))
        {
            base.Stop();
            return false;
        }

        EffectTypeInfo? effectType = EffectTypes.Get(Kind);
        if (effectType == null)
        {
            GameLog.Warning("effect shouldnt have gotten created w/o type info");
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
            AlchemyEffect.SetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.World, world);
            AlchemyEffect.UpdateTransforms();
            AlchemyEffect.Update(seconds);
        }
        return true;
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Shown = false;
        if (!ClientConfig.IsOptionOn(ConfigOption.Particles))
        {
            return;
        }
        if (AlchemyEffect != null)
        {
            AlchemyEffect.Draw(camera);
        }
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
            GameLog.Warning("Trying to set LOD on effect that does not exist");
        }
    }
}
