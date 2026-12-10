
namespace Liberty.Client;
using static Liberty.Client.Gameobj_cpp;

public partial class GameObject
{
    public GameObject(uint kind)
    {
        next = null;
        prev = null;
        this.kind = (int)kind;
        zoneTimer = 0.0f;
        zone = null;
        zoneImmersion = 0.0f;
        explosion = null;
        vanished_ = false;
        unknown44_1 = false;
        fused = false;
        textLaidOut = false;
        textScreenWidth = 0;
        attitude = 0;
        attitudeCalls = -1;
        scanned = false;
    }

    protected override void Destruct()
    {
        text.clear();

        foreach (ObjectSound sound in sounds)
        {
            if (sound.source != null)
            {
                sound.source.stop();
                sound.source.Release();
            }
        }

        for (int i = 0; i < hitEffects.Length; i++)
        {
            if (hitEffects[i] != null)
            {
                hitEffects[i]!.stop();
                hitEffects[i]!.release();
                hitEffects[i] = null;
            }
        }

        effects.clear(0);
        actions.free();
        if (explosion != null)
        {
            Explosion_Release(explosion);
        }
        ((CBase)this).advise(false);
        if (CBase_state.cobj != null)
        {
            CBase_state.cobj.Release();
        }

        text.Delete();
        effects.Delete();
        actions.Delete();
        base.Destruct();
    }

