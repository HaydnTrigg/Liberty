using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Bases;

public class ThornDeformable : ThornComponent
{
    public int AllocateAim(uint ikId, Vector position, Matrix3 orientation)
    {
        int slot = -1;
        for (int aimIndex = 0; aimIndex < MaxAims; aimIndex++)
        {
            if (!Aims[aimIndex].Active)
            {
                slot = aimIndex;
                break;
            }
        }
        if (slot != -1)
        {
            Aims[slot].IkId = ikId;
            Aims[slot].Target.Position = position;
            Aims[slot].Active = true;
            Aims[slot].Target.Orientation = orientation;
        }
        return slot;
    }

    public override int GetInstance()
    {
        return Character.GetInstance();
    }

    public readonly CharacterObject Character;

    public string? SpeakerName;

    public float FloorHeight;

    public DeformMotion[] Motions = Arrays.New<DeformMotion>(MaxMotions);

    public DeformAim[] Aims = Arrays.New<DeformAim>(MaxAims);

    public ThornDeformable(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity, CharacterObject character) : base(csys, script, entity)
    {
        Character = character;
        SpeakerName = null;
        FloorHeight = 0;
    }

    public override void Stop()
    {
        HeapStrings.Free(ref SpeakerName);

        foreach (DeformMotion motion in Motions)
        {
            if (motion.Active)
            {
                GetDeformable()?.StopSingleMotion(motion.Instance);
                CharacterScripts.Get().ReleaseScripts(motion.Id);
                motion.Instance = -1;
                motion.Id = 0;
                motion.EventId = -1;
                motion.Active = false;
            }
        }

        foreach (DeformAim aim in Aims)
        {
            if (aim.Active)
            {
                if (aim.Started)
                {
                    GetDeformable()?.EndAim(aim.Handle);
                }
                aim.Active = false;
            }
        }

        Character.LightGroup = 0;
        Character.SortGroup = 0;
        Character.RenderType = ThornRenderType.Model;
        Character.EndScripted(Script.KeepScript);
    }

    public override void Update(uint deltaTime)
    {
        Character.Update((int)deltaTime * 0.001);
    }

    public override bool StartMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        uint id = NicknameId.Create(motion.ScriptName);

