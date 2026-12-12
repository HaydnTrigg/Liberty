namespace Liberty.Game.Content.RandomMissions;

public class VignetteParameters
{
    public uint OfferGroup;

    public uint EnemyGroup;

    public int Reward;

    public float ReputationReward;

    public float ReputationHit;

    public uint OfferBase;

    public float Difficulty;

    public uint Zone;

    public Vector Position;

    public uint Player;

    public uint System;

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
        OfferGroup = unchecked((uint)-1);
        EnemyGroup = unchecked((uint)-1);
        Reward = 0;
        ReputationReward = 0.0f;
        ReputationHit = 0.0f;
        OfferBase = 0;
        Difficulty = 0.0f;
        Zone = 0;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Player = 0;
        System = 0;
    }
}