    public virtual void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.COBJECT_MASK, arch);
    }

    public void create_cobject(CObject.Class cls, Archetype.Root? arch)
    {
        ((CBase)this).cobject(CObject.Alloc(cls));
        arch!.create_instance(((CBase)this).cobject());
        DALib.Engine.UpdateInstance(((CBase)this).cobject()!.index, global::Liberty.Engine.Scene.EngineFlags.None, 0.0f);
        ((CBase)this).advise(true);
    }

    public virtual void on_created()
    {
        ID_String explosionArch = ((CBase)this).cobject()!.get_archetype()!.explosionArch;
        if (!explosionArch.IsEmpty())
        {
            explosion = Archetype.GetExplosion(explosionArch);
            if (explosion != null)
            {
                Explosion_AddRef(explosion);
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Archtype(%s) explosion_arch(%s) not found.",
                    "Lancer/space/Gameobj.cpp", 153, CBase_state.cobj!.get_archetype()!.archID.get_string(), explosionArch.get_string());
            }
        }

        uint type = 0;
        get_type(ref type);
        if ((type & LISTED_TYPES) != 0 && ((Simple)this).listed)
        {
            NeuroNet_Watch((Simple)this);
        }
    }

    public void set_owner_player(uint client)
    {
        CSimple.cast(CBase_state.cobj)!.SetOwnerPlayer(client);
    }

    public virtual float get_radius(ref Vector center)
    {
        return CBase_state.cobj!.hierarchy_radius(ref center);
    }

    public virtual ObjectLod get_lod(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod? forced)
    {
        if (forced != null && forced.visibility != 0)
        {
            return forced.Clone();
        }

        Vector center = default;
        float radius = get_radius(ref center);
        Vector view = camera!.InverseTransform.RotateTranslate(center);

        ObjectLod lod = new ObjectLod((ushort)camera.ObjectVisibility(view, radius), -1);
        if (lod.visibility < (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible)
        {
            return lod;
        }

        float distance = view.MagnitudeSquared();
        lod.level = 0;
        Archetype_Client.CliRoot? cli = cliarch();
        if (cli!.distanceRender > 0.0f)
        {
            if (distance < cli.distanceRender * cli.distanceRender)
            {
                return lod;
            }
            lod.level = 1;
        }
        if (cli.lodRange > 0.0f && distance > cli.lodRange * cli.lodRange)
        {
            lod.level = 2;
        }
        return lod;
    }

    public virtual void pre_draw()
    {
    }

    public virtual ObjectLod draw(global::Liberty.Engine.Cameras.IRenderCamera? camera, ObjectLod lod, in Transform modifier, global::Liberty.Rendering.Materials.IMaterial? appearance)
    {
        pre_draw();
        lod = get_lod(camera, lod);
        if (lod.visibility < (int)global::Liberty.Engine.Cameras.Visibility.PartiallyVisible || lod.level >= 2)
        {
            return lod;
        }

        if (lod.level < 1)
        {
            effects.purge();
        }
        set_lights(camera);

        uint flags;
        if (this != Space_GetPlayer())
        {
            flags = global::Liberty.Rendering.Meshes.RenderFlags.RelativeLod;
        }
        else
        {
            float scale = 0;
            ArchLod_GetOptions(ref scale);
            if (scale <= 0.75f)
            {
                ArchLod_SetInstanceLod(get_index(), 1, null);
                flags = global::Liberty.Rendering.Meshes.RenderFlags.SameLod;
            }
            else
            {
                flags = 0;
            }
        }
        if (lod.visibility == (int)global::Liberty.Engine.Cameras.Visibility.FullyVisible && lod.level <= 0)
        {
            flags |= global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum;
        }

        Transform? transform = null;
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in modifier))
        {
            transform = modifier;
            flags |= global::Liberty.Rendering.Meshes.RenderFlags.DontCullFrustum | global::Liberty.Rendering.Meshes.RenderFlags.TransformLocal;
        }

        int index = get_index();
        string envmap = cliarch()!.envmapMaterial.value;
        if (PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.USE_ENVIRONMENT_MAPS) > 0.0f && lod.level < 1 && appearance == null &&
            envmap.Length != 0)
        {
            if (Appearance_GetMaterial((int)global::Liberty.Rendering.Materials.Appearance.AppearanceMaterial.EnvironmentMap, ref appearance))
            {
                Appearance_SetValue(index, new global::Liberty.Rendering.Materials.Appearance.AppearanceValue(0, envmap));
            }
        }

        int drawn = (int)ClientDALib.Renderer!.RenderInstance(camera!, index, 1.0f, flags, transform, appearance);
        if (drawn >= FLUSH_VISIBILITY)
        {
            ClientDALib.MaterialBatcher!.Flush(true);
        }

        return new ObjectLod((ushort)drawn, -1);
    }

    public virtual void set_lights(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Vector center = default;
        float radius = get_radius(ref center);
        uint type = 0;
        get_type(ref type);
        bool all = (type & SELF_LIT_TYPES) == 0;
        if (Effect_GetPerfOption() < 0.999f)
        {
            all = false;
        }
        StarSys_LightObject(get_position(), radius, camera, zone, zoneImmersion, all);
    }

    public virtual void set_vanished(bool vanish)
    {
        vanished_ = vanish;
        if (((CBase)this).cobject() != null)
        {
            ((CBase)this).cobject()!.enable_collisions_r(false);
        }
    }

    public virtual void unknown164(bool value)
    {
        unknown44_1 = value;
    }

    public virtual void update(float dt)
    {
        actions.update(dt);
        update_zone(dt);
    }

    public virtual void collide(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
    {
        other!.hit_by_object(info, other_sub_obj, this, sub_obj);
        hit_object(info, sub_obj, other, other_sub_obj);
    }

    public virtual void hit_by_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
    {
        float damage = Collision.CalcCollisionDamage(info.impulse.Magnitude(), get_mass(), other!.get_mass());
        EffectArch? effect = cliarch()!.GetHitEffect(damage);
        add_hit_effect(other.get_id(), effect, info.position, info.normal, null);
    }

    public virtual void hit_by_munition(CollisionInfo info, ushort sub_obj, GameObject? munition)
    {
        Archetype.Munition? arch = (Archetype.Munition?)CProjectile.cast(munition!.CBase_state.cobj)!.projarch();
        EffectArch? effect = cliarch()!.GetHitEffect(arch!.hullDamage);
        add_hit_effect(CMunition.cast(munition.CBase_state.cobj)!.get_owner(), effect, info.position, info.normal, null);

        Archetype_Client.CliMunition? cli = (Archetype_Client.CliMunition?)arch.cliObj;
        add_impact_effect(cli!.GetHitEffect(), info.position, info.normal, munition.CBase_state.cobj!.get_velocity(), null);
    }

    public virtual void set_remote_gun_target(ushort gun, uint target, ushort sub_target)
    {
    }

    public virtual void hit_object(CollisionInfo info, ushort sub_obj, GameObject? other, ushort other_sub_obj)
    {
        if (other!.get_id() == 0 || (!global::Liberty.Game.Common.Globals.SinglePlayer() && other.owner_player() != clientID))
        {
            return;
        }

        Vector velocity = get_velocity() - other.get_velocity();
        float damage = Collision.CalcCollisionDamage(velocity.Magnitude(), other.get_mass(), get_mass());

        SSPObjCollisionInfo hit = default;
        hit.unknown00 = get_id();
        hit.unknown04 = sub_obj;
        hit.unknown08 = other.get_id();
        hit.unknown0C = other_sub_obj;
        hit.unknown10 = damage;
        Globals.g_pServer!.SPObjCollision(hit, clientID);
    }

    public void add_hit_effect(uint attacker, EffectArch? arch, in Vector position, in Vector normal, EffectInstance? unused)
    {
        if (this == Space_GetPlayer() && GetConfigOption((int)CONFIG_SURFACE_HIT_EFFECTS) == 0)
        {
            return;
        }
        if (arch == null)
        {
            return;
        }

        if (arch.vis_effect != null)
        {
            ParticleEffect effect = new ParticleEffect(0);
            if (!effect.start_effect(arch))
            {
                effect.release();
            }
            else
            {
                int slot = 0;
                float least = 100.0f;
                for (int i = 0; i < HIT_EFFECT_SLOTS; i++)
                {
                    ParticleEffect? hit = (ParticleEffect?)hitEffects[i];
                    if (hit == null || hit.stopped)
                    {
                        slot = i;
                        break;
                    }
                    if (hit.runTime < least)
                    {
                        least = hit.runTime;
                        slot = i;
                    }
                }
                if (hitEffects[slot] != null)
                {
                    ((ParticleEffect)hitEffects[slot]!).release_alchemy();
                    hitEffects[slot]!.stop();
                    hitEffects[slot]!.release();
                }
                hitEffects[slot] = effect;

                ref readonly Transform world = ref CBase_state.cobj!.get_transform();
                Vector localPosition = world.InverseRotateTranslate(position);
                Vector localNormal = Matrix3.TransposeMultiply(world.Orientation, normal);
                effect.attach(this, get_index(), DirectionTransform(CBase_state.cobj.get_transform(), localNormal, localPosition));
            }
        }
        if (arch.snd_effect != null)
        {
            play_hit_sound(attacker, arch.snd_effect, position);
        }
    }

    public void add_impact_effect(EffectArch? arch, in Vector position, in Vector normal, in Vector velocity, EffectInstance? instance)
    {
        if (this == Space_GetPlayer() && GetConfigOption((int)CONFIG_SPLASH_HIT_EFFECTS) == 0)
        {
            return;
        }
        if (arch == null || !EffectType_IsEnabled(arch.effect_type))
        {
            return;
        }

        ref readonly Transform world = ref CBase_state.cobj!.get_transform();
        Vector localPosition = world.InverseRotateTranslate(position);
        Vector localNormal = Matrix3.TransposeMultiply(world.Orientation, normal);
        Vector localVelocity = Matrix3.TransposeMultiply(world.Orientation, velocity);
        Vector direction = Vector.Reflection(localNormal, -localVelocity);
        Transform transform = DirectionTransform(CBase_state.cobj.get_transform(), direction, localPosition);
        basicEffectFactory.create(arch, this, get_index(), transform, instance);
    }

    public virtual void play_hit_sound(uint attacker, Archetype_Client.ISound? sound, in Vector position)
    {
        if (sound == null || sound.get_lod_sound() == null)
        {
            return;
        }

        Sound.Source? source = null;
        foreach (ObjectSound entry in sounds)
        {
            if (entry.attacker == attacker && entry.source!.arch!.nickname.id == sound.get_lod_sound()!.nickname.id)
            {
                source = entry.source;
                break;
            }
        }
        if (source == null)
        {
            foreach (ObjectSound entry in sounds)
            {
                if (!entry.source!.IsOn())
                {
                    source = entry.source;
                    entry.attacker = attacker;
                    break;
                }
            }
        }
        if (source == null)
        {
            source = new Sound.Source3D();
            source.attach(get_index(), Transform.Identity);
            sounds.push_back(new ObjectSound { attacker = attacker, source = source });
        }

        source.set_position(position);
        source.set_pitch(sound.get_pitch());
        if (source.IsOn())
        {
            source.set_offset(0);
        }
        else
        {
            source.play(sound, 0);
        }
    }

    public virtual void apply_damage(DamageList? damage)
    {
    }

    public virtual void destroy(DestroyType type)
    {
        switch (type)
        {
            case DestroyType.FUSE:
                fused = true;
                explode(in global::System.Runtime.CompilerServices.Unsafe.NullRef<Vector>());
                break;

            case DestroyType.VANISH:
                set_vanished(true);
                break;

            default:
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/space/Gameobj.cpp", 518, "Invalid DestroyType!");
                break;
        }
    }

    public virtual void explode(in Vector position)
    {
        if (explosion == null)
        {
            set_vanished(true);
            return;
        }

        effects.clear(0);
        actions.add(Explosion_CreateAction(explosion, this, !global::System.Runtime.CompilerServices.Unsafe.IsNullRef(in position) ? position : get_position()));
    }

    public virtual void update_zone(float dt)
    {
    }

    public override int set_throttle(float throttle)
    {
        return NOT_SUPPORTED;
    }

    public override int set_axis_throttle(in Vector throttle)
    {
        return NOT_SUPPORTED;
    }

    public override int set_nudge_vec(in Vector nudge)
    {
        return NOT_SUPPORTED;
    }

    public override int set_strafe_dir(StrafeDir direction)
    {
        return NOT_SUPPORTED;
    }

    public override FORMATION_RTYPE set_formation_leader(IObjRW? leader)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE set_formation_offset(in Vector offset)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE add_formation_follower(IObjRW? follower)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE remove_formation_follower(IObjRW? follower)
    {
        return NO_FORMATION;
    }

    public override int get_formation_follower_count()
    {
        return 0;
    }

    public override FORMATION_RTYPE set_follow_leader(IObjRW? leader)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE set_follow_offset(in Vector offset)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE add_follow_follower(IObjRW? follower)
    {
        return NO_FORMATION;
    }

    public override FORMATION_RTYPE remove_follow_follower(IObjRW? follower)
    {
        return NO_FORMATION;
    }

    public override int fire_weapons(global::System.ReadOnlySpan<ushort> guns, uint count, in Vector target, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int jettison_cargo(ushort id, uint count, uint client)
    {
        return NOT_SUPPORTED;
    }

    public override int tractor_objects(ushort tractor, StdVector<IObjRW?> objects, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int tractor_single(ushort tractor, IObjRW? @object, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int set_gun_target(ushort gun, IObjRW? target, ushort sub_obj, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int set_target(IObjRW? target, ushort sub_obj, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int toggle_item(ushort id, bool on, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int toggle_cruise(bool on, bool disrupted, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int toggle_thrusters(bool on, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int use_item(ushort id, uint count, int client)
    {
        return NOT_SUPPORTED;
    }

    public override int request_event(uint type, uint target, uint param, uint unknown, IObjAffect.RequestCB? callback)
    {
        return NOT_SUPPORTED;
    }

    public override int request_cancel(uint type, uint target, uint unknown)
    {
        return NOT_SUPPORTED;
    }

    public override int go_tradelane(IObjInspect? entrance, IObjInspect? exit, bool instant, float position)
    {
        return NOT_SUPPORTED;
    }

    public override int stop_tradelane()
    {
        return NOT_SUPPORTED;
    }

    public override int request_dock_cancel(uint target, uint unknown)
    {
        return NOT_SUPPORTED;
    }

    public override int instant_dock(uint target)
    {
        return NOT_SUPPORTED;
    }

    public override int send_message(uint message)
    {
        return NOT_SUPPORTED;
    }

    public uint get_attitude()
    {
        if (attitudeCalls <= 0)
        {
            attitudeCalls = attitudeCalls < 0 ? 1 : 8;
            GameObject? player = Space_GetPlayer();
            attitude = (uint)(player != null ? NeuroNet_GetAttitude(player, this) : 0);
        }
        else
        {
            attitudeCalls--;
        }
        return attitude;
    }

    public bool get_scanned()
    {
        return scanned;
    }

    public void set_scanned(bool value)
    {
        scanned = value;
    }

    public TextBlock? get_text()
    {
        return text;
    }

    public bool text_valid()
    {
        return textScreenWidth == screenWidth && textLaidOut;
    }

    public void set_text_valid(bool valid)
    {
        textLaidOut = valid;
        if (textLaidOut)
        {
            textScreenWidth = screenWidth;
        }
    }
}

internal static partial class Gameobj_cpp
{
    internal const int HIT_EFFECT_SLOTS = 3;
    internal const uint LISTED_TYPES = 276823551;
    internal const uint SELF_LIT_TYPES = 2055;
    internal const int FLUSH_VISIBILITY = 3;
    internal const int NOT_SUPPORTED = -3;
    internal const FORMATION_RTYPE NO_FORMATION = (FORMATION_RTYPE)(-8);

    internal static Transform DirectionTransform(in Transform @object, in Vector direction, in Vector position)
    {
        Transform transform = new Transform(@object.Orientation, default);
        Matrix3 orientation = GetDirectionMatrix(transform, direction);
        Vector k = orientation.GetK();
        orientation.SetK(orientation.GetJ());
        orientation.SetJ(-k);
        transform.Orientation = orientation;
        transform.Translation = position;
        return transform;
    }
}
