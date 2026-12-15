namespace Liberty.Game.Content.RandomMissions;

public class VignetteParameters
{
    public ReputationGroupId OfferGroup;

    public ReputationGroupId EnemyGroup;

    public int Reward;

    public float ReputationReward;

    public float ReputationHit;

    public BaseId OfferBase;

    public float Difficulty;

    public uint Zone;

    public Vector Position;

    public ClientId Player;

    public SystemId System;

    public VignetteParameters Clone()
    {
        VignetteParameters copy = new VignetteParameters();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteParameters other)
    {
        OfferGroup = other.OfferGroup;
        EnemyGroup = other.EnemyGroup;
        Reward = other.Reward;
        ReputationReward = other.ReputationReward;
        ReputationHit = other.ReputationHit;
        OfferBase = other.OfferBase;
        Difficulty = other.Difficulty;
        Zone = other.Zone;
        Position = other.Position;
        Player = other.Player;
        System = other.System;
    }

    public VignetteParameters()
    {
        OfferGroup = ReputationGroupId.None;
        EnemyGroup = ReputationGroupId.None;
        Reward = 0;
        ReputationReward = 0.0f;
        ReputationHit = 0.0f;
        OfferBase = BaseId.None;
        Difficulty = 0.0f;
        Zone = 0;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Player = ClientId.None;
        System = SystemId.None;
    }
}