        int slot = -1;
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (!Motions[motionIndex].Active)
            {
                slot = motionIndex;
                Motions[motionIndex].EventId = motion.EventId;
                Motions[motionIndex].Id = id;
                Motions[motionIndex].Active = true;
                break;
            }
        }
        if (slot == -1)
        {
            return false;
        }

        global::Liberty.Engine.Scene.Animation.ScriptSet? scripts = CharacterScripts.Get().LoadScripts(id);
        if (scripts == null)
        {
            GameLog.Warning($"Animation ({motion.ScriptName}) does not exist, skipping");
            return true;
        }

        Motions[slot].Instance = GetDeformable()?.StartMotion(scripts, motion.ScriptName ?? "",
            motion.StartTime, motion.TransitionDuration, motion.TimeScale, motion.Weight, global::Liberty.Engine.Scene.Animation.AnimationOptions.FromEventFlags(motion.EventFlags), motion.Heading) ?? -1;
        global::Liberty.Files.FileSystems.GeneralResult result = Motions[slot].Instance != -1 ? global::Liberty.Files.FileSystems.GeneralResult.Ok : global::Liberty.Files.FileSystems.GeneralResult.Generic;
        Character.AddMotion(Motions[slot].Instance);

        if (motion.LockedBone != null)
        {
            int bone = Character.FindPart(motion.LockedBone);
            if (bone != -1)
            {
                result = EngineHost.Animation.ExcludeInstance(bone);
                if (result != global::Liberty.Files.FileSystems.GeneralResult.Ok)
                {
                    GameLog.Warning($"Failed to block bone {motion.LockedBone} for animation {motion.ScriptName}, bone may already be locked");
                }
            }
        }
        return result == global::Liberty.Files.FileSystems.GeneralResult.Ok;
    }

    public override void StopMotion(global::Liberty.Engine.Thorn.ThornMotionEvent motion)
    {
        int slot = -1;
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (Motions[motionIndex].Active && Motions[motionIndex].EventId == motion.EventId)
            {
                slot = motionIndex;
                break;
            }
        }

        if (motion.LockedBone != null)
        {
            int bone = Character.FindPart(motion.LockedBone);
            if (bone != -1)
            {
                EngineHost.Animation.IncludeInstance(bone);
            }
        }

        if (slot == -1)
        {
            return;
        }
        DeformMotion deformMotion = Motions[slot];
        Character.RemoveMotion(deformMotion.Instance);
        if (deformMotion.Active)
        {
            GetDeformable()?.StopSingleMotion(deformMotion.Instance);
            CharacterScripts.Get().ReleaseScripts(deformMotion.Id);
            deformMotion.Instance = -1;
            deformMotion.Id = 0;
            deformMotion.EventId = -1;
            deformMotion.Active = false;
        }
    }

    public override bool StartIK(global::Liberty.Engine.Thorn.ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
    {
        int endEffector = Character.FindPart(ikEvent.EndEffector);
        int root = GetAncestor(endEffector, (int)ikEvent.CountToRoot);
        if (endEffector == -1 || root == -1)
        {
            return false;
        }

        int slot = AllocateAim(ikEvent.IKId, SceneFrame.TransformFromFrame(position), SceneFrame.TransformFromFrame(orientation));
        if (slot == -1)
        {
            return false;
        }

        DeformAim aim = Aims[slot];
        global::Liberty.Engine.Thorn.ThornIKFlags flags = ikEvent.Flags;
        global::Liberty.Rendering.Characters.AimDescription description = new global::Liberty.Rendering.Characters.AimDescription
        {
            Root = root,
            EndEffector = endEffector,
            Target = () => Aims[slot].Target.Position,
            Orientation = () => Aims[slot].Target.Orientation,
            AimsAtPoint = flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.AimsAtPoint),
            Axis = flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.AimsI) ? global::Liberty.Rendering.Characters.AimAxis.I :
                flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.AimsJ) ? global::Liberty.Rendering.Characters.AimAxis.J :
                flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.AimsK) ? global::Liberty.Rendering.Characters.AimAxis.K : null,
            PlacesEndEffector = ikEvent.MoveTo || flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.PlacesEndEffector),
            OrientsEndEffector = ikEvent.PointAt || flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.OrientsEndEffector),
            IgnoresLimits = (ikEvent.PointAt && ikEvent.CountToRoot == 1) || flags.HasFlag(global::Liberty.Engine.Thorn.ThornIKFlags.IgnoresLimits),
            Overlay = (flags & (global::Liberty.Engine.Thorn.ThornIKFlags.IgnoresLimits | global::Liberty.Engine.Thorn.ThornIKFlags.Overlays)) != 0,
            DampingFactor = ikEvent.DampingFactor,
        };

        aim.Handle = GetDeformable()?.StartAim(description, ikEvent.TransitionDuration);
        global::Liberty.Files.FileSystems.GeneralResult result = aim.Handle != null ? global::Liberty.Files.FileSystems.GeneralResult.Ok : global::Liberty.Files.FileSystems.GeneralResult.Generic;
        Character.AddAim(aim.Handle);
        aim.Started = result == global::Liberty.Files.FileSystems.GeneralResult.Ok;
        return aim.Started;
    }

    public override void UpdateIK(global::Liberty.Engine.Thorn.ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
    {
        int slot = -1;
        for (int aimIndex = 0; aimIndex < MaxAims; aimIndex++)
        {
            if (Aims[aimIndex].Active && Aims[aimIndex].IkId == ikEvent.IKId)
            {
                slot = aimIndex;
                break;
            }
        }

        if (slot == -1 || !Aims[slot].Started)
        {
            return;
        }
        Aims[slot].Target.Position = SceneFrame.TransformFromFrame(position);
        Aims[slot].Target.Orientation = SceneFrame.TransformFromFrame(orientation);
    }

    public override void StopIK(global::Liberty.Engine.Thorn.ThornIKEvent ikEvent)
    {
        int slot = -1;
        for (int aimIndex = 0; aimIndex < MaxAims; aimIndex++)
        {
            if (Aims[aimIndex].Active && Aims[aimIndex].IkId == ikEvent.IKId)
            {
                slot = aimIndex;
                break;
            }
        }

        if (slot == -1)
        {
            return;
        }
        DeformAim aim = Aims[slot];
        Character.RemoveAim(aim.Handle);
        if (aim.Active)
        {
            if (aim.Started)
            {
                GetDeformable()?.EndAim(aim.Handle);
            }
            aim.Active = false;
        }
    }

    public override void GetPartTransform(global::Liberty.Engine.Thorn.ThornTargetType targetType, string? targetPart, ref Transform transform)
    {
        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 orientation = Matrix3.Identity;

        if (targetType == global::Liberty.Engine.Thorn.ThornTargetType.Root)
        {
            int instance = Character.GetInstance();
            if (instance == -1)
            {
                return;
            }
            position = EngineHost.Engine.GetPosition(instance);
            orientation = EngineHost.Engine.GetOrientation(instance);
        }
        else if (targetType == global::Liberty.Engine.Thorn.ThornTargetType.Part)
        {
            int instance = Character.FindPart(targetPart);
            if (instance == -1)
            {
                GameLog.Warning($"Invalid part name {targetPart} in GetPartTransform");
                return;
            }
            position = EngineHost.Engine.GetPosition(instance);
            orientation = EngineHost.Engine.GetOrientation(instance);
        }
        else if (targetType == global::Liberty.Engine.Thorn.ThornTargetType.Hardpoint)
        {
            HardpointSummary hardpoints = Character.Hardpoints;
            int hardpoint = hardpoints.FindName(targetPart);
            if (hardpoint == -1)
            {
                GameLog.Error($"Invalid hardpoint name {targetPart} in GetPartTransform");
                return;
            }
            int instance = hardpoints.GetInstance(hardpoint);
            global::Liberty.Engine.Scene.HardpointInfo placement = hardpoints.GetInfo(hardpoint);
            Csys part = new Csys();
            part.Position = EngineHost.Engine.GetPosition(instance);
            part.Orientation = EngineHost.Engine.GetOrientation(instance);
            position = part.TransformFromFrame(placement.Point);
            orientation = part.TransformFromFrame(placement.Orientation);
        }

        transform.Translation = SceneFrame.TransformToFrame(position);
        transform.Orientation = SceneFrame.TransformToFrame(orientation);
    }

    public override void SetPosition(Vector position)
    {
        GetDeformable()?.SetPosition(SceneFrame.TransformFromFrame(position));
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        GetDeformable()?.SetOrientation(SceneFrame.TransformFromFrame(orientation));
    }

    public override void GetPosition(ref Vector position)
    {
        position = SceneFrame.TransformToFrame(EngineHost.Engine.GetPosition(Character.GetInstance()));
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = SceneFrame.TransformToFrame(EngineHost.Engine.GetOrientation(Character.GetInstance()));
    }

    public override void SetFloorHeight(float height)
    {
        FloorHeight = height;
        Vector floor = SceneFrame.TransformFromFrame(new Vector(0.0f, FloorHeight, 0.0f));
        Character.SetFloorHeight(floor.Y);
    }

    public override void GetFloorHeight(ref float height)
    {
        height = FloorHeight;
    }

    public override bool ConnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        this.Connect(connect.TargetEntityIndex, connect.ParentHardpoint, connect.EntityIndex, connect.Hardpoint);
        Script.SetConnected(connect.EntityIndex, true);
        return true;
    }

    public override void DisconnectHardpoints(global::Liberty.Engine.Thorn.ThornConnectHardpointsEvent connect)
    {
        Disconnect(connect.TargetEntityIndex, connect.ParentHardpoint, connect.EntityIndex, connect.Hardpoint);
        Script.SetConnected(connect.EntityIndex, false);
    }

    public override bool GetSpeaker(string? name, ref uint voice, [NotNullWhen(true)] ref CharacterObject? character)
    {
        if (name == null || !string.Equals(this.SpeakerName, name, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        voice = this.Character.Properties.Voice;
        character = this.Character;
        return true;
    }

    public Csys GetFrame()
    {
        int instance = Character.GetInstance();
        Csys frame = new Csys();
        frame.Position = EngineHost.Engine.GetPosition(instance);
        frame.Orientation = EngineHost.Engine.GetOrientation(instance);
        return frame;
    }

    public global::Liberty.Rendering.Characters.DeformableObject? GetDeformable()
    {
        return Character.Model.Deformable;
    }

    public override void SetScene(ThornScene? scene)
    {
        Character.Scene = scene;
    }

    public override void SetLighting(bool litAmbient, bool litDynamic, bool fog, bool runningLights)
    {
        Character.AmbientLit = litAmbient;
        Character.Lit = litDynamic;
        Character.Fog = fog;
        Character.RunningLights = runningLights;
    }

    public static int GetAncestor(int instance, int levels)
    {
        for (; levels > 0; levels--)
        {
            instance = EngineHost.Engine.GetInstanceParent(instance);
        }
        return instance;
    }

    public const int MaxMotions = 32;

    public const int MaxAims = 32;
}
