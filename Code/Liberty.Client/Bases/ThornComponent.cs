using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Bases;

public abstract class ThornComponent : BaseThornEntityControls
{
    public virtual void Stop()
    {
    }

    public virtual void Link(global::System.Span<ThornComponent?> components, int count)
    {
    }

    public virtual bool GetSpeaker(string? name, ref uint voice, [NotNullWhen(true)] ref CharacterObject? character)
    {
        return false;
    }

    public abstract int GetInstance();

    public virtual void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera)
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

    public virtual bool IsBackground()
    {
        return false;
    }

    public Csys SceneFrame = new();

    public readonly ThornScript Script;

    public global::Liberty.Engine.Thorn.ThornEntityType Type;

    public string? Label;

    public bool IsReference;

    public ThornComponent(Csys csys, ThornScript script, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        this.SceneFrame.CopyFrom(csys);
        this.Script = script;
        Type = entity.EntityType;
        HeapStrings.Copy(ref Label, entity.Label);
        IsReference = entity.IsReference;
    }

    protected virtual void Destruct()
    {
        HeapStrings.Free(ref Label);
    }

    public void Delete() => Destruct();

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

        if (EngineHost.Hardpoint.Connect(parentHardpoints.FindNameInstance(parentHardpoint), global::Liberty.Engine.Scene.PartName.FromName(parentHardpoint),
                childHardpoints.FindNameInstance(childHardpoint), global::Liberty.Engine.Scene.PartName.FromName(childHardpoint)) != global::Liberty.Engine.Scene.HardpointConnectResult.Ok)
        {
            GameLog.Error($"Cannot connect hardpoint {parentHardpoint} on entity {parentEntity.Label} to hardpoint {childHardpoint} on entity {childEntity.Label}");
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

        if (EngineHost.Engine.DestroyJoint(parentHardpoints.FindNameInstance(parentHardpoint),
                childHardpoints.FindNameInstance(childHardpoint)) != true)
        {
            GameLog.Error($"Cannot disconnect hardpoint {parentHardpoint} on entity {parentEntity.Label} from hardpoint {childHardpoint} on entity {childEntity.Label}");
        }

        childHardpoints.Destroy();
        parentHardpoints.Destroy();
        parentHardpoints.Delete();
        childHardpoints.Delete();
    }

    public bool Matches(global::Liberty.Engine.Thorn.ThornEntityType type, string? name)
    {
        return !IsReference && this.Type == type && string.CompareOrdinal(Label, name) == 0;
    }
}
