using System;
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

    public abstract void Write(TextWriter? file);

    public abstract bool UpdateText();

    public abstract int GetObjectiveType();

    public abstract MissionObjective? CloneObjective();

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

    public void SetState(int type)
    {
        Objective.State = (uint)type;
    }

    public bool Hidden;

    public IdString Id = new();

    public uint TextId;

    public int Index;

    public Mission? Mission;

    public ContentPlayer? Player;

    public Player.MissionObjective Objective = new();

    public MissionObjective(Mission? mission)
    {
        Hidden = false;
        TextId = 0;
        Index = -1;
        this.Mission = mission;
        Player = null;
        Objective.State = 4;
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

    public static bool Create(int type, Mission? mission, ref MissionObjective? objective)
    {
        switch (type)
        {
        case 1:
            objective = new BaseObjective(mission);
            break;
        case 2:
            objective = new NavMarkerObjective(mission);
            break;
        case 3:
            objective = new IdsObjective(mission);
            break;
        case 4:
            objective = new ReputationInstanceObjective(mission);
            break;
        case 5:
            objective = new ObjectObjective(mission);
            break;
        case 6:
            objective = new ObjectObjective6(mission);
            break;
        case 7:
            objective = new TextObjective(mission);
            break;
        case 8:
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
        int state = 4;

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
                int type = 0;

                if (StartsLikeNumber(value))
                {
                    type = ini.GetValueInt(0);
                }
                else if (string.Equals(ini.GetValueString(0), "navmarker", StringComparison.OrdinalIgnoreCase))
                {
                    type = 2;
                }
                else if (string.Equals(ini.GetValueString(0), "base", StringComparison.OrdinalIgnoreCase))
                {
                    type = 1;
                }
                else if (string.Equals(ini.GetValueString(0), "ids", StringComparison.OrdinalIgnoreCase))
                {
                    type = 3;
                }
                else if (string.Equals(ini.GetValueString(0), "rep_inst", StringComparison.OrdinalIgnoreCase))
                {
                    type = 4;
                }

                if (type != 0)
                {
                    objective?.Delete();
                    objective = null;
                    if (Create(type, mission, ref objective))
                    {
                        objective!.Read(ini);
                    }
                }
            }
            else if (ini.IsValue("state"))
            {
                string value = NameLimits.Cut(ini.GetValueString(0), NameLimits.LongName);
                if (StartsLikeNumber(value))
                {
                    state = ini.GetValueInt(0);
                }
                else
                {
                    state = 10;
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

    public static void WriteAll(TextWriter? file, ObjectiveList objectives)
    {
        foreach (MissionObjective? objective in objectives)
        {
            file!.WriteLine("[NNObjective]");
            file!.WriteLine(Invariant($"nickname = {objective!.Id.Id}"));
            file!.Write(Invariant($"type = {objective.GetObjectiveType()}, "));
            objective.Write(file);
            file!.WriteLine();
            file!.WriteLine(Invariant($"state = {(int)objective.Objective.State}"));
            file!.WriteLine(Invariant($"hidden = {(objective.Hidden ? 1 : 0)}"));
            file!.WriteLine();
        }
    }

    public static bool StartsLikeNumber(string? text)
    {
        return !string.IsNullOrEmpty(text) && (char.IsAsciiDigit(text[0]) || text[0] == '-');
    }

    internal static void ReadNavMarker(IniFileReader ini, FormattedText.NavigationMarker marker, ref uint ids)
    {
        string value = NameLimits.Cut(ini.GetValueString(1), NameLimits.LongName);
        if (StartsLikeNumber(value))
        {
            marker.System = (uint)ini.GetValueInt(1);
        }
        else
        {
            GameApi.GetSystemId(ref marker.System, value);
        }
        ids = (uint)ini.GetValueInt(2);
        marker.IdsName = (uint)ini.GetValueInt(3);
        float z = (float)ini.GetValueNumber(6);
        float y = (float)ini.GetValueNumber(5);
        float x = (float)ini.GetValueNumber(4);
        marker.Position = new Vector(x, y, z);
    }

    internal static void WriteNavMarker(TextWriter? file, FormattedText.NavigationMarker marker, uint ids)
    {
        file!.Write(Invariant($"{marker.System}, "));
        file!.Write(Invariant($"{(int)ids}, "));
        file!.Write(Invariant($"{(int)marker.IdsName}, "));
        file!.Write(Invariant($"{marker.Position.X:F6}, {marker.Position.Y:F6}, {marker.Position.Z:F6}"));
    }
}
