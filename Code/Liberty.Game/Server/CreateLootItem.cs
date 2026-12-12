namespace Liberty.Game.Server;

public class CreateLootItem
{
    public CreateLootItem()
    {
        Id = 0;
        ContentsArchetypeId = 0;
        ContentsHitPoints = 0;
        Units = 0;
        ArchetypeId = 0;
        HitPoints = 0;
        Name = 0;
        Temporary = false;
        Flagged = false;
    }

    public uint Id;
    public uint ContentsArchetypeId;
    public float ContentsHitPoints;
    public uint Units;
    public uint ArchetypeId;
    public float HitPoints;
    public uint Name;
    public Vector Position;
    public Quaternion Orientation;
    public Vector Velocity;
    public bool Temporary;
    public bool Flagged;
}
