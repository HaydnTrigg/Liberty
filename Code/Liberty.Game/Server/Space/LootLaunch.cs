using System;
using System.Diagnostics.CodeAnalysis;

namespace Liberty.Game.Server.Space;

public class LootLaunch
{
    public LootLaunch()
    {
        CanAiTractor = true;
    }

    public ObjectId Id;

    private Archetype.Equipment? _crate;
    private Archetype.Equipment? _contents;

    [AllowNull]
    public Archetype.Equipment Crate
    {
        get => _crate ?? throw new InvalidOperationException("The loot launch has no crate.");
        set => _crate = value;
    }

    public float HitPoints;

    [AllowNull]
    public Archetype.Equipment Contents
    {
        get => _contents ?? throw new InvalidOperationException("The loot launch has no contents.");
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
