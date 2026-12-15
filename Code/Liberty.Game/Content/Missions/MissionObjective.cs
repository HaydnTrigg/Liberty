using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;
using static System.FormattableString;

namespace Liberty.Game.Content.Missions;

public abstract class MissionObjective
{
    protected virtual void Destruct()
    {
        Objective.Delete();
    }

    public void Delete() => Destruct();

    public abstract void Read(IniFileReader ini);

    public abstract void Write(TextWriter file);

    public abstract bool UpdateText();

    public abstract MissionObjectiveType GetObjectiveType();

    public abstract MissionObjective CloneObjective();

    protected void CopyFrom(MissionObjective other)
    {
        Hidden = other.Hidden;
        Id = other.Id;
        TextId = other.TextId;
        Index = other.Index;
        Mission = other.Mission;
        Player = other.Player;
        Objective.CopyFrom(other.Objective);
    }

    public void SetState(ObjectiveState state)
    {
        Objective.State = state;
    }

    public bool Hidden;

    public IdString Id = new();

    public StringId TextId;

    public int Index;

    public Mission? Mission;

    public ContentPlayer? Player;

    protected Mission RequiredMission => Mission ?? throw new InvalidOperationException("The objective has no mission.");

    protected ContentPlayer RequiredPlayer => Player ?? throw new InvalidOperationException("The objective has no player.");

    public Player.MissionObjective Objective = new();

    public MissionObjective(Mission? mission)
    {
        Hidden = false;
        TextId = StringId.None;
        Index = -1;
        this.Mission = mission;
        Player = null;
        Objective.State = new() { Kind = ObjectiveKind.Inactive };
        if (mission != null)
        {
            Player = mission.OwnerPlayer;
        }
    }

    public virtual bool IsSameObjective(MissionObjective other)
    {
        return GetObjectiveType() == other.GetObjectiveType() && Objective.Text.Equal(other.Objective.Text);
    }

    internal static Player.MissionObjective[] NewMissionObjectives(int count)
    {
        Player.MissionObjective[] objectives = new Player.MissionObjective[count];
        for (int objectiveIndex = 0; objectiveIndex < count; objectiveIndex++)
        {
            objectives[objectiveIndex] = new Player.MissionObjective();
        }
        return objectives;
    }

    public static bool Create(MissionObjectiveType type, Mission? mission, [NotNullWhen(true)] ref MissionObjective? objective)
    {
        switch (type)
        {
        case MissionObjectiveType.Base:
            objective = new BaseObjective(mission);
            break;
        case MissionObjectiveType.NavMarker:
            objective = new NavMarkerObjective(mission);
            break;
        case MissionObjectiveType.Ids:
            objective = new IdsObjective(mission);
            break;
        case MissionObjectiveType.ReputationInstance:
            objective = new ReputationInstanceObjective(mission);
            break;
        case MissionObjectiveType.Object:
            objective = new ObjectObjective(mission);
            break;
        case MissionObjectiveType.Object6:
            objective = new ObjectObjective6(mission);
            break;
        case MissionObjectiveType.Text:
            objective = new TextObjective(mission);
            break;
        case MissionObjectiveType.Number:
            objective = new NumberObjective(mission);
            break;
        }
        return objective != null;
    }

    public static void Read(IniFileReader ini, Mission? mission, ObjectiveList objectives)
    {
        IdString id = new();
        bool hidden = false;
        MissionObjective? objective = null;
        ObjectiveState state = new() { Kind = ObjectiveKind.Inactive };

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                id.Id = (uint)LeadingNumber.WrappingInteger(ini.GetValueString(0));
                if (id.Id == 0)
                {
                    id.Id = NicknameId.Create(ini.GetValueString(0));
                }
            }
            else if (ini.IsValue("type"))
            {
                string value = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);
                MissionObjectiveType type = MissionObjectiveType.None;

