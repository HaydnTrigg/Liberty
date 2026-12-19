using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public abstract class ThornComponent : ThornControl
{
    public virtual void SetAttenuation(float attenuation)
    {
    }

    public virtual void Stop()
    {
    }

    public virtual void Link(Span<ThornComponent?> components, int count)
    {
    }

    public virtual bool GetSpeaker(string? name, ref uint voice, [NotNullWhen(true)] ref CharacterObject? character) => false;

    public abstract EngineInstance? GetInstance();

    public virtual void Draw(IRenderCamera camera)
    {
    }

    public virtual void SetScene(ThornScene? scene)
    {
    }

    public virtual void SetLighting(bool litAmbient, bool litDynamic, bool fog, bool runningLights)
    {
    }

    public virtual void UpdateSound()
    {
    }

    public virtual bool IsBackground() => false;

    public readonly Csys SceneFrame = new();

    public readonly ThornScript Script;

    public ThornEntityType Type;

    public string? Label;

    public bool IsReference;

    public ThornComponent(Csys csys, ThornScript script, ThornEntity entity)
    {
        this.SceneFrame.CopyFrom(csys);
        this.Script = script;
        Type = entity.EntityType;
        Label = entity.Label;
        IsReference = entity.IsReference;
    }

    public virtual void Delete() => Label = null;

    public void Connect(int childIndex, string? childHardpoint, int parentIndex, string? parentHardpoint)
    {
        ThornComponent? childEntity = Script.Components[childIndex];
        ThornComponent? parentEntity = Script.Components[parentIndex];
        if (childEntity == null || parentEntity == null)
        {
            return;
        }

        HardpointSummary childHardpoints = new HardpointSummary();
        HardpointSummary parentHardpoints = new HardpointSummary();
        childHardpoints.AnalyzeInstance(childEntity.GetInstance());
        parentHardpoints.AnalyzeInstance(parentEntity.GetInstance());

        if (EngineHost.Engine.Hardpoints.Connect(parentHardpoints.FindNameInstance(parentHardpoint), PartName.FromName(parentHardpoint),
                childHardpoints.FindNameInstance(childHardpoint), PartName.FromName(childHardpoint)) != HardpointConnectResult.Ok)
        {
            Log.Error($"Cannot connect hardpoint {parentHardpoint} on entity {parentEntity.Label} to hardpoint {childHardpoint} on entity {childEntity.Label}");
        }

        childHardpoints.Destroy();
        parentHardpoints.Destroy();
        parentHardpoints.Delete();
        childHardpoints.Delete();
    }

    public void Disconnect(int childIndex, string? childHardpoint, int parentIndex, string? parentHardpoint)
    {
        ThornComponent? childEntity = Script.Components[childIndex];
        ThornComponent? parentEntity = Script.Components[parentIndex];
        if (childEntity == null || parentEntity == null)
        {
            return;
        }

        HardpointSummary childHardpoints = new HardpointSummary();
        HardpointSummary parentHardpoints = new HardpointSummary();
        childHardpoints.AnalyzeInstance(childEntity.GetInstance());
        parentHardpoints.AnalyzeInstance(parentEntity.GetInstance());

        if (childHardpoints.FindNameInstance(childHardpoint)?.Detach() != true)
        {
            Log.Error($"Cannot disconnect hardpoint {parentHardpoint} on entity {parentEntity.Label} from hardpoint {childHardpoint} on entity {childEntity.Label}");
        }

        childHardpoints.Destroy();
        parentHardpoints.Destroy();
        parentHardpoints.Delete();
        childHardpoints.Delete();
    }

    public bool Matches(ThornEntityType type, string? name) => !IsReference && this.Type == type && string.CompareOrdinal(Label, name) == 0;
}
