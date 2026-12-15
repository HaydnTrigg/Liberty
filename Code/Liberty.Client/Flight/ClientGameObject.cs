using System;
using System.Collections.Generic;
using Liberty.Client.Bases;
using Liberty.Client.Common;
using Liberty.Client.Screens;
using Liberty.Game.Server.Space;

namespace Liberty.Client.Flight;

public abstract class ClientGameObject : LinkedSpaceObject
{
    public ArchetypeClient.Root RequiredClientArchetype => RequiredCommonObject.GetArchetype().RequireClientObject<ArchetypeClient.Root>();

    public ClientId OwnerPlayer()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.GetOwnerPlayer() : Space.GetClientId();
    }

    public override ObjectId GetId()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.GetId() : ObjectId.None;
    }

    public virtual bool IsFused()
    {
        return Fused;
    }

    public virtual bool IsVanished()
    {
        return Vanished;
    }

    public abstract bool FindCommonObject(ObjectId id);

    public virtual INebula? GetZone(ref float immersion)
    {
        immersion = ZoneImmersion;
        return Zone;
    }

    public virtual void ResetZone()
    {
        Zone = null;
        ZoneImmersion = 0.0f;
        ZoneTimer = 10.0f;
    }

    public ClientGameObject? Next;
    public ClientGameObject? Previous;
    public ObjectKind Kind;
    public ActionDatabase Actions = new();
    public EffectList Effects = new();
    public float ZoneTimer;
    public INebula? Zone;
    public float ZoneImmersion;
    public Archetype.Explosion? Explosion;
    public bool Vanished;
    public bool Fused;
    public bool TextLaidOut;
    public TextBlock Text = new();
    public int TextScreenWidth;
    public List<ObjectSound> HitSounds = [];
    public Effect?[] HitEffects = new Effect?[HitEffectSlots];
    public Standing Standing;
    public int CallsUntilAttitudeLookup;
    public bool Scanned;

    public ClientGameObject(ObjectKind kind)
    {
        Next = null;
        Previous = null;
        this.Kind = kind;
        ZoneTimer = 0.0f;
        Zone = null;
        ZoneImmersion = 0.0f;
        Explosion = null;
        Vanished = false;
        Fused = false;
        TextLaidOut = false;
        TextScreenWidth = 0;
        Standing = Standing.Neutral;
        CallsUntilAttitudeLookup = -1;
        Scanned = false;
    }

    protected override void Destruct()
    {
        Text.Clear();

        foreach (ObjectSound sound in HitSounds)
        {
            sound.Source.Stop();
            sound.Source.Release();
        }

        for (int slot = 0; slot < HitEffects.Length; slot++)
        {
            if (HitEffects[slot] is { } hitEffect)
            {
                hitEffect.Stop();
                hitEffect.Release();
                HitEffects[slot] = null;
            }
        }

        Effects.Clear(EffectType.None);
        Actions.Free();
        if (Explosion != null)
        {
            ExplosionResources.Release(Explosion);
        }
        if (Link.CommonObject != null)
        {
            Link.CommonObject.Release();
        }

        Text.Delete();
        Effects.Delete();
        Actions.Delete();
        base.Destruct();
    }

    public virtual void MakeCommonObject(Archetype.Root archetype)
    {
        CreateCommonObject(GameObject.Class.Object, archetype);
    }

    public void CreateCommonObject(GameObject.Class objectClass, Archetype.Root archetype)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Alloc(objectClass));
        archetype.CreateInstance(((ICommonObjectLink)this).GetCommonObject());
        EngineHost.Engine.UpdateInstance(RequiredCommonObject.Index, 0.0f);
    }

    public virtual void OnCreated()
    {
        IdString explosionArchetype = RequiredCommonObject.GetArchetype().ExplosionArchetype;
        if (!explosionArchetype.IsEmpty())
        {
            Explosion = Archetype.GetExplosion(explosionArchetype);
            if (Explosion != null)
            {
                ExplosionResources.AddReference(Explosion);
            }
            else
            {
                GameLog.Warning($"Archtype({RequiredCommonObject.GetArchetype().Nickname.GetString()}) explosion_arch({explosionArchetype.GetString()}) not found.");
            }
        }

        ObjectType type = ObjectType.None;
        QueryObjectType(ref type);
        if ((type.IsShip || type.IsSolar || type == ObjectType.Loot) && ((ClientSimple)this).Listed)
        {
            NeuroNet.Watch((ClientSimple)this);
        }
    }

    public void SetOwnerPlayer(ClientId client)
    {
        ((SimpleObject)RequiredCommonObject).SetOwnerPlayer(client);
    }

    public virtual float GetRadius(ref Vector center)
    {
        return RequiredCommonObject.HierarchyRadius(ref center);
    }

    public virtual ObjectLod GetLod(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod? forced)
    {
        if (forced != null && forced.Visibility != Engine.Cameras.Visibility.Undetermined)
        {
            return forced.Clone();
        }

        Vector center = default;
        float radius = GetRadius(ref center);
        Vector view = camera.InverseTransform.RotateTranslate(center);

        ObjectLod lod = new ObjectLod(camera.ObjectVisibility(view, radius), LodLevel.NotDrawn);
        if (lod.Visibility < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
        {
            return lod;
        }

        float distanceSquared = view.MagnitudeSquared();
        lod.Level = LodLevel.Near;
        ArchetypeClient.Root clientArchetype = RequiredClientArchetype;
        if (clientArchetype.DistanceRender > 0.0f)
        {
            if (distanceSquared < clientArchetype.DistanceRender * clientArchetype.DistanceRender)
            {
                return lod;
            }
            lod.Level = LodLevel.BeyondRenderDistance;
        }
        if (clientArchetype.LodRange > 0.0f && distanceSquared > clientArchetype.LodRange * clientArchetype.LodRange)
        {
            lod.Level = LodLevel.BeyondLodRange;
        }
        return lod;
    }

    public virtual void PreDraw()
    {
    }

    public virtual ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        PreDraw();
        lod = GetLod(camera, lod);
        if (lod.Visibility < global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.Level >= LodLevel.BeyondLodRange)
        {
            return lod;
        }

        if (lod.Level < LodLevel.BeyondRenderDistance)
        {
            Effects.Purge();
        }
        SetLights(camera);

        global::Liberty.Rendering.Meshes.LodMode lodMode;
        if (this != Space.GetPlayer())
        {
            lodMode = global::Liberty.Rendering.Meshes.LodMode.Relative;
        }
        else
        {
            if (LodRanges.GetScale() <= 0.75f)
            {
                InstanceLods.Force(GetIndex(), 1, null);
                lodMode = global::Liberty.Rendering.Meshes.LodMode.Current;
            }
            else
            {
                lodMode = global::Liberty.Rendering.Meshes.LodMode.MostDetailed;
            }
        }
        global::Liberty.Rendering.Meshes.RenderOptions options = new()
        {
            Lod = lodMode,
            SkipCulling = lod.Visibility == global::Liberty.Engine.Cameras.Visibility.FullyVisible && lod.Level <= LodLevel.Near,
        };

        int index = GetIndex();
        string environmentMap = RequiredClientArchetype.EnvmapMaterial.Value;
        if (PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseEnvironmentMaps) > 0.0f && lod.Level < LodLevel.BeyondRenderDistance && appearance == null &&
            environmentMap.Length != 0)
        {
            if (EngineAppearance.GetMaterial(global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.EnvironmentMap, ref appearance))
            {
                EngineAppearance.SetValue(index, new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(0, environmentMap));
            }
        }

        global::Liberty.Engine.Cameras.Visibility drawn = RenderHost.Renderer.RenderInstance(camera, index, 1.0f, options, null, appearance);
        if (drawn >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
        {
            RenderHost.Batcher.Flush(true);
        }

        return new ObjectLod(drawn, LodLevel.NotDrawn);
    }

    public virtual void SetLights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Vector center = default;
        float radius = GetRadius(ref center);
        ObjectType type = ObjectType.None;
        QueryObjectType(ref type);
        bool allLightKinds = type is not (ObjectType.Moon or ObjectType.Planet or ObjectType.Sun or ObjectType.JumpHole);
        if (EffectSystem.GetGenericEffectPerformance() < 0.999f)
        {
            allLightKinds = false;
        }
        CurrentSystem.LightObject(GetPosition(), radius, camera, Zone, ZoneImmersion, allLightKinds);
    }

    public virtual void SetVanished(bool vanish)
    {
        Vanished = vanish;
        if (((ICommonObjectLink)this).GetCommonObject() != null)
        {
            RequiredCommonObject.EnableCollisions(false);
        }
    }

    public virtual void Update(float delta)
    {
        Actions.Update(delta);
        UpdateZone(delta);
    }

    public virtual void Collide(CollisionContact contact, ClientGameObject other, ushort otherSubObject)
    {
        other.HitByObject(contact, otherSubObject, this);
        HitObject(other, otherSubObject);
    }

    public virtual void HitByObject(CollisionContact contact, ushort subObject, ClientGameObject other)
    {
        float damage = Collision.ComputeDamage(contact.Impulse.Magnitude(), GetMass(), other.GetMass());
        EffectArchetype? effect = RequiredClientArchetype.GetHitEffect(damage);
        AddHitEffect(other.GetId(), effect, contact.Position, contact.Normal);
    }

    public virtual void HitByMunition(CollisionContact contact, ushort subObject, ClientGameObject munition)
    {
        Archetype.Munition archetype = (Archetype.Munition)((Projectile)munition.RequiredCommonObject).ProjectileArchetype();
        EffectArchetype? effect = RequiredClientArchetype.GetHitEffect(archetype.HullDamage);
        AddHitEffect(((Munition)munition.RequiredCommonObject).GetOwner(), effect, contact.Position, contact.Normal);

        ArchetypeClient.Munition clientArchetype = (ArchetypeClient.Munition)archetype.RequiredClientObject;
        AddImpactEffect(clientArchetype.GetHitEffect(), contact.Position, contact.Normal, munition.RequiredCommonObject.GetVelocity(), null);
    }

    public virtual void SetRemoteGunTarget(ushort gun, ObjectId target, ushort targetSubObject)
    {
    }

    public virtual void HitObject(ClientGameObject other, ushort otherSubObject)
    {
        if (other.GetId() == ObjectId.None || (!GameMode.IsSinglePlayer() && other.OwnerPlayer() != Player.ClientId))
        {
            return;
        }

        Vector velocity = GetVelocity() - other.GetVelocity();
        float damage = Collision.ComputeDamage(velocity.Magnitude(), other.GetMass(), GetMass());

        ObjectCollisionInfo hit = default;
        hit.Attacker = GetId();
        hit.Target = other.GetId();
        hit.TargetSubObject = otherSubObject;
        hit.Damage = damage;
        ClientMain.Server.ObjectCollision(hit);
    }

    public void AddHitEffect(ObjectId attacker, EffectArchetype? archetype, in Vector position, in Vector normal)
    {
        if (this == Space.GetPlayer() && !ClientConfig.IsOptionOn(ConfigOption.SurfaceHitEffects))
        {
            return;
        }
        if (archetype == null)
        {
            return;
        }

        if (archetype.VisualEffect != null)
        {
            ParticleEffect effect = new ParticleEffect(EffectType.None);
            if (!effect.StartEffect(archetype))
            {
                effect.Release();
            }
            else
            {
                int slot = 0;
                float leastRunTime = 100.0f;
                for (int candidate = 0; candidate < HitEffectSlots; candidate++)
                {
                    ParticleEffect? hit = (ParticleEffect?)HitEffects[candidate];
                    if (hit == null || hit.Stopped)
                    {
                        slot = candidate;
                        break;
                    }
                    if (hit.RunTimeLeft < leastRunTime)
                    {
                        leastRunTime = hit.RunTimeLeft;
                        slot = candidate;
                    }
                }
                if (HitEffects[slot] is { } replaced)
                {
                    ((ParticleEffect)replaced).ReleaseAlchemy();
                    replaced.Stop();
                    replaced.Release();
                }
                HitEffects[slot] = effect;

                ref readonly Transform world = ref RequiredCommonObject.GetTransform();
                Vector localPosition = world.InverseRotateTranslate(position);
                Vector localNormal = Matrix3.TransposeMultiply(world.Orientation, normal);
                effect.Attach(this, GetIndex(), DirectionTransform(RequiredCommonObject.GetTransform(), localNormal, localPosition));
            }
        }
        if (archetype.SoundEffect != null)
        {
            PlayHitSound(attacker, archetype.SoundEffect, position);
        }
    }

    public void AddImpactEffect(EffectArchetype? archetype, in Vector position, in Vector normal, in Vector velocity, EffectInstance? instance)
    {
        if (this == Space.GetPlayer() && !ClientConfig.IsOptionOn(ConfigOption.SplashHitEffects))
        {
            return;
        }
        if (archetype == null || !EffectTypes.IsEnabled(archetype.EffectType))
        {
            return;
        }

        ref readonly Transform world = ref RequiredCommonObject.GetTransform();
        Vector localPosition = world.InverseRotateTranslate(position);
        Vector localNormal = Matrix3.TransposeMultiply(world.Orientation, normal);
        Vector localVelocity = Matrix3.TransposeMultiply(world.Orientation, velocity);
        Vector direction = Vector.Reflection(localNormal, -localVelocity);
        Transform transform = DirectionTransform(RequiredCommonObject.GetTransform(), direction, localPosition);
        CreateEffectFactory.Basic.Create(archetype, this, GetIndex(), transform, instance);
    }

    public virtual void PlayHitSound(ObjectId attacker, ArchetypeClient.SoundArchetype sound, in Vector position)
    {
        ArchetypeClient.SoundArchetype? lodSound = sound.GetLodSound();
        if (lodSound == null)
        {
            return;
        }

        Sound.Source? source = null;
        foreach (ObjectSound entry in HitSounds)
        {
            if (entry.Attacker == attacker && entry.Source.RequiredSoundArchetype.Nickname.Id == lodSound.Nickname.Id)
            {
                source = entry.Source;
                break;
            }
        }
        if (source == null)
        {
            foreach (ObjectSound entry in HitSounds)
            {
                if (!entry.Source.IsOn())
                {
                    source = entry.Source;
                    entry.Attacker = attacker;
                    break;
                }
            }
        }
        if (source == null)
        {
            source = new Sound.Source3D();
            source.Attach(GetIndex(), Transform.Identity);
            HitSounds.Add(new ObjectSound { Attacker = attacker, Source = source });
        }

        source.SetPosition(position);
        source.SetPitch(sound.GetPitch());
        if (source.IsOn())
        {
            source.SetOffset(0);
        }
        else
        {
            source.PlayFrom(sound, 0);
        }
    }

    public virtual void ApplyDamage(DamageList damage)
    {
    }

    public virtual void Destroy(DestroyType type)
    {
        switch (type)
        {
            case DestroyType.Fuse:
                Fused = true;
                Explode(null);
                break;

            case DestroyType.Vanish:
                SetVanished(true);
                break;

            default:
                GameLog.Error("Invalid DestroyType!");
                break;
        }
    }

    public virtual void Explode(Vector? position)
    {
        if (Explosion == null)
        {
            SetVanished(true);
            return;
        }

        Effects.Clear(EffectType.None);
        Actions.Add(ExplosionAction.Create(Explosion, this, position ?? GetPosition()));
    }

    public virtual void UpdateZone(float delta)
    {
    }

    public override void SetThrottle(float throttle)
    {
    }

    public override void SetAxisThrottle(in Vector throttle)
    {
    }

    public override void SetNudgeVector(in Vector nudge)
    {
    }

    public override void SetStrafeDirection(StrafeDirection direction)
    {
    }

    public override void SetFormationLeader(SpaceObject? leader)
    {
    }

    public override void SetFormationOffset(in Vector offset)
    {
    }

    public override void AddFormationFollower(SpaceObject? follower)
    {
    }

    public override void RemoveFormationFollower(SpaceObject? follower)
    {
    }

    public override int GetFormationFollowerCount()
    {
        return 0;
    }

    public override void SetFollowLeader(SpaceObject? leader)
    {
    }

    public override void SetFollowOffset(in Vector offset)
    {
    }

    public override void AddFollowFollower(SpaceObject? follower)
    {
    }

    public override void RemoveFollowFollower(SpaceObject? follower)
    {
    }

    public override void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, ClientId client)
    {
    }

    public override void JettisonCargo(ushort id, uint count, ClientId client)
    {
    }

    public override void TractorObjects(ushort tractor, List<SpaceObject> objects, ClientId client)
    {
    }

    public override ObjectResult TractorSingle(ushort tractor, SpaceObject? @object, ClientId client)
    {
        return ObjectResult.NotSupported;
    }

    public override void SetGunTarget(ushort gun, SpaceObject? target, ushort subObject, ClientId client)
    {
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, ClientId client)
    {
    }

    public override void ToggleItem(ushort id, bool activate, ClientId client)
    {
    }

    public override void ToggleCruise(bool engage, bool disrupted, ClientId client)
    {
    }

    public override void ToggleThrusters(bool activate, ClientId client)
    {
    }

    public override ObjectResult UseItem(ushort id, uint count, ClientId client)
    {
        return ObjectResult.NotSupported;
    }

    public override void RequestEvent(ShipRequest type, ObjectId target, ObjectId nextRing, bool noTimeout, IRequestCallback? callback)
    {
    }

    public override void RequestCancel(ShipRequest type, ObjectId target)
    {
    }

    public override ObjectResult GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        return ObjectResult.NotSupported;
    }

    public override void StopTradelane()
    {
    }

    public override void RequestDockCancel(DockCancelReason reason)
    {
    }

    public override void ReportLaunchComplete(ObjectId from)
    {
    }

    public override void ReportJumpInComplete(SystemId system)
    {
    }

    public Standing GetStanding()
    {
        if (CallsUntilAttitudeLookup <= 0)
        {
            CallsUntilAttitudeLookup = CallsUntilAttitudeLookup < 0 ? 1 : AttitudeLookupInterval;
            ClientGameObject? player = Space.GetPlayer();
            Standing = player != null ? NeuroNet.GetStanding(player, this) : Standing.Neutral;
        }
        else
        {
            CallsUntilAttitudeLookup--;
        }
        return Standing;
    }

    public bool GetScanned()
    {
        return Scanned;
    }

    public void SetScanned(bool value)
    {
        Scanned = value;
    }

    public TextBlock GetText()
    {
        return Text;
    }

    public bool TextValid()
    {
        return TextScreenWidth == DisplayManager.ScreenWidth && TextLaidOut;
    }

    public void SetTextValid(bool valid)
    {
        TextLaidOut = valid;
        if (TextLaidOut)
        {
            TextScreenWidth = DisplayManager.ScreenWidth;
        }
    }

    internal const int AttitudeLookupInterval = 8;
    internal const int HitEffectSlots = 3;
    internal static Transform DirectionTransform(in Transform objectFrame, in Vector direction, in Vector position)
    {
        Transform transform = new Transform(objectFrame.Orientation, default);
        Matrix3 orientation = OrientationMatrices.LookAt(transform, direction);
        Vector zAxis = orientation.GetK();
        orientation.SetK(orientation.GetJ());
        orientation.SetJ(-zAxis);
        transform.Orientation = orientation;
        transform.Translation = position;
        return transform;
    }
}
