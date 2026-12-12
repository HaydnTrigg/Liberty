using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Screens;

namespace Liberty.Client.Flight;

public abstract class ClientGameObject : LinkedSpaceObject
{
    public ArchetypeClient.Root? ClientArchetype()
    {
        if (Link.CommonObject == null || Link.CommonObject.GetArchetype() == null)
        {
            return null;
        }
        return (ArchetypeClient.Root?)Link.CommonObject.GetArchetype()!.ClientObject;
    }

    public uint OwnerPlayer()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.GetOwnerPlayer() : Space.GetClientId();
    }

    public override uint GetId()
    {
        SimpleObject? simple = SimpleObject.Cast(Link.CommonObject);
        return simple != null ? simple.GetId() : 0;
    }

    public virtual bool IsFused()
    {
        return Fused;
    }

    public virtual bool IsVanished()
    {
        return Vanished;
    }

    public abstract bool FindCommonObject(uint id);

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
    public int Kind;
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
    public Effect?[] HitEffects = new Effect?[3];
    public uint Attitude;
    public int CallsUntilAttitudeLookup;
    public bool Scanned;

    public ClientGameObject(uint kind)
    {
        Next = null;
        Previous = null;
        this.Kind = (int)kind;
        ZoneTimer = 0.0f;
        Zone = null;
        ZoneImmersion = 0.0f;
        Explosion = null;
        Vanished = false;
        Fused = false;
        TextLaidOut = false;
        TextScreenWidth = 0;
        Attitude = 0;
        CallsUntilAttitudeLookup = -1;
        Scanned = false;
    }

    protected override void Destruct()
    {
        Text.Clear();

        foreach (ObjectSound sound in HitSounds)
        {
            if (sound.Source != null)
            {
                sound.Source.Stop();
                sound.Source.Release();
            }
        }

        for (int slot = 0; slot < HitEffects.Length; slot++)
        {
            if (HitEffects[slot] != null)
            {
                HitEffects[slot]!.Stop();
                HitEffects[slot]!.Release();
                HitEffects[slot] = null;
            }
        }

        Effects.Clear(0);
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

    public virtual void MakeCommonObject(Archetype.Root? archetype)
    {
        CreateCommonObject(GameObject.Class.ObjectMask, archetype);
    }

    public void CreateCommonObject(GameObject.Class objectClass, Archetype.Root? archetype)
    {
        ((ICommonObjectLink)this).SetCommonObject(GameObject.Alloc(objectClass));
        archetype!.CreateInstance(((ICommonObjectLink)this).GetCommonObject());
        EngineHost.Engine.UpdateInstance(((ICommonObjectLink)this).GetCommonObject()!.Index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
    }

    public virtual void OnCreated()
    {
        IdString explosionArchetype = ((ICommonObjectLink)this).GetCommonObject()!.GetArchetype()!.ExplosionArchetype;
        if (!explosionArchetype.IsEmpty())
        {
            Explosion = Archetype.GetExplosion(explosionArchetype);
            if (Explosion != null)
            {
                ExplosionResources.AddReference(Explosion);
            }
            else
            {
                GameLog.Warning($"Archtype({Link.CommonObject!.GetArchetype()!.Nickname.GetString()}) explosion_arch({explosionArchetype.GetString()}) not found.");
            }
        }

        ObjectType type = ObjectType.None;
        QueryObjectType(ref type);
        if ((type & ListedTypes) != 0 && ((ClientSimple)this).Listed)
        {
            NeuroNet.Watch((ClientSimple)this);
        }
    }

    public void SetOwnerPlayer(uint client)
    {
        SimpleObject.Cast(Link.CommonObject)!.SetOwnerPlayer(client);
    }

    public virtual float GetRadius(ref Vector center)
    {
        return Link.CommonObject!.HierarchyRadius(ref center);
    }

    public virtual ObjectLod GetLod(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod? forced)
    {
        if (forced != null && forced.Visibility != 0)
        {
            return forced.Clone();
        }

        Vector center = default;
        float radius = GetRadius(ref center);
        Vector view = camera!.InverseTransform.RotateTranslate(center);

        ObjectLod lod = new ObjectLod((ushort)camera.ObjectVisibility(view, radius), -1);
        if (lod.Visibility < (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
        {
            return lod;
        }

        float distanceSquared = view.MagnitudeSquared();
        lod.Level = 0;
        ArchetypeClient.Root? clientArchetype = ClientArchetype();
        if (clientArchetype!.DistanceRender > 0.0f)
        {
            if (distanceSquared < clientArchetype.DistanceRender * clientArchetype.DistanceRender)
            {
                return lod;
            }
            lod.Level = 1;
        }
        if (clientArchetype.LodRange > 0.0f && distanceSquared > clientArchetype.LodRange * clientArchetype.LodRange)
        {
            lod.Level = 2;
        }
        return lod;
    }

    public virtual void PreDraw()
    {
    }

    public virtual ObjectLod Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        PreDraw();
        lod = GetLod(camera, lod);
        if (lod.Visibility < (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.Level >= 2)
        {
            return lod;
        }

        if (lod.Level < 1)
        {
            Effects.Purge();
        }
        SetLights(camera);

        global::Liberty.Rendering.Meshes.RenderFlags flags;
        if (this != Space.GetPlayer())
        {
            flags = global::Liberty.Rendering.Meshes.RenderFlags.RelativeLod;
        }
        else
        {
            if (LodRanges.GetScale() <= 0.75f)
            {
                InstanceLods.Force(GetIndex(), 1, null);
                flags = global::Liberty.Rendering.Meshes.RenderFlags.SameLod;
            }
            else
            {
                flags = global::Liberty.Rendering.Meshes.RenderFlags.None;
            }
        }
        if (lod.Visibility == (int)global::Liberty.Engine.Cameras.Visibility.FullyVisible && lod.Level <= 0)
        {
            flags |= global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum;
        }

        int index = GetIndex();
        string environmentMap = ClientArchetype()!.EnvmapMaterial.Value;
        if (PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.UseEnvironmentMaps) > 0.0f && lod.Level < 1 && appearance == null &&
            environmentMap.Length != 0)
        {
            if (EngineAppearance.GetMaterial((int)global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.EnvironmentMap, ref appearance))
            {
                EngineAppearance.SetValue(index, new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(0, environmentMap));
            }
        }

        int drawn = (int)RenderHost.Renderer.RenderInstance(camera!, index, 1.0f, flags, null, appearance);
        if (drawn >= FlushVisibility)
        {
            RenderHost.Batcher.Flush(true);
        }

        return new ObjectLod((ushort)drawn, -1);
    }

    public virtual void SetLights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Vector center = default;
        float radius = GetRadius(ref center);
        ObjectType type = ObjectType.None;
        QueryObjectType(ref type);
        bool allLightKinds = (type & SelfLitTypes) == 0;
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
            ((ICommonObjectLink)this).GetCommonObject()!.EnableCollisions(false);
        }
    }

    public virtual void Update(float delta)
    {
        Actions.Update(delta);
        UpdateZone(delta);
    }

    public virtual void Collide(CollisionContact contact, ClientGameObject? other, ushort otherSubObject)
    {
        other!.HitByObject(contact, otherSubObject, this);
        HitObject(other, otherSubObject);
    }

    public virtual void HitByObject(CollisionContact contact, ushort subObject, ClientGameObject? other)
    {
        float damage = Collision.ComputeDamage(contact.Impulse.Magnitude(), GetMass(), other!.GetMass());
        EffectArchetype? effect = ClientArchetype()!.GetHitEffect(damage);
        AddHitEffect(other.GetId(), effect, contact.Position, contact.Normal);
    }

    public virtual void HitByMunition(CollisionContact contact, ushort subObject, ClientGameObject? munition)
    {
        Archetype.Munition? archetype = (Archetype.Munition?)Projectile.Cast(munition!.Link.CommonObject)!.ProjectileArchetype();
        EffectArchetype? effect = ClientArchetype()!.GetHitEffect(archetype!.HullDamage);
        AddHitEffect(Munition.Cast(munition.Link.CommonObject)!.GetOwner(), effect, contact.Position, contact.Normal);

        ArchetypeClient.Munition? clientArchetype = (ArchetypeClient.Munition?)archetype.ClientObject;
        AddImpactEffect(clientArchetype!.GetHitEffect(), contact.Position, contact.Normal, munition.Link.CommonObject!.GetVelocity(), null);
    }

    public virtual void SetRemoteGunTarget(ushort gun, uint target, ushort targetSubObject)
    {
    }

    public virtual void HitObject(ClientGameObject? other, ushort otherSubObject)
    {
        if (other!.GetId() == 0 || (!GameMode.IsSinglePlayer() && other.OwnerPlayer() != Player.ClientId))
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
        ClientMain.Server!.ObjectCollision(hit);
    }

    public void AddHitEffect(uint attacker, EffectArchetype? archetype, in Vector position, in Vector normal)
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
            ParticleEffect effect = new ParticleEffect(0);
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
                if (HitEffects[slot] != null)
                {
                    ((ParticleEffect)HitEffects[slot]!).ReleaseAlchemy();
                    HitEffects[slot]!.Stop();
                    HitEffects[slot]!.Release();
                }
                HitEffects[slot] = effect;

                ref readonly Transform world = ref Link.CommonObject!.GetTransform();
                Vector localPosition = world.InverseRotateTranslate(position);
                Vector localNormal = Matrix3.TransposeMultiply(world.Orientation, normal);
                effect.Attach(this, GetIndex(), DirectionTransform(Link.CommonObject.GetTransform(), localNormal, localPosition));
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

        ref readonly Transform world = ref Link.CommonObject!.GetTransform();
        Vector localPosition = world.InverseRotateTranslate(position);
        Vector localNormal = Matrix3.TransposeMultiply(world.Orientation, normal);
        Vector localVelocity = Matrix3.TransposeMultiply(world.Orientation, velocity);
        Vector direction = Vector.Reflection(localNormal, -localVelocity);
        Transform transform = DirectionTransform(Link.CommonObject.GetTransform(), direction, localPosition);
        CreateEffectFactory.Basic.Create(archetype, this, GetIndex(), transform, instance);
    }

    public virtual void PlayHitSound(uint attacker, ArchetypeClient.SoundArchetype? sound, in Vector position)
    {
        if (sound == null || sound.GetLodSound() == null)
        {
            return;
        }

        Sound.Source? source = null;
        foreach (ObjectSound entry in HitSounds)
        {
            if (entry.Attacker == attacker && entry.Source!.SoundArchetype!.Nickname.Id == sound.GetLodSound()!.Nickname.Id)
            {
                source = entry.Source;
                break;
            }
        }
        if (source == null)
        {
            foreach (ObjectSound entry in HitSounds)
            {
                if (!entry.Source!.IsOn())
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

    public virtual void ApplyDamage(DamageList? damage)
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

        Effects.Clear(0);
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

    public override void FireWeapons(global::System.ReadOnlySpan<ushort> guns, uint count, Vector? target, int client)
    {
    }

    public override void JettisonCargo(ushort id, uint count, uint client)
    {
    }

    public override void TractorObjects(ushort tractor, List<SpaceObject> objects, int client)
    {
    }

    public override int TractorSingle(ushort tractor, SpaceObject? @object, int client)
    {
        return NotSupported;
    }

    public override void SetGunTarget(ushort gun, SpaceObject? target, ushort subObject, int client)
    {
    }

    public override void SetTarget(SpaceObject? target, ushort subObject, int client)
    {
    }

    public override void ToggleItem(ushort id, bool activate, int client)
    {
    }

    public override void ToggleCruise(bool engage, bool disrupted, int client)
    {
    }

    public override void ToggleThrusters(bool activate, int client)
    {
    }

    public override int UseItem(ushort id, uint count, int client)
    {
        return NotSupported;
    }

    public override void RequestEvent(uint type, uint target, uint parameter, bool noTimeout, IRequestCallback? callback)
    {
    }

    public override void RequestCancel(uint type, uint target, uint parameter)
    {
    }

    public override int GoTradelane(ReadOnlySpaceObject? entrance, ReadOnlySpaceObject? exit, bool instant)
    {
        return NotSupported;
    }

    public override void StopTradelane()
    {
    }

    public override void RequestDockCancel(uint target)
    {
    }

    public override void ReportLaunchComplete(uint target)
    {
    }

    public override void ReportJumpInComplete(uint message)
    {
    }

    public uint GetAttitude()
    {
        if (CallsUntilAttitudeLookup <= 0)
        {
            CallsUntilAttitudeLookup = CallsUntilAttitudeLookup < 0 ? 1 : 8;
            ClientGameObject? player = Space.GetPlayer();
            Attitude = (uint)(player != null ? NeuroNet.GetAttitude(player, this) : 0);
        }
        else
        {
            CallsUntilAttitudeLookup--;
        }
        return Attitude;
    }

    public bool GetScanned()
    {
        return Scanned;
    }

    public void SetScanned(bool value)
    {
        Scanned = value;
    }

    public TextBlock? GetText()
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

    internal const int HitEffectSlots = 3;
    internal const ObjectType ListedTypes = ObjectType.Ships | ObjectType.Solars | ObjectType.Loot;
    internal const ObjectType SelfLitTypes = ObjectType.Moon | ObjectType.Planet | ObjectType.Sun | ObjectType.JumpHole;
    internal const int FlushVisibility = 3;
    internal const int NotSupported = -3;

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
