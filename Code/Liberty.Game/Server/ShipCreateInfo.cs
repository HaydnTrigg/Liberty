namespace Liberty.Game.Server;

public class ShipCreateInfo : EquippedObjectCreateInfo
{
    public ShipCreateInfo()
    {
        OwnerPlayer = ClientId.None;
        Rank = 0;
        PlayerVibe = -1;
        GroupId = 0;
        UsingTradelane = false;
    }

    public override void Clear()
    {
        base.Clear();
        OwnerPlayer = ClientId.None;
        Rank = 0;
        PlayerVibe = -1;
        GroupId = 0;
        UsingTradelane = false;
    }

    public ClientId OwnerPlayer;
    public uint Rank;
    public Vector Velocity;
    public Vector AngularVelocity;
    public int PlayerVibe;
    public uint GroupId;
    public bool UsingTradelane;

    public ShipCreateInfo Clone()
    {
        ShipCreateInfo copy = new ShipCreateInfo();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(ShipCreateInfo other)
    {
        Id = other.Id;
        ArchetypeId = other.ArchetypeId;
        Base = other.Base;
        Vibe = other.Vibe;
        Costume = other.Costume;
        VoiceId = other.VoiceId;
        Position = other.Position;
        Orientation = other.Orientation;
        HitPoints = other.HitPoints;
        Loadout = other.Loadout;
        Equipment.CopyFrom(other.Equipment);
        CollisionGroups.Clear();
        CollisionGroups.AddRange(other.CollisionGroups);
        Flagged = other.Flagged;
        OwnerPlayer = other.OwnerPlayer;
        Rank = other.Rank;
        Velocity = other.Velocity;
        AngularVelocity = other.AngularVelocity;
        PlayerVibe = other.PlayerVibe;
        GroupId = other.GroupId;
        UsingTradelane = other.UsingTradelane;
    }
}
