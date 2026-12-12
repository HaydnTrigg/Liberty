using System;
using System.IO;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content.MissionScripts;

public abstract class TriggerCondition
{
    public TriggerCondition(MissionBase? mission)
    {
        this.Mission = mission;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void Read(IniFileReader ini);

    public abstract bool Test(int @event, object? data);

    public virtual void Activate()
    {
    }

    public virtual void Deactivate()
    {
    }

    public virtual void Save(TextWriter? file)
    {
    }

    public virtual void Load(IniFileReader ini)
    {
    }

    public MissionBase? Mission;

    internal static void ReadTick(IniFileReader ini, uint index, ref int tick)
    {
        if (!ini.IsValueEmpty(index))
        {
            if (string.Equals(ini.GetValueString(index), "TICK_AWAY", StringComparison.OrdinalIgnoreCase))
            {
                tick = (int)DistanceTick.TickAway;
            }
            else if (string.Equals(ini.GetValueString(index), "TICK_TOWARDS", StringComparison.OrdinalIgnoreCase))
            {
                tick = (int)DistanceTick.TickTowards;
            }
            else if (string.Equals(ini.GetValueString(index), "TICK_ALWAYS", StringComparison.OrdinalIgnoreCase))
            {
                tick = (int)DistanceTick.TickAlways;
            }
        }
    }

    internal static void ReadSide(IniFileReader ini, ref bool inside)
    {
        string? side = ini.GetValueString(0);

        if (string.Equals(side, "inside", StringComparison.OrdinalIgnoreCase))
        {
            inside = true;
        }
        else if (string.Equals(side, "outside", StringComparison.OrdinalIgnoreCase))
        {
            inside = false;
        }
    }

    internal static bool CountDistance(float currentDistance, bool inside, float distance, int tick, float time, ref float last, ref float timeLeft, float duration)
    {
        if (inside ? currentDistance < distance : currentDistance > distance)
        {
            float change = currentDistance - last;

            last = currentDistance;
            if (tick == (int)DistanceTick.TickAlways || (change <= 0.0f && tick == (int)DistanceTick.TickTowards) || (change >= 0.0f && tick == (int)DistanceTick.TickAway))
            {
                timeLeft -= time;
            }
            return timeLeft <= 0.0f;
        }

        timeLeft = duration;
        return false;
    }

    internal static bool IsInSpace(MissionBase? mission)
    {
        return ContentPlayer.Find(mission.OwnerClient) != null && mission.OwnerPlayer.Ship != null &&
            mission.OwnerPlayer.GetSystem() != null;
    }

    internal static float SquaredDistance(in Vector first, in Vector second)
    {
        float deltaX = first.X - second.X;
        float deltaY = first.Y - second.Y;
        float deltaZ = first.Z - second.Z;

        return deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ;
    }

    internal static void ReadBase(IniFileReader ini, ref uint @base)
    {
        string name = NameLimits.Cut(ini.GetValueString(0), NameLimits.ShortName);

        if (name != "ANY")
        {
            GameApi.GetBaseId(ref @base, name);
        }
    }

    internal static bool MatchesData(object? data, uint id)
    {
        return data != null && (NicknameId.IsNull(id) || ((ControllerArguments)data).Id == id);
    }

    internal static void ReadCharacterPlace(IniFileReader ini, ref string fixture, ref uint @base, ref uint location)
    {
        fixture = NameLimits.Cut(ini.GetValueString(0), NameLimits.ShortName);
        GameApi.GetBaseId(ref @base, ini.GetValueString(2));
        location = Gameflow.FindLocation(@base, ini.GetValueString(1));
    }

    internal static void ReadRoom(IniFileReader ini, ref uint @base, ref uint location)
    {
        GameApi.GetBaseId(ref @base, ini.GetValueString(1));
        location = Gameflow.FindLocation(@base, ini.GetValueString(0));
    }

    internal static bool IsInRoom(MissionBase? mission, object? data, uint @base, uint location)
    {
        if (data != null && ContentPlayer.Find(mission.OwnerClient) != null)
        {
            BaseInfo? info = mission.OwnerPlayer.GetBase();

            return info != null && info.Base == @base && location == ((ControllerArguments)data).Id;
        }
        return false;
    }

    internal static readonly uint s_activeStateId = NicknameId.Create("ACTIVE");

    internal static readonly uint s_inactiveStateId = NicknameId.Create("INACTIVE");

    internal static readonly uint s_completeStateId = NicknameId.Create("COMPLETE");

    internal static readonly uint s_onStateId = NicknameId.Create("ON");

    internal static readonly uint s_offStateId = NicknameId.Create("OFF");

    internal static void ReadSystem(string? name, ref uint system)
    {
        if (!string.Equals(name, "ANY", StringComparison.OrdinalIgnoreCase))
        {
            GameApi.GetSystemId(ref system, name);
        }
    }

    internal static bool Matches(uint id, uint expected)
    {
        return NicknameId.IsNull(expected) || id == expected;
    }
}
