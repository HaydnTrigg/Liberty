namespace Liberty.Game.Server.Space;

public class LootLaunch
{
    public LootLaunch()
    {
        Id = 0;
        Crate = null;
        HitPoints = 0.0f;
        Contents = null;
        ContentsHitPoints = 0.0f;
        Units = 0;
        FlaggedClient = 0;
        Infocard = 0;
        CanAiTractor = true;
        Temporary = false;
    }

    public uint Id;

    public Archetype.Equipment? Crate;
    public float HitPoints;
    public Archetype.Equipment? Contents;
    public float ContentsHitPoints;
    public uint Units;

    public uint FlaggedClient;

    public uint Infocard;
    public Vector Velocity;
    public Vector Position;
    public Matrix3 Orientation;
    public Vector AngularVelocity;
    public bool CanAiTractor;

    public bool Temporary;

    public LootLaunch Clone()
    {
        return (LootLaunch)MemberwiseClone();
    }
}
