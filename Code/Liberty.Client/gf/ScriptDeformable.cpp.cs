
namespace Liberty.Client;
using static Liberty.Client.ScriptDeformable_cpp;

public partial class DeformMotion
{
    public DeformMotion()
    {
        inst = -1;
        id = 0;
        event_id = -1;
        active = false;
    }
}

public partial class DeformAim
{
    public DeformAim()
    {
        handle = null;
        ik_id = 0;
        target.set_identity();
        active = false;
        started = false;
    }
}

public partial class Thorn_Deformable
{
    public Thorn_Deformable(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        character = null;
        name = null;
        floor_height = 0;
    }

    public override void stop()
    {
        malloc_strfree(ref name);

        foreach (DeformMotion motion in motions)
        {
            if (motion.active)
            {
                get_deformable()?.StopSingleMotion(motion.inst);
                CharacterInfo_GetManager().release_scripts(motion.id);
                motion.inst = -1;
                motion.id = 0;
                motion.event_id = -1;
                motion.active = false;
            }
        }

        foreach (DeformAim aim in aims)
        {
            if (aim.active)
            {
                if (aim.started)
                {
                    get_deformable()?.EndAim(aim.handle);
                }
                aim.active = false;
            }
        }

        if (character != null)
        {
            character.light_group = 0;
            character.sort_group = 0;
            character.render_type = 0;
            character.end_scripted(script.keep_script);
        }
    }

    public override void Update(uint deltaTime)
    {
        character.update((int)deltaTime * 0.001);
    }

    public override bool StartMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        uint id = CreateID(motion.ScriptName);

        int slot = -1;
        for (int i = 0; i < MAX_DEFORM_MOTIONS; i++)
        {
            if (!motions[i].active)
            {
                slot = i;
                motions[i].event_id = motion.EventId;
                motions[i].id = id;
                motions[i].active = true;
                break;
            }
        }
        if (slot == -1)
        {
            return false;
        }

        global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = CharacterInfo_GetManager().load_scripts(id);
        if (scripts == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Animation (%s) does not exist, skipping\n", "Lancer/gf/ScriptDeformable.cpp", 122, motion.ScriptName);
            return true;
        }

        motions[slot].inst = get_deformable()?.StartMotion(scripts, motion.ScriptName ?? "",
            motion.StartTime, motion.TransitionDuration, motion.TimeScale, motion.Weight, motion.EventFlags, motion.Heading) ?? -1;
        global::Liberty.Files.FileSystems.GenResult result = motions[slot].inst != -1 ? global::Liberty.Files.FileSystems.GenResult.Ok : global::Liberty.Files.FileSystems.GenResult.Generic;
        character.add_motion(motions[slot].inst);

