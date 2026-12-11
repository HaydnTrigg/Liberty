
namespace Liberty.Client;
using static Liberty.Client.ScriptBase_cpp;

public partial class Thorn_Component
{
    public Thorn_Component(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity)
    {
        this.csys.CopyFrom(csys);
        this.script = script;
        type = entity.EntityType;
        malloc_strcpy(ref label, entity.Label);
        reference = (entity.Flags & global::Liberty.Engine.Thorn.ThornEntityFlags.EntityReference) != 0;
    }

    protected virtual void Destruct()
    {
        malloc_strfree(ref label);
    }

    public void Delete() => Destruct();

    public void connect(int child, string? child_hardpoint, int parent, string? parent_hardpoint)
    {
        Thorn_Component? child_entity = script.components[child];
        Thorn_Component? parent_entity = script.components[parent];
        if (child_entity == null || parent_entity == null)
        {
            return;
        }

        HardpointSummary child_hardpoints = new HardpointSummary();
        HardpointSummary parent_hardpoints = new HardpointSummary();
        child_hardpoints.analyze_instance(child_entity.get_instance());
        parent_hardpoints.analyze_instance(parent_entity.get_instance());

        if (EngineHost.Hardpoint.Connect(parent_hardpoints.find_name_instance(parent_hardpoint), global::Liberty.Engine.Scene.PartName.Of(parent_hardpoint),
                child_hardpoints.find_name_instance(child_hardpoint), global::Liberty.Engine.Scene.PartName.Of(child_hardpoint)) != 0)
        {
            GameLog.Error($"Lancer/gf/ScriptBase.cpp(53) : *** ERROR: Cannot connect hardpoint {parent_hardpoint} on entity {parent_entity.label} to hardpoint {child_hardpoint} on entity {child_entity.label}");
        }

        child_hardpoints.destroy();
        parent_hardpoints.destroy();
        parent_hardpoints.Delete();
        child_hardpoints.Delete();
    }

    public void disconnect(int child, string? child_hardpoint, int parent, string? parent_hardpoint)
    {
        Thorn_Component? child_entity = script.components[child];
        Thorn_Component? parent_entity = script.components[parent];
        if (child_entity == null || parent_entity == null)
        {
            return;
        }

        HardpointSummary child_hardpoints = new HardpointSummary();
        HardpointSummary parent_hardpoints = new HardpointSummary();
        child_hardpoints.analyze_instance(child_entity.get_instance());
        parent_hardpoints.analyze_instance(parent_entity.get_instance());

        if (EngineHost.Engine.DestroyJoint(parent_hardpoints.find_name_instance(parent_hardpoint),
                child_hardpoints.find_name_instance(child_hardpoint)) != true)
        {
            GameLog.Error($"Lancer/gf/ScriptBase.cpp(78) : *** ERROR: Cannot disconnect hardpoint {parent_hardpoint} on entity {parent_entity.label} from hardpoint {child_hardpoint} on entity {child_entity.label}");
        }

        child_hardpoints.destroy();
        parent_hardpoints.destroy();
        parent_hardpoints.Delete();
        child_hardpoints.Delete();
    }

    public bool matches(global::Liberty.Engine.Thorn.ThornEntityType type, string? name)
    {
        return !reference && this.type == type && string.CompareOrdinal(label, name) == 0;
    }
}

internal static partial class ScriptBase_cpp
{
}
