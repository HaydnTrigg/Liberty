using System.IO;
using static System.FormattableString;

namespace Liberty.Game.Content.RandomMissions;

public class RandomMissionInfo : Controllers.CreateParameters, IReferenceCounted
{
    public uint Player;

    public uint System;

    public uint OfferGroup;

    public uint EnemyGroup;

    public uint OfferBase;

    public FormattedText Text = new();

    public int Reward;

    public float ReputationReward;

    public float ReputationHit;

    public float TimeLimit;

    public float Difficulty;

    public int JumpPreference;

    public int ReferenceCount { get; set; } = 1;

    public RandomMissionInfo()
    {
        Player = 0;
        System = 0;
        OfferGroup = unchecked((uint)-1);
        EnemyGroup = unchecked((uint)-1);
        OfferBase = 0;
        Reward = 0;
        ReputationReward = 0.0f;
        ReputationHit = 0.0f;
        TimeLimit = MissionBoard.RandomMissionTime;
        Difficulty = MissionDifficulty.None;
        JumpPreference = 0;
    }

    public virtual void Save(TextWriter? file)
    {
        file!.WriteLine(Invariant($"offer_group = {(int)OfferGroup}"));
        file!.WriteLine(Invariant($"offer_base = {OfferBase}"));
        file!.WriteLine(Invariant($"reward = {Reward}"));
        MissionBoard.WriteFloat(file, "rep_reward", ReputationReward);
        MissionBoard.WriteFloat(file, "rep_hit", ReputationHit);
        MissionBoard.WriteFloat(file, "difficulty", Difficulty);
        file!.WriteLine(Invariant($"jump_pref = {JumpPreference}"));
    }

    public virtual void ReadValue(IniFileReader ini)
    {
        if (ini.IsValue("offer_group"))
        {
            OfferGroup = (uint)ini.GetValueInt(0);
        }
        else if (ini.IsValue("offer_base"))
        {
            OfferBase = (uint)ini.GetValueInt(0);
        }
        else if (ini.IsValue("reward"))
        {
            Reward = ini.GetValueInt(0);
        }
        else if (ini.IsValue("rep_reward"))
        {
            ReputationReward = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("rep_hit"))
        {
            ReputationHit = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("difficulty"))
        {
            Difficulty = ini.GetValueFloat(0);
        }
        else if (ini.IsValue("jump_pref"))
        {
            JumpPreference = ini.GetValueInt(0);
        }
    }
}
