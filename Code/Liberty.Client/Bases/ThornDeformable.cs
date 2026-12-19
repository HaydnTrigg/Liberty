using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Engine.Thorn;
using Liberty.Files.FileSystems;
using Liberty.Rendering.Characters;

namespace Liberty.Client.Bases;

public class ThornDeformable : ThornComponent
{
    public int AllocateAim(ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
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
            Aims[slot].Event = ikEvent;
            Aims[slot].Target.Position = position;
            Aims[slot].Active = true;
            Aims[slot].Target.Orientation = orientation;
        }
        return slot;
    }

    public override EngineInstance? GetInstance() => Character.GetInstance();

    public readonly CharacterObject Character;

    public string? SpeakerName;

    public float FloorHeight;

    public readonly DeformMotion[] Motions = Arrays.New<DeformMotion>(MaxMotions);

    public readonly DeformAim[] Aims = Arrays.New<DeformAim>(MaxAims);

    public ThornDeformable(Csys csys, ThornScript script, ThornEntity entity, CharacterObject character) : base(csys, script, entity)
    {
        Character = character;
        SpeakerName = null;
        FloorHeight = 0;
    }

    public override void Stop()
    {
        SpeakerName = null;

        foreach (DeformMotion motion in Motions)
        {
            if (motion.Active)
            {
                GetDeformable()?.StopSingleMotion(motion.Instance);
                CharacterScripts.Get().ReleaseScripts(motion.Id);
                motion.Instance = null;
                motion.Id = 0;
                motion.Event = null;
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

    public override void Update(uint deltaTime) => Character.Update((int)deltaTime * 0.001);

    public override bool StartMotion(ThornMotionEvent motion)
    {
        uint id = NicknameId.Create(motion.ScriptName);

        int slot = -1;
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (!Motions[motionIndex].Active)
            {
                slot = motionIndex;
                Motions[motionIndex].Event = motion;
                Motions[motionIndex].Id = id;
                Motions[motionIndex].Active = true;
                break;
            }
        }
        if (slot == -1)
        {
            return false;
        }

        if (CharacterScripts.Get().LoadScripts(id) is not { } scripts)
        {
            Log.Warning($"Animation ({motion.ScriptName}) does not exist, skipping");
            return true;
        }

        Motions[slot].Instance = GetDeformable()?.StartMotion(scripts, motion.ScriptName ?? "",
            motion.StartTime, motion.TransitionDuration, motion.TimeScale, motion.Weight, AnimationOptions.FromEventFlags(motion.EventFlags), motion.Heading);
        bool result = Motions[slot].Instance != null;
        Character.AddMotion(Motions[slot].Instance);

        if (motion.LockedBone != null)
        {
            if (Character.FindPart(motion.LockedBone) is { } bone)
            {
                result = EngineHost.Engine.Animation.ExcludeInstance(bone);
                if (!result)
                {
                    Log.Warning($"Failed to block bone {motion.LockedBone} for animation {motion.ScriptName}, bone may already be locked");
                }
            }
        }
        return result;
    }

    public override void StopMotion(ThornMotionEvent motion)
    {
        int slot = -1;
        for (int motionIndex = 0; motionIndex < MaxMotions; motionIndex++)
        {
            if (Motions[motionIndex].Active && Motions[motionIndex].Event == motion)
            {
                slot = motionIndex;
                break;
            }
        }

        if (motion.LockedBone != null)
        {
            if (Character.FindPart(motion.LockedBone) is { } bone)
            {
                EngineHost.Engine.Animation.IncludeInstance(bone);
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
            deformMotion.Instance = null;
            deformMotion.Id = 0;
            deformMotion.Event = null;
            deformMotion.Active = false;
        }
    }

    public override bool StartIK(ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
    {
        EngineInstance? endEffector = Character.FindPart(ikEvent.EndEffector);
        EngineInstance? root = GetAncestor(endEffector, (int)ikEvent.CountToRoot);
        if (endEffector == null || root == null)
        {
            return false;
        }

        int slot = AllocateAim(ikEvent, SceneFrame.TransformFromFrame(position), SceneFrame.TransformFromFrame(orientation));
        if (slot == -1)
        {
            return false;
        }

        DeformAim aim = Aims[slot];
        ThornIKFlags flags = ikEvent.Flags;
        AimDescription description = new AimDescription
        {
            Root = root,
            EndEffector = endEffector,
            Target = () => Aims[slot].Target.Position,
            Orientation = () => Aims[slot].Target.Orientation,
            AimsAtPoint = flags.HasFlag(ThornIKFlags.AimsAtPoint),
            Axis = flags.HasFlag(ThornIKFlags.AimsI) ? AimAxis.I :
                flags.HasFlag(ThornIKFlags.AimsJ) ? AimAxis.J :
                flags.HasFlag(ThornIKFlags.AimsK) ? AimAxis.K : null,
            PlacesEndEffector = ikEvent.MoveTo || flags.HasFlag(ThornIKFlags.PlacesEndEffector),
            OrientsEndEffector = ikEvent.PointAt || flags.HasFlag(ThornIKFlags.OrientsEndEffector),
            IgnoresLimits = (ikEvent.PointAt && ikEvent.CountToRoot == 1) || flags.HasFlag(ThornIKFlags.IgnoresLimits),
            Overlay = (flags & (ThornIKFlags.IgnoresLimits | ThornIKFlags.Overlays)) != 0,
            DampingFactor = ikEvent.DampingFactor,
        };

        aim.Handle = GetDeformable()?.StartAim(description, ikEvent.TransitionDuration);
        GeneralResult result = aim.Handle != null ? GeneralResult.Ok : GeneralResult.Generic;
        Character.AddAim(aim.Handle);
        aim.Started = result == GeneralResult.Ok;
        return aim.Started;
    }

    public override void UpdateIK(ThornIKEvent ikEvent, Vector position, Matrix3 orientation)
    {
        int slot = -1;
        for (int aimIndex = 0; aimIndex < MaxAims; aimIndex++)
        {
            if (Aims[aimIndex].Active && Aims[aimIndex].Event == ikEvent)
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

    public override void StopIK(ThornIKEvent ikEvent)
    {
        int slot = -1;
        for (int aimIndex = 0; aimIndex < MaxAims; aimIndex++)
        {
            if (Aims[aimIndex].Active && Aims[aimIndex].Event == ikEvent)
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

    public override Transform GetPartTransform(ThornTargetType targetType, string? targetPart, Transform transform)
    {
        Vector position = new Vector(0.0f, 0.0f, 0.0f);
        Matrix3 orientation = Matrix3.Identity;

        if (targetType == ThornTargetType.Root)
        {
            if (Character.GetInstance() is not { } instance)
            {
                return transform;
            }
            position = instance.Position;
            orientation = instance.Orientation;
        }
        else if (targetType == ThornTargetType.Part)
        {
            if (Character.FindPart(targetPart) is not { } instance)
            {
                Log.Warning($"Invalid part name {targetPart} in GetPartTransform");
                return transform;
            }
            position = instance.Position;
            orientation = instance.Orientation;
        }
        else if (targetType == ThornTargetType.Hardpoint)
        {
            HardpointSummary hardpoints = Character.Hardpoints;
            int hardpoint = hardpoints.FindName(targetPart);
            if (hardpoint == -1)
            {
                Log.Error($"Invalid hardpoint name {targetPart} in GetPartTransform");
                return transform;
            }
            EngineInstance? instance = hardpoints.GetInstance(hardpoint);
            HardpointInfo placement = hardpoints.GetInfo(hardpoint);
            Csys part = new Csys();
            part.Position = instance?.Position ?? default;
            part.Orientation = instance?.Orientation ?? Matrix3.Identity;
            position = part.TransformFromFrame(placement.Point);
            orientation = part.TransformFromFrame(placement.Orientation);
        }

        transform.Translation = SceneFrame.TransformToFrame(position);
        transform.Orientation = SceneFrame.TransformToFrame(orientation);
        return transform;
    }

    public override void SetPosition(Vector position) => GetDeformable()?.SetPosition(SceneFrame.TransformFromFrame(position));

    public override void SetOrientation(Matrix3 orientation) => GetDeformable()?.SetOrientation(SceneFrame.TransformFromFrame(orientation));

    public override Vector GetPosition(Vector position) => SceneFrame.TransformToFrame(Character.GetInstance()?.Position ?? default);

    public override Matrix3 GetOrientation(Matrix3 orientation) => SceneFrame.TransformToFrame(Character.GetInstance()?.Orientation ?? Matrix3.Identity);

    public override void SetFloorHeight(float height)
    {
        FloorHeight = height;
        Vector floor = SceneFrame.TransformFromFrame(new Vector(0.0f, FloorHeight, 0.0f));
        Character.SetFloorHeight(floor.Y);
    }

    public override float GetFloorHeight() => FloorHeight;

    public override bool ConnectHardpoints(ThornConnectHardpointsEvent connect)
    {
        this.Connect(connect.TargetEntityIndex, connect.ParentHardpoint, connect.EntityIndex, connect.Hardpoint);
        Script.SetConnected(connect.EntityIndex, true);
        return true;
    }

    public override void DisconnectHardpoints(ThornConnectHardpointsEvent connect)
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
        EngineInstance? instance = Character.GetInstance();
        Csys frame = new Csys();
        frame.Position = instance?.Position ?? default;
        frame.Orientation = instance?.Orientation ?? Matrix3.Identity;
        return frame;
    }

    public DeformableObject? GetDeformable() => Character.Model.Deformable;

    public override void SetScene(ThornScene? scene) => Character.Scene = scene;

    public override void SetLighting(bool litAmbient, bool litDynamic, bool fog, bool runningLights)
    {
        Character.AmbientLit = litAmbient;
        Character.Lit = litDynamic;
        Character.Fog = fog;
        Character.RunningLights = runningLights;
    }

    public static EngineInstance? GetAncestor(EngineInstance? instance, int levels)
    {
        for (; levels > 0; levels--)
        {
            instance = instance?.Parent;
        }
        return instance;
    }

    public const int MaxMotions = 32;

    public const int MaxAims = 32;
}
