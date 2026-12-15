namespace Liberty.Game.Content;

public struct NpcNameInfo
{
    public uint Rank;

    public StringId FirstName;

    public uint LastName;

    public int ShipCount;

    public uint Number;

    public int Level;

    public ArchetypeId ShipArchetype;

    public NpcNameInfo()
    {
        Rank = 0;
        FirstName = StringId.None;
        LastName = 0;
        ShipCount = 1;
        Number = 0;
        Level = 0;
        ShipArchetype = ArchetypeId.None;
    }

    public NpcNameInfo(uint rank, int shipCount, uint number, StringId firstName, uint lastName)
    {
        this.Rank = rank;
        this.FirstName = firstName;
        this.LastName = lastName;
        this.ShipCount = shipCount;
        this.Number = number;
    }
}
