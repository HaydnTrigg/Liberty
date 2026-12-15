using System;

namespace Liberty.Client.Bases;

public class ThornCompound : ThornComponent
{
    public int AddMotion(int eventId)
    {
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (!MotionUsed[motionIndex])
            {
                MotionEvents[motionIndex] = eventId;
                MotionUsed[motionIndex] = true;
                return motionIndex;
            }
        }
        return -1;
    }

    public void GetRootTransform(ref Transform transform)
    {
        if (Instance == -1)
        {
            return;
        }
        Vector position = EngineHost.Engine.GetPosition(Instance);
        Matrix3 orientation = EngineHost.Engine.GetOrientation(Instance);
        transform.Translation = position;
        transform.Orientation = orientation;
    }

    public void RemoveMotion(int slot)
    {
        EngineHost.Animation.ScriptStop(Motions[slot]);
        EngineHost.Animation.ReleaseScriptInstance(Motions[slot]);
        Motions[slot] = -1;
        MotionEvents[slot] = -1;
        MotionUsed[slot] = false;
    }

    public override int GetInstance()
    {
        return Instance;
    }

    public SupportObject? Model;

    public int Instance;

    public Liberty.Engine.Scene.Animation.ScriptSet? Scripts;

    public bool Owned;

    public Csys Origin = new();

    public Csys Frame = new();

    public int[] Motions = new int[MaxMotions];

    public int[] MotionEvents = new int[MaxMotions];

    public bool[] MotionUsed = new bool[MaxMotions];

    public HardpointSummary Hardpoints = new();

    protected override void Destruct()
    {
        Hardpoints.Delete();
        base.Destruct();
    }

    public ThornCompound(Csys csys, Csys origin, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Model = null;
        Instance = -1;
        Scripts = null;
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

    public void SetInstance(int instance)
    {
        this.Instance = instance;
        Hardpoints.Destroy();
        Hardpoints.AnalyzeInstance(instance);
    }

    public void ResetMotions()
    {
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            Motions[motionIndex] = -1;
            MotionEvents[motionIndex] = -1;
            MotionUsed[motionIndex] = false;
        }
    }

    public override bool StartMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        if (Scripts != null)
        {
            int slot = AddMotion(motion.EventId);
            if (slot == -1)
            {
                return false;
            }
            this.Motions[slot] = EngineHost.Animation.CreateScriptInstance(Scripts, Instance, motion.ScriptName);
            if (this.Motions[slot] != -1)
            {
                EngineHost.Animation.ScriptStart(this.Motions[slot], global::Liberty.Engine.Scene.Animation.AnimationOptions.FromEventFlags(motion.EventFlags), motion.StartTime, motion.TimeScale,
                    motion.TransitionDuration, motion.Weight, motion.TranslationScale, null);
            }
        }
        return true;
    }

    public override void StopMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        if (Scripts != null)
        {
            int slot = -1;
            for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
            {
                if (MotionUsed[motionIndex] && MotionEvents[motionIndex] == motion.EventId)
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
        EngineHost.Engine.SetPosition(Instance, SceneFrame.TransformFromFrame(instancePosition));
        EngineHost.Engine.UpdateInstance(Instance, 0);
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        Frame.Orientation = orientation;
        Matrix3 instanceOrientation = Frame.Orientation * Origin.Orientation;
        EngineHost.Engine.SetOrientation(Instance, SceneFrame.TransformFromFrame(instanceOrientation));
        EngineHost.Engine.UpdateInstance(Instance, 0);
    }

    public override void GetPosition(ref Vector position)
    {
        Vector instancePosition = SceneFrame.TransformToFrame(EngineHost.Engine.GetPosition(Instance));
        Matrix3 instanceOrientation = SceneFrame.TransformToFrame(EngineHost.Engine.GetOrientation(Instance));
        Matrix3 frameOrientation = instanceOrientation * Origin.Orientation.Transpose();
        position = instancePosition - frameOrientation * Origin.Position;
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        Matrix3 instanceOrientation = SceneFrame.TransformToFrame(EngineHost.Engine.GetOrientation(Instance));
        orientation = instanceOrientation * Origin.Orientation.Transpose();
    }

    public override void GetPartTransform(global::Liberty.Engine.Thorn.ThornTargetType targetType, string? targetPart, ref Transform transform)
    {
        if (targetType == global::Liberty.Engine.Thorn.ThornTargetType.Root || (targetType == global::Liberty.Engine.Thorn.ThornTargetType.Part && (string.IsNullOrEmpty(targetPart) || string.Equals(targetPart, "root", StringComparison.OrdinalIgnoreCase))))
        {
            GetRootTransform(ref transform);
            return;
        }

        if (targetType == global::Liberty.Engine.Thorn.ThornTargetType.Hardpoint)
        {
            int index = Hardpoints.FindName(targetPart);
            if (index == -1)
            {
                return;
            }

            int partInstance = Hardpoints.GetInstance(index);
            global::Liberty.Engine.Scene.HardpointInfo placement = Hardpoints.GetInfo(index);
            Vector partPosition = EngineHost.Engine.GetPosition(partInstance);
            Matrix3 partOrientation = EngineHost.Engine.GetOrientation(partInstance);
            transform.Translation = partPosition + partOrientation * placement.Point;
            transform.Orientation = partOrientation * placement.Orientation;
            return;
        }

        GameLog.Error("Thorn requested a sub_part for which the implementation is not written");
    }

    public override bool ConnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        this.Connect(connect.EntityIndex, connect.Hardpoint, connect.TargetEntityIndex, connect.ParentHardpoint);
        Script.SetConnected(connect.EntityIndex, true);
        return true;
    }

    public override void DisconnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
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
