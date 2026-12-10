
namespace Liberty.Client;
using static Liberty.Client.Munition_cpp;

public partial class Munition
{
    public override void collide(CollisionInfo info, ushort subObj, GameObject? other, ushort otherSubObj)
    {
        other!.hit_by_munition(info, otherSubObj, this);
        hit_object(info, subObj, other, otherSubObj);
    }
}

public partial class Beam
{
    protected override void Destruct()
    {
        trail.release();
        if (hitEffect != null)
        {
            hitEffect.release();
            hitEffect = null;
        }

        trail.Delete();
        base.Destruct();
    }

    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CBEAM_OBJECT, arch);
        CBeam.cast(((CBase)this).cobject())!.open(arch);
    }

    public override bool find_cobject(uint id)
    {
        return false;
    }

    public void start(in Vector velocity, bool player)
    {
        Archetype_Client.CliMunition? cli = (Archetype_Client.CliMunition?)CProjectile.cast(((CBase)this).cobject())!.archetype!.cliObj;
        if (cli != null)
        {
            Matrix3 orientation;
            if (player)
            {
                Matrix3 look = LookMatrix(velocity);
                orientation = CBeam.cast(((CBase)this).cobject())!.get_orientation().Transpose() * look;
            }
            else
            {
                orientation = Matrix3.Identity;
            }
            Transform transform = new Transform(orientation, new Vector(0.0f, 0.0f, 0.0f));

            EffectArch? arch = cli.constEffect.IsEmpty() ? null : EffectArch_Find(cli.constEffect.id);
            if (arch != null)
            {
                if (arch.vis_beam != null && arch.vis_beam.nickname.value.Length != 0)
                {
                    hitEffect = new BeamEffect(0);
                    hitEffect.playerShot = player;
                    trail.effect = hitEffect;
                    trail.effect.addref();
                }
                trail.attach(this, get_index(), transform);
                if (trail.effect != null)
                {
                    if (trail.effect.start_effect(arch))
                    {
                        hitEffect!.set_speed(CBeam.cast(((CBase)this).cobject())!.get_velocity().Magnitude());
                    }
                    else
                    {
                        trail.effect.release();
                        trail.effect = null;
                    }
                }
                effects.add(trail);
            }
        }
        base.on_created();
    }

    public override void update(float dt)
    {
        base.update(dt);
        CProjectile.cast(((CBase)this).cobject())!.update(dt, CObject.UPDATE_DEFAULT);
        if (!is_fused() && !CProjectile.cast(((CBase)this).cobject())!.is_alive())
        {
            set_vanished(true);
        }
    }

    public override void collide(CollisionInfo info, ushort subObj, GameObject? other, ushort otherSubObj)
    {
        if (is_fused())
        {
            return;
        }

        other!.hit_by_munition(info, otherSubObj, this);
        hit_object(info, subObj, other, otherSubObj);
        bool player = other == Space_GetPlayer();
        CBeam.cast(((CBase)this).cobject())!.set_velocity(new Vector(0.0f, 0.0f, 0.0f));
        if (hitEffect != null)
        {
            hitEffect.set_hit(true, player);
            hitEffect.release();
            hitEffect = null;
        }
        effects.remove(trail);
        base.explode(info.position);
    }

    public override void hit_by_munition(CollisionInfo info, ushort subObj, GameObject? munition)
    {
    }

    public override void hit_object(CollisionInfo info, ushort subObj, GameObject? other, ushort otherSubObj)
    {
        CProjectile? projectile = CProjectile.cast(((CBase)this).cobject());
        if (global::Liberty.Game.Common.Globals.SinglePlayer() || projectile!.owner == playerShip)
        {
            ReportHit(projectile, info, other, otherSubObj);
        }
    }
}

public partial class Guided
{
    public override void make_cobject(Archetype.Root? arch)
    {
        create_cobject(CObject.Class.CGUIDED_OBJECT, arch);
        CGuided.cast(((CBase)this).cobject())!.open(arch);
    }

