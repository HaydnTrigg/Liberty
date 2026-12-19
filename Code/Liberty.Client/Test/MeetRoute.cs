using System;
using Liberty.Client.Flight;
using Liberty.Client.Screens;

namespace Liberty.Client.Test;

public static class MeetRoute
{
    public static void OnPlayerListed(string? name, ClientId player)
    {
        if (s_otherName.Length != 0 && s_otherName == name)
        {
            s_otherPlayer = player;
            TestDriver.Report($"{name} is on the server (client {player})");
        }
    }

    public static void OnShipCreated(ClientId ownerPlayer, ObjectId ship)
    {
        if (s_otherPlayer != ClientId.None && ownerPlayer == s_otherPlayer && s_otherShip == ObjectId.None)
        {
            s_otherShip = ship;
            TestDriver.Report($"the other's ship {ship} created");
        }
    }

    public static void OnChat(ChatId from, string? text)
    {
        if (s_otherPlayer == ClientId.None || from != s_otherPlayer)
        {
            return;
        }
        if (s_otherName + ": " + MeetLine(s_otherRole) == text)
        {
            s_chatReceived = true;
            TestDriver.Report($"chat: {text}");
        }
    }

    public static void OnGroupMessage(GroupMessageType type, ClientId client)
    {
        if (s_otherPlayer == ClientId.None || client != s_otherPlayer)
        {
            return;
        }
        if (type == GroupMessageType.Invited && !s_joinSent)
        {
            s_joinSent = true;
            TestDriver.Report("invited");
            Chat.SendGroupMessage(GroupMessageType.Join, s_otherPlayer);
        }
        else if (type == GroupMessageType.MemberAdded && !s_grouped)
        {
            s_grouped = true;
            TestDriver.Report("in a group with the other");
        }
    }

    public static readonly TestRoute Route = new() { Name = "meet", Start = Start, Update = Update };

    internal const float MoveDistance = 50.0f;

    internal const ulong LingerTime = 5000;

    internal static string? s_otherRole = "";

    internal static string s_otherName = "";

    internal static ClientId s_otherPlayer;

    internal static ObjectId s_otherShip;

    internal static bool s_otherShipPlaced;

    internal static Vector s_otherShipStart;

    internal static bool s_otherMoved;

    internal static bool s_chatSent;

    internal static bool s_chatReceived;

    internal static bool s_joined;

    internal static bool s_flown;

    internal static ulong s_metTime;

    internal static bool s_inviteSent;

    internal static bool s_joinSent;

    internal static bool s_grouped;

    internal static string MeetLine(string? role) => "meet " + role;

    internal static void Start()
    {
        string role = TestDriver.Role;
        if (role != "a" && role != "b")
        {
            TestDriver.Finish(false, "LIBERTY_TEST_ROLE is not a or b");
            return;
        }
        s_otherRole = role == "a" ? "b" : "a";
        s_otherName = TestDriver.CharacterName(s_otherRole);
    }

    internal static void Update()
    {
        if (!s_joined)
        {
            if (TestDriver.FindServer())
            {
                s_joined = true;
                if (TestDriver.JoinServer())
                {
                    TestDriver.Report("character started");
                }
            }
            return;
        }
        if (!s_flown && TestDriver.LaunchAndFly())
        {
            s_flown = true;
            TestDriver.Report("flown");
        }

        ClientGameObject? ship = s_otherShip != ObjectId.None ? ObjectDatabase.FindById(s_otherShip, ObjectKind.Ship) : null;
        if (ship != null && !s_otherMoved)
        {
            if (!s_otherShipPlaced)
            {
                s_otherShipStart = ship.GetPosition();
                s_otherShipPlaced = true;
            }
            else if ((ship.GetPosition() - s_otherShipStart).Magnitude() > MoveDistance)
            {
                s_otherMoved = true;
                TestDriver.Report("the other's ship moved");
            }
        }
        if (s_otherShip != ObjectId.None && !s_chatSent)
        {
            s_chatSent = true;
            Chat.SendText(MeetLine(TestDriver.Role), s_otherPlayer);
        }

        ulong now = (ulong)Environment.TickCount64;
        if (s_metTime == 0 && s_flown && s_otherMoved && s_chatReceived)
        {
            s_metTime = now;
            TestDriver.Report($"met {s_otherName}");
        }
        if (s_metTime != 0 && TestDriver.Role == "a" && !s_inviteSent)
        {
            s_inviteSent = true;
            Chat.SendGroupMessage(GroupMessageType.Invite, s_otherPlayer);
        }
        if (s_metTime != 0 && s_grouped && now - s_metTime > LingerTime)
        {
            TestDriver.Finish(true, null);
        }
    }
}
