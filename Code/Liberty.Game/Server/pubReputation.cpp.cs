
namespace Liberty.Game.Server;
using static Liberty.Game.Server.pubReputation_cpp;

public static partial class Pub
{
    public static partial class Reputation
    {
        public static void Alloc(ref int vibe, FmtStr first_name, FmtStr second_name)
        {
            AllocReputationID(ref vibe);

            int result = global::Liberty.Game.Common.Reputation.Vibe.Alloc(vibe);
            if (result == 0)
            {
                global::Liberty.Game.Common.Reputation.Vibe.SetName(vibe, first_name, second_name, null);
                SendReputation(vibe, 0);
            }
        }

        public static void Free(int vibe)
        {
            global::Liberty.Game.Common.Reputation.Vibe.Free(vibe);
            FreeReputationID(vibe);
        }

        public static int GetAffiliation(int vibe, ref uint group)
        {
            if (global::Liberty.Game.Common.Reputation.Vibe.GetAffiliation(vibe, ref group, true) != 0)
            {
                group = unchecked((uint)(-1));
                return -2;
            }
            return 0;
        }

        public static void SetAffiliation(int vibe, uint group)
        {
            if (global::Liberty.Game.Common.Reputation.Vibe.SetAffiliation(vibe, group, false) != 0)
            {
                return;
            }
            SendReputation(vibe, 0);
        }

        public static void SetReputation(int vibe, uint group, float feelings)
        {
            if (global::Liberty.Game.Common.Reputation.Vibe.SetGroupFeelingsTowards(vibe, group, feelings) != 0)
            {
                return;
            }
            SendReputation(vibe, 0);
        }

        public static void GetReputation(int vibe, uint group, ref float feelings)
        {
            feelings = 0.0f;
            global::Liberty.Game.Common.Reputation.Vibe.GetGroupFeelingsTowards(vibe, group, ref feelings);
        }

        public static int GetAttitude(int vibe, int other, ref float attitude)
        {
            attitude = 0.0f;
            return AttitudeResult(global::Liberty.Game.Common.Reputation.Vibe.AttitudeTowards(vibe, other, ref attitude));
        }

        public static void SetAttitude(int vibe, int other, float attitude)
        {
            int error = global::Liberty.Game.Common.Reputation.Vibe.AdjustAttitude(vibe, other, attitude);
            if (error == 0 && !SinglePlayer())
            {
                uint client = global::Liberty.Game.Common.Reputation.Vibe.GetClientID(other);
                if (client != 0)
                {
                    SendReputation(vibe, client);
                }
            }
            AttitudeResult(error);
        }

        public static void GetRank(int vibe, ref float rank)
        {
            uint value = 0;
            if (global::Liberty.Game.Common.Reputation.Vibe.GetRank(vibe, ref value) != 0)
            {
                rank = 0.0f;
                return;
            }
            rank = (float)value;
        }

        public static void SetRank(int vibe, float rank)
        {
            uint client = 0;
            uint oldRank = unchecked((uint)(-1));
            if (!SinglePlayer())
            {
                client = global::Liberty.Game.Common.Reputation.Vibe.GetClientID(vibe);
                if ((client & 0x3FFFFFFF) != 0)
                {
                    int clientVibe = (int)client;
                    global::Liberty.Game.Common.Reputation.Vibe.GetRank(clientVibe, ref oldRank);
                }
            }

            uint newRank = (uint)FloatToInt(rank);
            if (global::Liberty.Game.Common.Reputation.Vibe.SetRank(vibe, newRank) != 0)
            {
                return;
            }

            if ((client & 0x3FFFFFFF) != 0 && newRank != oldRank)
            {
                for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
                {
                    pClient.Send_FLPACKET_SERVER_MISCOBJUPDATE_PLAYER_RANK(player.client, client, newRank);
                }
            }
        }