    public override bool find_cobject(uint id)
    {
        ((CBase)this).cobject(CObject.Find(id, CObject.Class.CGUIDED_OBJECT));
        ((CBase)this).advise(true);
        return ((CBase)this).cobject() != null;
    }

    public override void update(float dt)
    {
        base.update(dt);
        update_cobject(dt);
    }

    public override void hit_by_munition(CollisionInfo info, ushort subObj, GameObject? munition)
    {
        if (munition != null && CBeam.cast(munition) != null)
        {
            base.hit_by_munition(info, subObj, munition);
        }
    }

    public override void hit_object(CollisionInfo info, ushort subObj, GameObject? other, ushort otherSubObj)
    {
        if (global::Liberty.Game.Common.Globals.SinglePlayer() || other!.owner_player() == clientID)
        {
            ReportHit(CProjectile.cast(((CBase)this).cobject()), info, other, otherSubObj);
        }
    }

    public override void explode(in Vector position)
    {
        if (constEffect.effect != null)
        {
            constEffect.effect.attach(null, -1, get_transform());
        }
        base.explode(in position);
    }

    public override void update_zone(float dt)
    {
        find_zone_once();
    }

    public override Transform get_const_effect_transform()
    {
        Transform t = Transform.Identity;
        bool found = false;
        if (cliarch()!.hpTrailParent.value.Length != 0)
        {
            int index = -1;
            global::Liberty.Engine.Scene.HardpointInfo info = default;
            if (FindHardpoint_PS(get_index(), cliarch()!.hpTrailParent, ref index, ref info))
            {
                t.Translation = info.Point;
                t.Orientation = info.Orientation;
                found = true;
            }
            else
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s: Missing HP_trail_parent(%s).", "Lancer/space/Munition.cpp",
                    255, ((CBase)this).cobject()!.get_archetype()!.archID.get_string(), (string)cliarch()!.hpTrailParent);
            }
        }
        if (!found)
        {
            global::System.Span<float> box = stackalloc float[6];
            if (ClientDALib.Renderer!.GetBoundingBox(engine_index(), 1.0f, box))
            {
                Vector center;
                if (ClientDALib.Renderer!.GetCentroid(engine_index(), 1.0f, out center))
                {
                    t.Translation = new Vector(center.X, center.Y, box[global::Liberty.Rendering.Meshes.RenderManager.BoxMaxZ]);
                }
            }
        }
        return t;
    }

    public override int set_target(IObjRW? target, ushort subObj, int client)
    {
        CGuided? guided = CGuided.cast(((CBase)this).cobject());
        if (!guided!.munitionarch()!.is_guided())
        {
            return -3;
        }

        if (guided.get_target() != target || guided.get_sub_target() != subObj)
        {
            bool own = client == -1 || client == (int)Space_GetClientID();
            if (!global::Liberty.Game.Common.Globals.SinglePlayer() || own)
            {
                guided.set_target(target);
                guided.set_sub_target(subObj);
            }
            if (own)
            {
                XSetTarget info = new XSetTarget();
                info.ship = get_id();
                info.slot = SUBOBJ_ID_NONE;
                info.target = target != null ? target.get_id() : 0;
                info.subObjID = subObj;
                Globals.g_pServer!.SetTarget(clientID, info);
            }
        }
        return 0;
    }
}

internal static partial class Munition_cpp
{
    internal static void ReportHit(CProjectile? projectile, CollisionInfo info, GameObject? other, ushort other_sub_obj)
    {
        SSPMunitionCollisionInfo hit = new SSPMunitionCollisionInfo();
        hit.unknown04 = projectile!.owner;
        hit.unknown00 = projectile.archetype!.archID.id;
        hit.unknown08 = other!.get_id();
        hit.unknown0C = other_sub_obj;
        hit.pos = info.position;
        Globals.g_pServer!.SPMunitionCollision(hit, clientID);
    }
}