                if (StartsLikeNumber(value))
                {
                    type = (MissionObjectiveType)ini.GetValueInt(0);
                }
                else if (string.Equals(ini.GetValueString(0), "navmarker", StringComparison.OrdinalIgnoreCase))
                {
                    type = MissionObjectiveType.NavMarker;
                }
                else if (string.Equals(ini.GetValueString(0), "base", StringComparison.OrdinalIgnoreCase))
                {
                    type = MissionObjectiveType.Base;
                }
                else if (string.Equals(ini.GetValueString(0), "ids", StringComparison.OrdinalIgnoreCase))
                {
                    type = MissionObjectiveType.Ids;
                }
                else if (string.Equals(ini.GetValueString(0), "rep_inst", StringComparison.OrdinalIgnoreCase))
                {
                    type = MissionObjectiveType.ReputationInstance;
                }

                if (type != MissionObjectiveType.None)
                {
                    objective?.Delete();
                    objective = null;
                    if (Create(type, mission, ref objective))
                    {
                        objective.Read(ini);
                    }
                }
            }
            else if (ini.IsValue("state"))
            {
                string value = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);
                if (StartsLikeNumber(value))
                {
                    state = ObjectiveState.FromNumber((uint)ini.GetValueInt(0));
                }
                else
                {
                    state = new() { Kind = ObjectiveKind.Step };
                    if (string.Equals("ACTIVE", ini.GetValueString(0), StringComparison.OrdinalIgnoreCase))
                    {
                        hidden = false;
                    }
                    else if (string.Equals("HIDDEN", ini.GetValueString(0), StringComparison.OrdinalIgnoreCase))
                    {
                        hidden = true;
                    }
                }
            }
            else if (ini.IsValue("hidden"))
            {
                hidden = ini.GetValueBool(0);
            }
        }

        if (objective != null)
        {
            objective.Id = id;
            objective.SetState(state);
            objective.Hidden = hidden;
            objectives.Add(objective);
        }
    }

    public static void WriteAll(TextWriter file, ObjectiveList objectives)
    {
        foreach (MissionObjective objective in objectives)
        {
            file.WriteLine("[NNObjective]");
            file.WriteLine(Invariant($"nickname = {objective.Id.Id}"));
            file.Write(Invariant($"type = {(int)objective.GetObjectiveType()}, "));
            objective.Write(file);
            file.WriteLine();
            file.WriteLine(Invariant($"state = {objective.Objective.State.ToNumber()}"));
            file.WriteLine(Invariant($"hidden = {(objective.Hidden ? 1 : 0)}"));
            file.WriteLine();
        }
    }

    public static bool StartsLikeNumber(string text)
    {
        return !string.IsNullOrEmpty(text) && (char.IsAsciiDigit(text[0]) || text[0] == '-');
    }

    internal static void ReadNavMarker(IniFileReader ini, FormattedText.NavigationMarker marker, ref StringId ids)
    {
        string value = NameLimits.Cut(ini.GetValueString(1), NameLimits.LongName);
        if (StartsLikeNumber(value))
        {
            marker.System = new SystemId((uint)ini.GetValueInt(1));
        }
        else
        {
            GameApi.GetSystemId(ref marker.System, value);
        }
        ids = (StringId)ini.GetValueInt(2);
        marker.IdsName = (StringId)ini.GetValueInt(3);
        float z = (float)ini.GetValueNumber(6);
        float y = (float)ini.GetValueNumber(5);
        float x = (float)ini.GetValueNumber(4);
        marker.Position = new Vector(x, y, z);
    }

    internal static void WriteNavMarker(TextWriter file, FormattedText.NavigationMarker marker, StringId ids)
    {
        file.Write(Invariant($"{marker.System}, "));
        file.Write(Invariant($"{(int)ids}, "));
        file.Write(Invariant($"{(int)marker.IdsName}, "));
        file.Write(Invariant($"{marker.Position.X:F6}, {marker.Position.Y:F6}, {marker.Position.Z:F6}"));
    }
}
