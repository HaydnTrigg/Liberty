using System.IO;
using static System.FormattableString;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.RandomMissions;

public class RandomMissionInfo : Controllers.CreateParameters, IReferenceCounted
{
    public ClientId Player;

    public SystemId System;

    public ReputationGroupId OfferGroup;

    public ReputationGroupId EnemyGroup;

    public BaseId OfferBase;

    public FormattedText Text = new();

    public int Reward;

    public float ReputationReward;

    public float ReputationHit;

    public float TimeLimit;

    public float Difficulty;

    public ConnectionType JumpPreference;

    public int ReferenceCount { get; set; } = 1;

    public RandomMissionInfo()
    {
        OfferGroup = ReputationGroupId.None;
        EnemyGroup = ReputationGroupId.None;
        TimeLimit = MissionBoard.RandomMissionTime;
        Difficulty = MissionDifficulty.None;
    }

    public virtual void Save(TextWriter file)
    {
        file.WriteLine(Invariant($"offer_group = {(int)OfferGroup.Value}"));
        file.WriteLine(Invariant($"offer_base = {OfferBase}"));
        file.WriteLine(Invariant($"reward = {Reward}"));
        MissionBoard.WriteFloat(file, "rep_reward", ReputationReward);
        MissionBoard.WriteFloat(file, "rep_hit", ReputationHit);
        MissionBoard.WriteFloat(file, "difficulty", Difficulty);
        file.WriteLine(Invariant($"jump_pref = {(int)JumpPreference}"));
    }

    public virtual void ReadValue(IniReader ini)
    {
        if (ini.IsValue("offer_group"))
        {
            OfferGroup = new ReputationGroupId((uint)ini.GetInt(0));
        }
        else if (ini.IsValue("offer_base"))
        {
            OfferBase = new BaseId((uint)ini.GetInt(0));
        }
        else if (ini.IsValue("reward"))
        {
            Reward = ini.GetInt(0);
        }
        else if (ini.IsValue("rep_reward"))
        {
            ReputationReward = ini.GetFloat(0);
        }
        else if (ini.IsValue("rep_hit"))
        {
            ReputationHit = ini.GetFloat(0);
        }
        else if (ini.IsValue("difficulty"))
        {
            Difficulty = ini.GetFloat(0);
        }
        else if (ini.IsValue("jump_pref"))
        {
            JumpPreference = (ConnectionType)ini.GetInt(0);
        }
    }
}
