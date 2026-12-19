using System;
using System.IO;
using Liberty.Game.Content.Bases;
using Liberty.Game.Content.Players;
using Liberty.Game.Server.Bases;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public abstract class TriggerCondition
{
    public TriggerCondition(MissionBase mission)
    {
        this.Mission = mission;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void Read(IniReader ini);

    public abstract bool Test(ControllerMessage? message);

    public virtual void Activate()
    {
    }

    public virtual void Deactivate()
    {
    }

    public virtual void Save(TextWriter file)
    {
    }

    public virtual void Load(IniReader ini)
    {
    }

    public readonly MissionBase Mission;

    internal static void ReadTick(IniReader ini, uint index, ref DistanceTick tick)
    {
        if (!ini.IsEmpty(index))
        {
            if (string.Equals(ini.GetString(index), "TICK_AWAY", StringComparison.OrdinalIgnoreCase))
            {
                tick = DistanceTick.TickAway;
            }
            else if (string.Equals(ini.GetString(index), "TICK_TOWARDS", StringComparison.OrdinalIgnoreCase))
            {
                tick = DistanceTick.TickTowards;
            }
            else if (string.Equals(ini.GetString(index), "TICK_ALWAYS", StringComparison.OrdinalIgnoreCase))
            {
                tick = DistanceTick.TickAlways;
            }
        }
    }

    internal static void ReadSide(IniReader ini, ref bool inside)
    {
        string side = ini.GetString(0);

        if (string.Equals(side, "inside", StringComparison.OrdinalIgnoreCase))
        {
            inside = true;
        }
        else if (string.Equals(side, "outside", StringComparison.OrdinalIgnoreCase))
        {
            inside = false;
        }
    }

    internal static bool CountDistance(float currentDistance, bool inside, float distance, DistanceTick tick, float time, ref float last, ref float timeLeft, float duration)
    {
        if (inside ? currentDistance < distance : currentDistance > distance)
        {
            float change = currentDistance - last;

            last = currentDistance;
            if (tick == DistanceTick.TickAlways || (change <= 0.0f && tick == DistanceTick.TickTowards) || (change >= 0.0f && tick == DistanceTick.TickAway))
            {
                timeLeft -= time;
            }
            return timeLeft <= 0.0f;
        }

        timeLeft = duration;
        return false;
    }

    internal static bool IsInSpace(MissionBase mission)
    {
        return ContentPlayer.Find(mission.OwnerClient) != null && mission.RequiredOwnerPlayer.Ship != null &&
            mission.RequiredOwnerPlayer.GetSystem() != null;
    }

    internal static float SquaredDistance(in Vector first, in Vector second)
    {
        float deltaX = first.X - second.X;
        float deltaY = first.Y - second.Y;
        float deltaZ = first.Z - second.Z;

        return deltaX * deltaX + deltaY * deltaY + deltaZ * deltaZ;
    }

    internal static void ReadBase(IniReader ini, ref BaseId @base)
    {
        string name = NameLimits.Cut(ini.GetString(0), NameLimits.ShortName);

        if (name != "ANY")
        {
            GameApi.GetBaseId(ref @base, name);
        }
    }

    internal static void ReadCharacterPlace(IniReader ini, ref string fixture, ref BaseId @base, ref RoomId location)
    {
        fixture = NameLimits.Cut(ini.GetString(0), NameLimits.ShortName);
        GameApi.GetBaseId(ref @base, ini.GetString(2));
        location = Gameflow.FindLocation(@base, ini.GetString(1));
    }

    internal static void ReadRoom(IniReader ini, ref BaseId @base, ref RoomId location)
    {
        GameApi.GetBaseId(ref @base, ini.GetString(1));
        location = Gameflow.FindLocation(@base, ini.GetString(0));
    }

    internal static bool IsInRoom(MissionBase mission, ControllerMessage? message, BaseId @base, RoomId location)
    {
        if (message is LocationMessage room && ContentPlayer.Find(mission.OwnerClient) != null)
        {
            BaseInfo? info = mission.RequiredOwnerPlayer.GetBase();

            return info != null && info.Base == @base && location == room.Location;
        }
        return false;
    }

    internal static readonly uint s_activeStateId = NicknameId.Create("ACTIVE");

    internal static readonly uint s_inactiveStateId = NicknameId.Create("INACTIVE");

    internal static readonly uint s_completeStateId = NicknameId.Create("COMPLETE");

    internal static readonly uint s_onStateId = NicknameId.Create("ON");

    internal static readonly uint s_offStateId = NicknameId.Create("OFF");

    internal static void ReadSystem(string name, ref SystemId system)
    {
        if (!string.Equals(name, "ANY", StringComparison.OrdinalIgnoreCase))
        {
            GameApi.GetSystemId(ref system, name);
        }
    }

    internal static bool Matches<T>(T id, T expected) where T : struct, IGameId<T>
    {
        return NicknameId.IsNull(expected.Value) || id.Value == expected.Value;
    }
}
