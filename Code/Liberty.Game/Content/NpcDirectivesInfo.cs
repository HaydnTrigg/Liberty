namespace Liberty.Game.Content;

public class NpcDirectivesInfo : NpcObjectInfo
{
    public NpcDirectivesInfo()
    {
        Formation = null;
        FormationPosition = unchecked((uint)-1);
        Leader = -1;
        Controller = 0;
        Priority = ShipAi.DirectivePriority.HoldFire;
        ShipArchetype = ArchetypeId.None;
    }

    public VectorSet<uint> GetMembers()
    {
        return Members;
    }

    public Formation? GetFormation()
    {
        return Formation;
    }

    public uint GetFormationPosition()
    {
        return FormationPosition;
    }

    public int GetLeaderId()
    {
        return Leader;
    }

    public uint GetController()
    {
        return Controller;
    }

    public ShipAi.DirectivePriority GetPriority()
    {
        return Priority;
    }

    public ArchetypeId GetShipArchetype()
    {
        return ShipArchetype;
    }

    public Formation? Formation;

    public uint FormationPosition;

    public int Leader;

    public VectorSet<uint> Members = new();

    public DirectiveList Directives = new();

    public uint Controller;

    public ShipAi.DirectivePriority Priority;

    public ArchetypeId ShipArchetype;

    protected override void Destruct()
    {
        Directives.Clear();
        base.Destruct();
    }
}
