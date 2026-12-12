using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public abstract class MissionNag
{
    public MissionNag()
    {
        Speaker = 0;
        Client = 0;
        System = 0;
        Voice = 0;
        LastLine = 0;
        IndividualName = 0;
        Done = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void HandleEvent(int @event, object? data);

    public bool Wants(int @event)
    {
        foreach (uint wanted in Events)
        {
            if (wanted == (uint)@event)
            {
                return true;
            }
        }
        return false;
    }

    public uint Speaker;

    public uint Client;

    public uint System;

    public Costume? Costume;

    public uint Voice;

    public uint LastLine;

    public int IndividualName;

    public bool Done;

    public List<uint> Events = new();

    public virtual void Say(string? lineName)
    {
        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null)
        {
            return;
        }

        uint ship = player.GetShipId();
        if (!NicknameId.IsNull(ship) && ShipAi.GetBehaviorId(ship) == BehaviorTypes.Dock)
        {
            return;
        }

        if (NicknameId.IsNull(Speaker))
        {
            string nickname = lineName + "_01-";
            LastLine = GameApi.GetNicknameId(nickname);
            Player.SendNeuralNetMessage(Client, LastLine);
            return;
        }

        if (!GcsLineParts.GetLineVariant(lineName, "-", Voice, out string variant))
        {
            return;
        }
        LastLine = GameApi.GetNicknameId(variant);

        ContentPlayer? receiver = ContentPlayer.Find(Client);
        SystemInfo? info = SystemInfo.Get(System);
        if (info == null || receiver == null || NicknameId.IsNull(receiver.GetShipId()))
        {
            return;
        }

        uint objectSystem = 0;
        SpaceObjects.GetSystem(Speaker, ref objectSystem);
        if (!NicknameId.IsNull(objectSystem) && objectSystem == receiver.GetSystemId())
        {
            info.SendComm(Speaker, receiver.GetShipId(), LastLine, 0, 0, null, 0.5f);
        }
        else
        {
            info.SendComm(0, receiver.GetShipId(), LastLine, Voice, (uint)IndividualName, Costume, 0.5f);
        }
    }
}