        if (motion.LockedBone != null)
        {
            int bone = character.find_part(motion.LockedBone);
            if (bone != -1)
            {
                result = DALib.Anim.ExcludeInstance(bone);
                if (result != global::Liberty.Files.FileSystems.GenResult.Ok)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Failed to block bone %s for animation %s, bone may already be locked\n",
                        "Lancer/gf/ScriptDeformable.cpp", 139, motion.LockedBone, motion.ScriptName);
                }
            }
        }
        return result == global::Liberty.Files.FileSystems.GenResult.Ok;
    }

    public override void StopMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        int slot = -1;
        for (int i = 0; i < MAX_DEFORM_MOTIONS; i++)
        {
            if (motions[i].active && motions[i].event_id == motion.EventId)
            {
                slot = i;
                break;
            }
        }

        if (motion.LockedBone != null)
        {
            int bone = character.find_part(motion.LockedBone);
            if (bone != -1)
            {
                DALib.Anim.IncludeInstance(bone);
            }
        }

        if (slot == -1)
        {
            return;
        }
        DeformMotion deform_motion = motions[slot];
        character.remove_motion(deform_motion.inst);
        if (deform_motion.active)
        {
            get_deformable()?.StopSingleMotion(deform_motion.inst);
            CharacterInfo_GetManager().release_scripts(deform_motion.id);
            deform_motion.inst = -1;
            deform_motion.id = 0;
            deform_motion.event_id = -1;
            deform_motion.active = false;
        }
    }

    public override bool StartIK(global::Liberty.Engine.Thorn.ThornIKEvent @event, Vector ik_pos, Matrix3 ik_orient)
    {
        int end_effector = character.find_part(@event.EndEffector);
        int root = ThornScript_GetAncestor(end_effector, (int)@event.CountToRoot);
        if (end_effector == -1 || root == -1)
        {
            return false;
        }

        int slot = alloc_aim(@event.IKId, csys.trans_from_frame(ik_pos), csys.trans_from_frame(ik_orient));
        if (slot == -1)
        {
            return false;
        }

        DeformAim aim = aims[slot];
        global::Liberty.Rendering.Characters.AimDesc desc = new global::Liberty.Rendering.Characters.AimDesc
        {
            Name = "",
            Root = root,
            EndEffector = end_effector,
            Target = () => aims[slot].target.pos,
            Orientation = () => aims[slot].target.orient,
        };
        desc.Flags = @event.EventFlags;
        desc.DampingFactor = @event.DampingFactor;
        if (@event.PointAt)
        {
            desc.Flags |= global::Liberty.Rendering.Characters.AimDesc.EndEffectorOrientation;
            if (@event.CountToRoot == 1)
            {
                desc.Flags |= global::Liberty.Rendering.Characters.AimDesc.IgnoreLimits;
            }
        }
        if (@event.MoveTo)
        {
            desc.Flags |= global::Liberty.Rendering.Characters.AimDesc.EndEffectorPosition;
        }
        if ((@event.EventFlags & THORN_IK_OVERLAY) != 0)
        {
            desc.Flags |= global::Liberty.Rendering.Characters.AimDesc.Overlay;
        }

        aim.handle = get_deformable()?.StartAim(desc, @event.TransitionDuration);
        global::Liberty.Files.FileSystems.GenResult result = aim.handle != null ? global::Liberty.Files.FileSystems.GenResult.Ok : global::Liberty.Files.FileSystems.GenResult.Generic;
        character.add_aim(aim.handle);
        aim.started = result == global::Liberty.Files.FileSystems.GenResult.Ok;
        return aim.started;
    }

    public override void UpdateIK(global::Liberty.Engine.Thorn.ThornIKEvent @event, Vector ik_pos, Matrix3 ik_orient)
    {
        int slot = -1;
        for (int i = 0; i < MAX_DEFORM_AIMS; i++)
        {
            if (aims[i].active && aims[i].ik_id == @event.IKId)
            {
                slot = i;
                break;
            }
        }

        if (slot == -1 || !aims[slot].started)
        {
            return;
        }
        aims[slot].target.pos = csys.trans_from_frame(ik_pos);
        aims[slot].target.orient = csys.trans_from_frame(ik_orient);
    }

    public override void StopIK(global::Liberty.Engine.Thorn.ThornIKEvent @event)
    {
        int slot = -1;
        for (int i = 0; i < MAX_DEFORM_AIMS; i++)
        {
            if (aims[i].active && aims[i].ik_id == @event.IKId)
            {
                slot = i;
                break;
            }
        }

        if (slot == -1)
        {
            return;
        }
        DeformAim aim = aims[slot];
        character.remove_aim(aim.handle);
        if (aim.active)
        {
            if (aim.started)
            {
                get_deformable()?.EndAim(aim.handle);
            }
            aim.active = false;
        }
    }

    public override void GetPartTransform(uint targetType, string? targetPart, ref Transform transform)
    {
        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 orientation = Matrix3.Identity;

        if (targetType == global::Liberty.Engine.Thorn.ThornTarget.Root)
        {
            int instance = character.get_instance();
            if (instance == -1)
            {
                return;
            }
            position = DALib.Engine.GetPosition(instance);
            orientation = DALib.Engine.GetOrientation(instance);
        }
        else if (targetType == global::Liberty.Engine.Thorn.ThornTarget.Part)
        {
            int instance = character.find_part(targetPart);
            if (instance == -1)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: Invalid part name %s in get_sub_part_transform()\n", "Lancer/gf/ScriptDeformable.cpp", 300, targetPart);
                return;
            }
            position = DALib.Engine.GetPosition(instance);
            orientation = DALib.Engine.GetOrientation(instance);
        }
        else if (targetType == global::Liberty.Engine.Thorn.ThornTarget.Hardpoint)
        {
            HardpointSummary hardpoints = character.hardpoints;
            int hardpoint = hardpoints.find_name(targetPart);
            if (hardpoint == -1)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Invalid hardpoint name %s in get_sub_part_transform()\n", "Lancer/gf/ScriptDeformable.cpp", 312, targetPart);
                return;
            }
            int instance = hardpoints.get_instance(hardpoint);
            global::Liberty.Engine.Scene.HardpointInfo info = hardpoints.get_info(hardpoint);
            Csys part = new Csys();
            part.pos = DALib.Engine.GetPosition(instance);
            part.orient = DALib.Engine.GetOrientation(instance);
            position = part.trans_from_frame(info.Point);
            orientation = part.trans_from_frame(info.Orientation);
        }

        transform.Translation = csys.trans_to_frame(position);
        transform.Orientation = csys.trans_to_frame(orientation);
    }

    public override void SetPosition(Vector position)
    {
        get_deformable()?.SetPosition(csys.trans_from_frame(position));
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        get_deformable()?.SetOrientation(csys.trans_from_frame(orientation));
    }

    public override void GetPosition(ref Vector position)
    {
        position = csys.trans_to_frame(DALib.Engine.GetPosition(character.get_instance()));
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = csys.trans_to_frame(DALib.Engine.GetOrientation(character.get_instance()));
    }

    public override void SetFloorHeight(float height)
    {
        floor_height = height;
        Vector floor = csys.trans_from_frame(new Vector(0.0f, floor_height, 0.0f));
        character.set_floor_height(floor.Y);
    }

    public override void GetFloorHeight(ref float height)
    {
        height = floor_height;
    }

    public override bool ConnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        this.connect(connect.EntityIndex2, connect.ParentHardpoint, connect.EntityIndex1, connect.Hardpoint);
        script.set_connected(connect.EntityIndex1, true);
        return true;
    }

    public override void DisconnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        disconnect(connect.EntityIndex2, connect.ParentHardpoint, connect.EntityIndex1, connect.Hardpoint);
        script.set_connected(connect.EntityIndex1, false);
    }

    public override bool get_speaker(string? name, ref uint voice, ref CharacterObject? character)
    {
        if (name == null || CRuntime.StrICmp(this.name, name) != 0)
        {
            return false;
        }
        voice = this.character.properties.voice;
        character = this.character;
        return true;
    }

    public Csys get_frame()
    {
        int instance = character.get_instance();
        Csys frame = new Csys();
        frame.pos = DALib.Engine.GetPosition(instance);
        frame.orient = DALib.Engine.GetOrientation(instance);
        return frame;
    }

    public global::Liberty.Rendering.Characters.DeformableObject? get_deformable()
    {
        return character.model.deformable;
    }

    public override void set_scene(Thorn_Scene? scene)
    {
        character.scene = scene;
    }

    public override void set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights)
    {
        character.ambient_lit = lit_ambient;
        character.lit = lit_dynamic;
        character.fog = fog;
        character.running_lights = running_lights;
    }
}

internal static partial class ScriptDeformable_cpp
{
    internal const uint THORN_IK_OVERLAY = 0x80;
}
