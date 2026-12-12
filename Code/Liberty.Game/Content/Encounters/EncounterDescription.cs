using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterDescription : IEncounterTextParameters, IReferenceCounted
{
    public RandomMission? Mission;
    public int Kind;
    public SystemInfo? System;
    public int McCostume;
    public uint Voice;
    public uint OfferBase;
    public uint OfferGroup;
    public uint EnemyGroup;
    public float Level;
    public int Reward;
    public float ReputationHit;
    public float ReputationReward;
    public FormattedText Title = new();
    public byte MissionType;
    public EncounterText RewardText = new();
    public EncounterText FailureText = new();

    public int ReferenceCount { get; set; } = 1;

    public EncounterDescription(int kind)
    {
        Mission = null;
        this.Kind = kind;
        System = null;
        McCostume = 0;
        Voice = 0;
        OfferBase = 0;
        OfferGroup = unchecked((uint)-1);
        EnemyGroup = unchecked((uint)-1);
        Level = 0.0f;
        Reward = 0;
        ReputationHit = 0.0f;
        ReputationReward = 0.0f;
        MissionType = 0;
    }

    protected virtual void Destruct()
    {
        FailureText.Delete();
        RewardText.Delete();
        Title.Delete();
    }

    public void Delete() => Destruct();

    public virtual bool AppendParameter(int parameter, FormattedText? text)
    {
        switch (parameter)
        {
            case EncounterTextParameter.OfferGroup:
                text!.AppendReputationGroup(OfferGroup);
                return true;
            case EncounterTextParameter.HostileGroup:
                text!.AppendReputationGroup(EnemyGroup);
                return true;
            case EncounterTextParameter.RewardMoney:
                text!.AppendInt((uint)Reward);
                return true;
            case EncounterTextParameter.FactionReward:
                text!.AppendInt((uint)FloatToInt(ReputationReward * 100.0f));
                return true;
            case EncounterTextParameter.FactionHit:
                text!.AppendInt((uint)FloatToInt(ReputationHit * 100.0f));
                return true;
            case EncounterTextParameter.MissionDifficulty:
                text!.AppendInt((uint)FloatToInt(Level));
                return true;
            case EncounterTextParameter.OfferBase:
                text!.AppendBase(OfferBase);
                return true;
            case EncounterTextParameter.TargetSystem:
            {
                uint name = 0;
                StarSystems.GetName(System!.GetId(), ref name);
                text!.AppendString(name);
                return true;
            }
        }
        return false;
    }
}
