namespace Liberty.Game.Server;

public struct ShipTypeKills
{
    public ShipTypeKills()
    {
    }

    public ArchetypeId ShipArchetype = ArchetypeId.None;
    public int Count = 0;
}
