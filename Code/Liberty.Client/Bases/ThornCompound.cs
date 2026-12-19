using System;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class ThornCompound : ThornComponent
{
    public int AddMotion(ThornMotionEvent motion)
    {
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (!MotionUsed[motionIndex])
            {
                MotionEvents[motionIndex] = motion;
                MotionUsed[motionIndex] = true;
                return motionIndex;
            }
        }
        return -1;
    }

    public void GetRootTransform(ref Transform transform)
    {
        if (Instance == null)
        {
            return;
        }
        Vector position = Instance.Position;
        Matrix3 orientation = Instance.Orientation;
        transform.Translation = position;
        transform.Orientation = orientation;
    }

    public void RemoveMotion(int slot)
    {
        Motions[slot]?.Stop();
        Motions[slot]?.Dispose();
        Motions[slot] = null;
        MotionEvents[slot] = null;
        MotionUsed[slot] = false;
    }

    public override EngineInstance? GetInstance() => Instance;

    public SupportObject? Model;

    public EngineInstance? Instance;

    public Liberty.Engine.Scene.Animation.ScriptSet? Scripts;

    public bool Owned;

    public readonly Csys Origin = new();

    public readonly Csys Frame = new();

    public readonly ScriptInstance?[] Motions = new ScriptInstance?[MaxMotions];

    public readonly ThornMotionEvent?[] MotionEvents = new ThornMotionEvent?[MaxMotions];

    public readonly bool[] MotionUsed = new bool[MaxMotions];

    public readonly HardpointSummary Hardpoints = new();

    public override void Delete()
    {
        Hardpoints.Delete();
        base.Delete();
    }

    public ThornCompound(Csys csys, Csys origin, ThornScript script, ThornEntity entity) : base(csys, script, entity)
    {
        this.Origin.CopyFrom(origin);
        Frame.SetIdentity();
        ResetMotions();
        Hardpoints.Clear();
    }

    public override void Stop()
    {
        Hardpoints.Destroy();

        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (MotionUsed[motionIndex])
            {
                RemoveMotion(motionIndex);
            }
        }
        ResetMotions();

        if (Model != null)
        {
            Model.LightGroup = 3;
            Model.SortGroup = 0;
            Model.RenderType = ThornRenderType.Model;
            Model.RunningLights = false;
        }
    }

    public void SetInstance(EngineInstance? instance)
    {
        this.Instance = instance;
        Hardpoints.Destroy();
        Hardpoints.AnalyzeInstance(instance);
    }

    public void ResetMotions()
    {
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            Motions[motionIndex] = null;
            MotionEvents[motionIndex] = null;
            MotionUsed[motionIndex] = false;
        }
    }

    public override bool StartMotion(ThornMotionEvent motion)
    {
        if (Scripts != null)
        {
            int slot = AddMotion(motion);
            if (slot == -1)
            {
                return false;
            }
            this.Motions[slot] = Scripts?.CreateInstance(Instance, motion.ScriptName);
            if (this.Motions[slot] != null)
            {
                this.Motions[slot]?.Start(AnimationOptions.FromEventFlags(motion.EventFlags), motion.StartTime, motion.TimeScale,
                    motion.TransitionDuration, motion.Weight, motion.TranslationScale, null);
            }
        }
        return true;
    }

    public override void StopMotion(ThornMotionEvent motion)
    {
        if (Scripts != null)
        {
            int slot = -1;
            for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
            {
                if (MotionUsed[motionIndex] && MotionEvents[motionIndex] == motion)
                {
                    slot = motionIndex;
                    break;
                }
            }

            if (slot != -1)
            {
                RemoveMotion(slot);
            }
        }
    }

    public override void SetPosition(Vector position)
    {
        Frame.Position = position;
        Vector instancePosition = Frame.Position + Frame.Orientation * Origin.Position;
        Instance?.Position = SceneFrame.TransformFromFrame(instancePosition);
        Instance?.UpdateJoints();
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        Frame.Orientation = orientation;
        Matrix3 instanceOrientation = Frame.Orientation * Origin.Orientation;
        Instance?.Orientation = SceneFrame.TransformFromFrame(instanceOrientation);
        Instance?.UpdateJoints();
    }

    public override Vector GetPosition(Vector position)
    {
        Vector instancePosition = SceneFrame.TransformToFrame(Instance?.Position ?? default);
        Matrix3 instanceOrientation = SceneFrame.TransformToFrame(Instance?.Orientation ?? Matrix3.Identity);
        Matrix3 frameOrientation = instanceOrientation * Origin.Orientation.Transpose();
        position = instancePosition - frameOrientation * Origin.Position;
        return position;
    }

    public override Matrix3 GetOrientation(Matrix3 orientation)
    {
        Matrix3 instanceOrientation = SceneFrame.TransformToFrame(Instance?.Orientation ?? Matrix3.Identity);
        orientation = instanceOrientation * Origin.Orientation.Transpose();
        return orientation;
    }

    public override Transform GetPartTransform(ThornTargetType targetType, string? targetPart, Transform transform)
    {
        if (targetType == ThornTargetType.Root || (targetType == ThornTargetType.Part && (string.IsNullOrEmpty(targetPart) || string.Equals(targetPart, "root", StringComparison.OrdinalIgnoreCase))))
        {
            GetRootTransform(ref transform);
            return transform;
        }

        if (targetType == ThornTargetType.Hardpoint)
        {
            int index = Hardpoints.FindName(targetPart);
            if (index == -1)
            {
                return transform;
            }

            EngineInstance? partInstance = Hardpoints.GetInstance(index);
            HardpointInfo placement = Hardpoints.GetInfo(index);
            Vector partPosition = partInstance?.Position ?? default;
            Matrix3 partOrientation = partInstance?.Orientation ?? Matrix3.Identity;
            transform.Translation = partPosition + partOrientation * placement.Point;
            transform.Orientation = partOrientation * placement.Orientation;
            return transform;
        }

        Log.Error("Thorn requested a sub_part for which the implementation is not written");
        return transform;
    }

    public override bool ConnectHardpoints(ThornConnectHardpointsEvent connect)
    {
        this.Connect(connect.EntityIndex, connect.Hardpoint, connect.TargetEntityIndex, connect.ParentHardpoint);
        Script.SetConnected(connect.EntityIndex, true);
        return true;
    }

    public override void DisconnectHardpoints(ThornConnectHardpointsEvent connect)
    {
        Disconnect(connect.EntityIndex, connect.Hardpoint, connect.TargetEntityIndex, connect.ParentHardpoint);
        Script.SetConnected(connect.EntityIndex, false);
    }

    public override void SetScene(ThornScene? scene)
    {
        if (Model != null && Owned)
        {
            Model.Scene = scene;
        }
    }

    public override void SetLighting(bool litAmbient, bool litDynamic, bool fog, bool runningLights)
    {
        if (Model != null)
        {
            Model.AmbientLit = litAmbient;
            Model.Lit = litDynamic;
            Model.Fog = fog;
            Model.RunningLights = runningLights;
        }
    }

    public const int MaxMotions = 16;
}
