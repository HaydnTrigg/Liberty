namespace Liberty.Game.Server;

public class CreateLootItem
{
    public CreateLootItem()
    {
        Id = ObjectId.None;
        ContentsArchetypeId = ArchetypeId.None;
        ContentsHitPoints = 0;
        Units = 0;
        ArchetypeId = ArchetypeId.None;
        HitPoints = 0;
        Name = StringId.None;
        Temporary = false;
        Flagged = false;
    }

    public ObjectId Id;
    public ArchetypeId ContentsArchetypeId;
    public float ContentsHitPoints;
    public uint Units;
    public ArchetypeId ArchetypeId;
    public float HitPoints;
    public StringId Name;
    public Vector Position;
    public Quaternion Orientation;
    public Vector Velocity;
    public bool Temporary;
    public bool Flagged;
}
