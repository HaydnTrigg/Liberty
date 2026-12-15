using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Server.Space;

public class LootLaunch
{
    public LootLaunch()
    {
        Id = ObjectId.None;
        HitPoints = 0.0f;
        ContentsHitPoints = 0.0f;
        Units = 0;
        FlaggedClient = ClientId.None;
        Infocard = StringId.None;
        CanAiTractor = true;
        Temporary = false;
    }

    public ObjectId Id;

    private Archetype.Equipment? _crate;
    private Archetype.Equipment? _contents;

    [AllowNull]
    public Archetype.Equipment Crate
    {
        get => _crate ?? throw new System.InvalidOperationException("The loot launch has no crate.");
        set => _crate = value;
    }

    public float HitPoints;

    [AllowNull]
    public Archetype.Equipment Contents
    {
        get => _contents ?? throw new System.InvalidOperationException("The loot launch has no contents.");
        set => _contents = value;
    }

    public float ContentsHitPoints;
    public uint Units;

    public ClientId FlaggedClient;

    public StringId Infocard;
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
