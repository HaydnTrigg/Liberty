using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Game.Content.RandomMissions;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.Encounters;

public class EncounterDescription : IEncounterTextParameters, IReferenceCounted
{
    [AllowNull]
    public RandomMission Mission
    {
        get => _mission ?? throw new InvalidOperationException("The encounter belongs to no mission.");
        set => _mission = value;
    }

    private RandomMission? _mission;
    public EncounterKind Kind;
    public SystemInfo? System;

    public SystemInfo RequiredSystem => System ?? throw new InvalidOperationException("The encounter has no system.");
    public int McCostume;
    public uint Voice;
    public BaseId OfferBase;
    public ReputationGroupId OfferGroup;
    public ReputationGroupId EnemyGroup;
    public float Level;
    public int Reward;
    public float ReputationHit;
    public float ReputationReward;
    public FormattedText Title = new();
    public MissionKind MissionType;
    public EncounterText RewardText = new();
    public EncounterText FailureText = new();

    public int ReferenceCount { get; set; } = 1;

    public EncounterDescription(EncounterKind kind)
    {
        this.Kind = kind;
        McCostume = 0;
        Voice = 0;
        OfferBase = BaseId.None;
        OfferGroup = ReputationGroupId.None;
        EnemyGroup = ReputationGroupId.None;
        Level = 0.0f;
        Reward = 0;
        ReputationHit = 0.0f;
        ReputationReward = 0.0f;
        MissionType = MissionKind.KillShips;
    }

    protected virtual void Destruct()
    {
        FailureText.Delete();
        RewardText.Delete();
        Title.Delete();
    }

    public void Delete() => Destruct();

    public virtual bool AppendParameter(EncounterTextParameter parameter, FormattedText text)
    {
        switch (parameter)
        {
            case EncounterTextParameter.OfferGroup:
                text.AppendReputationGroup(OfferGroup);
                return true;
            case EncounterTextParameter.HostileGroup:
                text.AppendReputationGroup(EnemyGroup);
                return true;
            case EncounterTextParameter.RewardMoney:
                text.AppendInt((uint)Reward);
                return true;
            case EncounterTextParameter.FactionReward:
                text.AppendInt((uint)FloatToInt(ReputationReward * 100.0f));
                return true;
            case EncounterTextParameter.FactionHit:
                text.AppendInt((uint)FloatToInt(ReputationHit * 100.0f));
                return true;
            case EncounterTextParameter.MissionDifficulty:
                text.AppendInt((uint)FloatToInt(Level));
                return true;
            case EncounterTextParameter.OfferBase:
                text.AppendBase(OfferBase);
                return true;
            case EncounterTextParameter.TargetSystem:
            {
                StringId name = StringId.None;
                StarSystems.GetName(RequiredSystem.GetId(), ref name);
                text.AppendString(name);
                return true;
            }
        }
        return false;
    }
}
