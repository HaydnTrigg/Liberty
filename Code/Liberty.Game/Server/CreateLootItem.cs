namespace Liberty.Game.Server;

public class CreateLootItem
{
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
