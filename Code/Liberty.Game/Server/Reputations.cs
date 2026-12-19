using Liberty.Game.Server.Space;
using Liberty.Game.Server.Players;

namespace Liberty.Game.Server;

public static class Reputations
{
    public abstract class Enumerator
    {
        public abstract bool Process(ReputationGroupId group);
    }

    public static void AllocateId(ref int id)
    {
        ServerModule module = ServerModule.Current;
        uint candidate = module._lastReputationId + 1;
        if (candidate >= IdCount)
        {
            candidate = 0;
        }

        bool searching = true;
        while (module._reputationIds[(int)candidate])
        {
            if (!searching)
            {
                break;
            }
            if (++candidate >= IdCount)
            {
                candidate = 0;
            }
            if (candidate == module._lastReputationId)
            {
                searching = false;
            }
        }

        if (!searching)
        {
            id = -1;
            return;
        }
        module._reputationIds[(int)candidate] = true;
        module._lastReputationId = candidate;
        id = (int)candidate;
    }

    public static void FreeId(int id)
    {
        if (id >= 0 && (uint)id < IdCount)
        {
            ServerModule.Current._reputationIds[id] = false;
        }
    }

    internal const uint IdCount = 4096;

    public static void Alloc(ref int vibe, FormattedText firstName, FormattedText secondName)
    {
        AllocateId(ref vibe);

        if (Reputation.Vibe.Alloc(vibe))
        {
            Reputation.Vibe.SetName(vibe, firstName, secondName, null);
            SendReputation(vibe, ClientId.None);
        }
    }

    public static void Free(int vibe)
    {
        Reputation.Vibe.Free(vibe);
        FreeId(vibe);
    }

    public static bool GetAffiliation(int vibe, ref ReputationGroupId group)
    {
        if (!Reputation.Vibe.GetAffiliation(vibe, ref group, true))
        {
            group = ReputationGroupId.None;
            return false;
        }
        return true;
    }

    public static void SetAffiliation(int vibe, ReputationGroupId group)
    {
        if (!Reputation.Vibe.SetAffiliation(vibe, group, false))
        {
            return;
        }
        SendReputation(vibe, ClientId.None);
    }

    public static void SetReputation(int vibe, ReputationGroupId group, float feelings)
    {
        if (!Reputation.Vibe.SetGroupFeelingsTowards(vibe, group, feelings))
        {
            return;
        }
        SendReputation(vibe, ClientId.None);
    }

    public static void GetReputation(int vibe, ReputationGroupId group, ref float feelings)
    {
        feelings = 0.0f;
        Reputation.Vibe.GetGroupFeelingsTowards(vibe, group, ref feelings);
    }

    public static bool GetAttitude(int vibe, int other, ref float attitude)
    {
        attitude = 0.0f;
        return Reputation.Vibe.AttitudeTowards(vibe, other, ref attitude);
    }

    public static void SetAttitude(int vibe, int other, float attitude)
    {
        bool adjusted = Reputation.Vibe.AdjustAttitude(vibe, other, attitude);
        if (adjusted && !GameApi.SinglePlayer())
        {
            ClientId client = Reputation.Vibe.GetClientId(other);
            if (client != ClientId.None)
            {
                SendReputation(vibe, client);
            }
        }
    }

    public static void GetRank(int vibe, ref float rank)
    {
        uint value = 0;
        if (!Reputation.Vibe.GetRank(vibe, ref value))
        {
            rank = 0.0f;
            return;
        }
        rank = (float)value;
    }

    public static void SetRank(int vibe, float rank)
    {
        ClientId client = ClientId.None;
        uint oldRank = unchecked((uint)(-1));
        if (!GameApi.SinglePlayer())
        {
            client = Reputation.Vibe.GetClientId(vibe);
            if (client != ClientId.None)
            {
                int clientVibe = (int)client.Value;
                Reputation.Vibe.GetRank(clientVibe, ref oldRank);
            }
        }

        uint newRank = (uint)FloatToInt(rank);
        if (!Reputation.Vibe.SetRank(vibe, newRank))
        {
            return;
        }

        if (client != ClientId.None && newRank != oldRank)
        {
            for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
            {
                ServerModule.Current.Client.SendPlayerRank(player.Client, client, newRank);
            }
        }
    }

    public static bool GetReputationGroup(ref ReputationGroupId group, string? nickname)
    {
        string name = nickname ?? "";

        ReputationGroupId id = Reputation.GetId(name);
        group = id;
        return id != ReputationGroupId.None;
    }

    public static void GetName(int vibe, FormattedText firstName, FormattedText secondName)
    {
        string? name = null;
        Reputation.Vibe.GetName(vibe, firstName, secondName, ref name);
    }

    public static void GetReputation(ReputationGroupId group, ReputationGroupId other, ref float feelings)
    {
        if (group == ReputationGroupId.None || other == ReputationGroupId.None)
        {
            return;
        }
        Reputation.GetFeelingsTowards(group, other, ref feelings);
    }

    public static void GetGroupName(ReputationGroupId group, ref StringId name)
    {
        name = Reputation.GetName(group);
    }

    public static void GetShortGroupName(ReputationGroupId group, ref StringId name)
    {
        name = Reputation.GetShortName(group);
    }

    public static void GetGroupFeelingsTowards(int vibe, ReputationGroupId group, ref float feelings)
    {
        Reputation.Vibe.GetGroupFeelingsTowards(vibe, group, ref feelings);
    }

    public static void GetReputation(ref int vibe, string? nickname)
    {
        IdString id = new(nickname);
        vibe = SolarReputations.Find(id);
    }

    public static void EnumerateGroups(Reputations.Enumerator enumerator)
    {
        GroupEnumerator callback = new(enumerator);
        Reputation.Enumerate(callback);
    }

    public static void SendReputation(int vibe, ClientId client)
    {
        if (GameApi.SinglePlayer())
        {
            SetReputationPacket packet = new();
            packet.Vibe = vibe;
            packet.Relations = new ReputationRelation[Reputation.GroupCount()];

            Reputation.Relation[] relations = new Reputation.Relation[packet.Relations.Length];
            string? name = null;
            Reputation.Vibe.Get(packet.Vibe, ref packet.Affiliation, ref packet.Rank, ref packet.RelationCount,
                relations, packet.FirstName, packet.SecondName, ref name);
            for (int relationIndex = 0; relationIndex < relations.Length; relationIndex++)
            {
                packet.Relations[relationIndex].Group = relations[relationIndex].Group;
                packet.Relations[relationIndex].Feeling = relations[relationIndex].Feelings;
            }
            packet.Name = name ?? "";

            for (PlayerData? player = ServerModule.Current.Players.NextActivePlayer(null); player != null; player = ServerModule.Current.Players.NextActivePlayer(player))
            {
                ServerModule.Current.Client.SendSetReputation(player.GetClientId(), packet);
            }
        }
        else if (ServerModule.Current.Players.IsLoggedIn(client))
        {
            SetReputationPacket packet = new();
            packet.Vibe = vibe;
            packet.Affiliation = ReputationGroupId.None;
            packet.Rank = 0;
            int playerReputationId = ServerModule.Current.Players[client].ReputationId;
            Reputation.Vibe.AttitudeTowards(packet.Vibe, playerReputationId, ref packet.Attitude);
            ServerModule.Current.Client.SendSetReputation(client, packet);
        }
    }
}
