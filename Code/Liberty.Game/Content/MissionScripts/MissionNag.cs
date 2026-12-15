using System;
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
        Speaker = ObjectId.None;
        Client = ClientId.None;
        System = SystemId.None;
        Voice = 0;
        LastLine = 0;
        IndividualName = StringId.None;
        Done = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract void HandleEvent(ControllerMessage message);

    public bool Wants(ControllerMessage message) => Events.Contains(message.GetType());

    public ObjectId Speaker;

    public ClientId Client;

    public SystemId System;

    public Costume? Costume;

    public uint Voice;

    public uint LastLine;

    public StringId IndividualName;

    public bool Done;

    public List<Type> Events = new();

    public virtual void Say(string lineName)
    {
        ContentPlayer? player = ContentPlayer.Find(Client);
        if (player == null)
        {
            return;
        }

        ObjectId ship = player.GetShipId();
        if (ship.IsValid && ShipAi.GetBehaviorId(ship) == BehaviorType.Dock)
        {
            return;
        }

        if (!Speaker.IsValid)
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
        if (info == null || receiver == null || !receiver.GetShipId().IsValid)
        {
            return;
        }

        SystemId objectSystem = SystemId.None;
        SpaceObjects.GetSystem(Speaker, ref objectSystem);
        if (objectSystem.IsValid && objectSystem == receiver.GetSystemId())
        {
            info.SendComm(Speaker, receiver.GetShipId(), LastLine, 0, StringId.None, null, 0.5f);
        }
        else
        {
            info.SendComm(ObjectId.None, receiver.GetShipId(), LastLine, Voice, IndividualName, Costume, 0.5f);
        }
    }
}