        public static int GetReputationGroup(ref uint group, string? nickname)
        {
            string name = Text.Fit(nickname ?? "", 16 - 1);

            uint id = global::Liberty.Game.Common.Reputation.get_id(name);
            group = id;
            return id != unchecked((uint)(-1)) ? 0 : -2;
        }

        public static void GetName(int vibe, FmtStr first_name, FmtStr second_name)
        {
            string? name = null;
            global::Liberty.Game.Common.Reputation.Vibe.GetName(vibe, first_name, second_name, ref name);
        }

        public static void GetReputation(uint group, uint other, ref float feelings)
        {
            if (group == unchecked((uint)(-1)) || other == unchecked((uint)(-1)))
            {
                return;
            }
            global::Liberty.Game.Common.Reputation.get_feelings_towards(group, other, ref feelings);
        }

        public static void GetGroupName(uint group, ref uint name)
        {
            name = global::Liberty.Game.Common.Reputation.get_name(group);
        }

        public static void GetShortGroupName(uint group, ref uint name)
        {
            name = global::Liberty.Game.Common.Reputation.get_short_name(group);
        }

        public static int GetGroupFeelingsTowards(int vibe, uint group, ref float feelings)
        {
            return global::Liberty.Game.Common.Reputation.Vibe.GetGroupFeelingsTowards(vibe, group, ref feelings) == -1 ? -2 : 0;
        }

        public static void GetReputation(ref int vibe, string? nickname)
        {
            ID_String id = new(nickname);
            vibe = SolarReps.FindSolarRep(id);
        }

        public static void EnumerateGroups(Pub.Reputation.Enumerator enumerator)
        {
            GroupEnumerator callback = new(enumerator);
            global::Liberty.Game.Common.Reputation.enumerate(callback);
        }
    }
}

public static partial class Globals
{
    public static void SendReputation(int vibe, uint client)
    {
        if (Pub.SinglePlayer())
        {
            FLPACKET_SETREPUTATION info = new();
            info.vibe = vibe;
            info.relations = new FLPACKET_REPRELATION[Reputation.group_count()];

            Reputation.Relation[] relations = new Reputation.Relation[info.relations.Length];
            string? name = null;
            Reputation.Vibe.Get(info.vibe, ref info.affiliation, ref info.rank, ref info.relationCount,
                relations, info.firstName, info.secondName, ref name);
            for (int i = 0; i < relations.Length; i++)
            {
                info.relations[i].group = relations[i].group;
                info.relations[i].feeling = relations[i].feelings;
            }
            if (name != null)
            {
                for (int i = 0; i < name.Length; i++)
                {
                    info.name[i] = name[i];
                }
                info.name[name.Length] = 0;
            }
            else
            {
                info.name[0] = 0;
            }

            for (PlayerData? player = Players.traverse_active(null); player != null; player = Players.traverse_active(player))
            {
                pClient.Send_FLPACKET_SERVER_SETREPUTATION(player.get_client_id(), info);
            }

        }
        else if (Players.is_valid(client))
        {
            FLPACKET_SETREPUTATION info = new();
            info.vibe = vibe;
            info.affiliation = unchecked((uint)(-1));
            info.rank = 0;
            int player = Players[client].reputation;
            Reputation.Vibe.AttitudeTowards(info.vibe, player, ref info.attitude);
            pClient.Send_FLPACKET_SERVER_SETREPUTATION(client, info);
        }
    }
}

internal static partial class pubReputation_cpp
{
    internal static int AttitudeResult(int error)
    {
        switch (error)
        {
            case 0:
                return 0;

            case -2:
                return -3;

            default:
                return -2;
        }
    }

    public partial class GroupEnumerator : Reputation.RepGroupCB
    {
        public GroupEnumerator(Pub.Reputation.Enumerator to)
        {
            enumerator = to;
        }

        public override bool process(uint group)
        {
            return enumerator.process(group);
        }

        public Pub.Reputation.Enumerator enumerator;
    }
}
