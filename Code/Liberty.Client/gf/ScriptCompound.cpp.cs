
using System;
namespace Liberty.Client;
using static Liberty.Client.ScriptCompound_cpp;

public partial class Thorn_Compound
{
    public Thorn_Compound(Csys csys, Csys origin, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        @object = null;
        instance = -1;
        scripts = null;
        this.origin.CopyFrom(origin);
        frame.set_identity();
        reset_motions();
        hardpoints.clear();
    }

    public override void stop()
    {
        hardpoints.destroy();

        for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
        {
            if (motion_used[i])
            {
                remove_motion(i);
            }
        }
        reset_motions();

        if (@object != null)
        {
            @object.light_group = 3;
            @object.sort_group = 0;
            @object.render_type = 0;
            @object.running_lights = false;
        }
    }

    public void set_instance(int instance)
    {
        this.instance = instance;
        hardpoints.destroy();
        hardpoints.analyze_instance(instance);
    }

    public void reset_motions()
    {
        for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
        {
            motion[i] = -1;
            motion_event[i] = -1;
            motion_used[i] = false;
        }
    }

    public override bool StartMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        if (scripts != null)
        {
            int slot = add_motion(motion.EventId);
            if (slot == -1)
            {
                return false;
            }
            this.motion[slot] = EngineHost.Anim.CreateScriptInstance(scripts, instance, motion.ScriptName);
            if (this.motion[slot] != -1)
            {
                EngineHost.Anim.ScriptStart(this.motion[slot], (global::Liberty.Engine.Scene.Animation.AnimationFlags)motion.EventFlags, motion.StartTime, motion.TimeScale,
                    motion.TransitionDuration, motion.Weight, motion.TranslationScale, null);
            }
        }
        return true;
    }

    public override void StopMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        if (scripts != null)
        {
            int slot = -1;
            for (int i = 0; i < MAX_COMPOUND_MOTIONS; i++)
            {
                if (motion_used[i] && motion_event[i] == motion.EventId)
                {
                    slot = i;
                    break;
                }
            }

            if (slot != -1)
            {
                remove_motion(slot);
            }
        }
    }

    public override void SetPosition(Vector position)
    {
        frame.pos = position;
        Vector pos = frame.pos + frame.orient * origin.pos;
        EngineHost.Engine.SetPosition(instance, csys.trans_from_frame(pos));
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        frame.orient = orientation;
        Matrix3 orient = frame.orient * origin.orient;
        EngineHost.Engine.SetOrientation(instance, csys.trans_from_frame(orient));
        EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
    }

    public override void GetPosition(ref Vector position)
    {
        Vector pos = csys.trans_to_frame(EngineHost.Engine.GetPosition(instance));
        Matrix3 orient = csys.trans_to_frame(EngineHost.Engine.GetOrientation(instance));
        Matrix3 frame_orient = orient * origin.orient.Transpose();
        position = pos - frame_orient * origin.pos;
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        Matrix3 orient = csys.trans_to_frame(EngineHost.Engine.GetOrientation(instance));
        orientation = orient * origin.orient.Transpose();
    }

    public override void GetPartTransform(uint targetType, string? targetPart, ref Transform transform)
    {
        if (targetType == global::Liberty.Engine.Thorn.ThornTarget.Root || (targetType == global::Liberty.Engine.Thorn.ThornTarget.Part && (string.IsNullOrEmpty(targetPart) || string.Equals(targetPart, "root", StringComparison.OrdinalIgnoreCase))))
        {
            get_root_transform(ref transform);
            return;
        }

        if (targetType == global::Liberty.Engine.Thorn.ThornTarget.Hardpoint)
        {
            int index = hardpoints.find_name(targetPart);
            if (index == -1)
            {
                return;
            }

            int part = hardpoints.get_instance(index);
            global::Liberty.Engine.Scene.HardpointInfo info = hardpoints.get_info(index);
            Vector pos = EngineHost.Engine.GetPosition(part);
            Matrix3 orient = EngineHost.Engine.GetOrientation(part);
            transform.Translation = pos + orient * info.Point;
            transform.Orientation = orient * info.Orientation;
            return;
        }

        GameLog.Error("Lancer/gf/ScriptCompound.cpp(178) : ERROR:General:Thorn requested a sub_part for which the implementation is not written");
    }

    public override bool ConnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        this.connect(connect.EntityIndex1, connect.Hardpoint, connect.EntityIndex2, connect.ParentHardpoint);
        script.set_connected(connect.EntityIndex1, true);
        return true;
    }

    public override void DisconnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        disconnect(connect.EntityIndex1, connect.Hardpoint, connect.EntityIndex2, connect.ParentHardpoint);
        script.set_connected(connect.EntityIndex1, false);
    }

    public override void set_scene(Thorn_Scene? scene)
    {
        if (@object != null && owned)
        {
            @object.scene = scene;
        }
    }

    public override void set_lighting(bool lit_ambient, bool lit_dynamic, bool fog, bool running_lights)
    {
        if (@object != null)
        {
            @object.ambient_lit = lit_ambient;
            @object.lit = lit_dynamic;
            @object.fog = fog;
            @object.running_lights = running_lights;
        }
    }
}

internal static partial class ScriptCompound_cpp
{
}
