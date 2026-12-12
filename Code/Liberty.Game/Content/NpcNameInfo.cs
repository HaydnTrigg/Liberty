namespace Liberty.Game.Content;

public struct NpcNameInfo
{
    public uint Rank;

    public uint FirstName;

    public uint LastName;

    public int Kind;

    public uint Number;

    public int Level;

    public uint ShipArchetype;

    public NpcNameInfo()
    {
        Rank = 0;
        FirstName = 0;
        LastName = 0;
        Kind = 1;
        Number = 0;
        Level = 0;
        ShipArchetype = 0;
    }

    public NpcNameInfo(uint rank, int kind, uint number, uint firstName, uint lastName)
    {
        this.Rank = rank;
        this.FirstName = firstName;
        this.LastName = lastName;
        this.Kind = kind;
        this.Number = number;
    }
}
