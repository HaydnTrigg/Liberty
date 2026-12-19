using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Liberty.Files.Ini;

namespace Liberty.Game.Common;

public static class Reputation
{
    public struct Relation
    {
        public ReputationGroupId Group;
        public float Feelings;
    }

    public abstract class GroupCallback
    {
        public abstract bool Process(ReputationGroupId group);
    }

    public const float MinReputation = -1.0f;

    public const float MaxReputation = 1.0f;

    public const float NeutralReputation = 0.0f;

    public const float HostileReputation = -0.6f;

    public const float FriendlyReputation = 0.6f;

    public static SortedDictionary<ClientId, ReputationGroupId>? GetChangedAffiliationClientMap()
    {
        if (s_changedAffiliations.Count == 0)
        {
            return null;
        }
        return s_changedAffiliations;
    }

    public static void Shutdown()
    {
        s_groups.Clear();
    }

    public static void Startup(string file)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Group"))
            {
                continue;
            }

            ini.ReadValue();
            string nickname = ini.GetValueString() ?? "";

            ReputationGroupId id = ReputationGroupId.FromNickname(nickname);
            if (!s_groups.TryGetValue(id, out ReputationGroup? group))
            {
                group = new ReputationGroup();
                s_groups.Add(id, group);
            }
            group.Nickname = nickname;
            ini.ReadValue();
            group.Name = (StringId)FloatToInt(ini.GetValueFloat(0));
            ini.ReadValue();
            group.InfoCard = ini.IsValue("ids_info") ? (StringId)FloatToInt(ini.GetValueFloat(0)) : StringId.None;
            ini.ReadValue();
            group.ShortName = ini.IsValue("ids_short_name") ? (StringId)FloatToInt(ini.GetValueFloat(0)) : StringId.None;
        }
    }

    public static void Save(ISave save)
    {
        foreach (ReputationGroup group in s_groups.Values)
        {
            save.WriteHeader("Group");
            save.WriteString("nickname", group.Nickname);
            foreach ((ReputationGroupId otherId, float feeling) in group.Feelings)
            {
                string feelingText = Numbers.FormatG(feeling);
                save.WriteString("rep", feelingText + ", " + (s_groups.TryGetValue(otherId, out ReputationGroup? other) ? other.Nickname : ""));
            }
        }
    }

    public static void LoadFeelings(IniFileReader ini)
    {
        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("Group"))
            {
                continue;
            }

            ini.ReadValue();
            string nickname = ini.GetValueString() ?? "";

            if (!s_groups.TryGetValue(ReputationGroupId.FromNickname(nickname), out ReputationGroup? group))
            {
                continue;
            }

            int count = 0;
            while (ini.ReadValue())
            {
                if (ini.IsValue("rep"))
                {
                    count++;
                    string other = ini.GetValueString(1) ?? "";
                    float feelings = (float)ini.GetValueNumber(0);
                    ReputationGroupId id = ReputationGroupId.FromNickname(other);
                    group.Feelings.TryAdd(id, feelings);
                }
            }

            if (count == 0)
            {
                Log.Error($"FACTION: save game has corrupted reputation data for group {group.Nickname}, please re-create the savegame");
            }
        }
    }

    public static void FreeFeelings()
    {
        foreach (ReputationGroup group in s_groups.Values)
        {
            group.Feelings.Clear();
        }
    }

    public static ReputationGroupId GetId(string nickname)
    {
        if (nickname.Length != 0)
        {
            ReputationGroupId id = ReputationGroupId.FromNickname(nickname);
            if (s_groups.ContainsKey(id))
            {
                return id;
            }
        }
        return ReputationGroupId.None;
    }

    public static void GetNickname(ref string nickname, ReputationGroupId id)
    {
        if (s_groups.TryGetValue(id, out ReputationGroup? group))
        {
            nickname = group.Nickname;
        }
    }

    public static StringId GetName(ReputationGroupId id)
    {
        return s_groups.TryGetValue(id, out ReputationGroup? group) ? group.Name : StringId.None;
    }

    public static StringId GetShortName(ReputationGroupId id)
    {
        return s_groups.TryGetValue(id, out ReputationGroup? group) ? group.ShortName : StringId.None;
    }

    public static StringId GetInfoCard(ReputationGroupId id)
    {
        return s_groups.TryGetValue(id, out ReputationGroup? group) ? group.InfoCard : StringId.None;
    }

    public static uint GroupCount()
    {
        return (uint)s_groups.Count;
    }

    public static void Enumerate(Reputation.GroupCallback callback)
    {
        foreach (ReputationGroupId id in s_groups.Keys)
        {
            if (!callback.Process(id))
            {
                break;
            }
        }
    }

    public static bool GetFeelingsTowards(ReputationGroupId from, ReputationGroupId towards, ref float feelings)
    {
        if (from == ReputationGroupId.None || towards == ReputationGroupId.None)
        {
            feelings = 0.0f;
            return true;
        }

        if (!s_groups.TryGetValue(from, out ReputationGroup? group))
        {
            return false;
        }
        if (!s_groups.ContainsKey(towards))
        {
            return false;
        }
        feelings = 0.0f;
        GetGroupFeelings(group, from, towards, ref feelings);
        return true;
    }

    public static bool IsStoryFaction(ReputationGroupId group)
    {
        if (s_storyFactions.Count == 0)
        {
            foreach (string name in s_storyFactionNames)
            {
                s_storyFactions.Add(ReputationGroupId.FromNickname(name));
            }
        }
        return s_storyFactions.Contains(group);
    }

    public static void BeginStaticVibes()
    {
        s_staticVibesLoading = true;
        s_staticVibes.EnsureCapacity(4096);
    }

    public static void EndStaticVibes()
    {
        s_staticVibesLoading = false;
        s_staticVibes.Sort((first, second) => first.Id.CompareTo(second.Id));
    }

    public static void FreeStaticVibes()
    {
        s_staticVibes.Clear();
    }

    public static void FreeDynamicVibes()
    {
        Reputation.Vibe.FreeDynamic();
    }

    public static SortedDictionary<ReputationGroupId, float>? GroupFeelings(ReputationGroupId group)
    {
        return s_groups.TryGetValue(group, out ReputationGroup? found) ? found.Feelings : null;
    }

    internal class ReputationGroup
    {
        public string Nickname = "";
        public StringId Name = StringId.None;
        public StringId InfoCard = StringId.None;
        public StringId ShortName = StringId.None;
        public SortedDictionary<ReputationGroupId, float> Feelings = [];
    }

    internal class Adjustment
    {
        public int Vibe;
        public float Offset;
    }

    internal class StaticVibe
    {
        public int Id;
        public VibeInfo Vibe = new();
    }

    internal const double AttitudeScale = 100.0;

    internal const double AttitudeHalfStep = 0.005;

    internal const double AttitudeEpsilon = 1e-8;

    internal const float KeepAffiliationFeelings = 0.65f;

    internal const float NewAffiliationFeelings = 0.9f;

    internal static readonly string[] s_storyFactionNames =
    {
        "fc_ln_grp", "fc_kn_grp", "fc_rn_grp", "fc_n_grp", "fc_or_grp", "fc_f_grp", "fc_q_grp", "fc_ouk_grp", "fc_uk_grp",
    };

    internal static SortedDictionary<ReputationGroupId, Reputation.ReputationGroup> s_groups = [];

    internal static List<ReputationGroupId> s_storyFactions = [];

    internal static SortedDictionary<ClientId, ReputationGroupId> s_changedAffiliations = [];

    internal static Dictionary<int, VibeInfo> s_dynamicVibes = [];

    internal static List<Reputation.StaticVibe> s_staticVibes = [];

    internal static bool s_staticVibesLoading = false;

    internal static float ClampFeelings(float feelings)
    {
        float low = feelings < Reputation.MaxReputation ? feelings : Reputation.MaxReputation;
        return Reputation.MinReputation < low ? low : Reputation.MinReputation;
    }

    internal static float RoundAttitude(float attitude)
    {
        if (attitude < -Reputation.AttitudeEpsilon)
        {
            return (float)(DoubleToInt((attitude - Reputation.AttitudeHalfStep) * Reputation.AttitudeScale) / Reputation.AttitudeScale -
                Reputation.AttitudeEpsilon);
        }
        if (attitude > Reputation.AttitudeEpsilon)
        {
            return (float)(DoubleToInt((attitude + Reputation.AttitudeHalfStep) * Reputation.AttitudeScale) / Reputation.AttitudeScale +
                Reputation.AttitudeEpsilon);
        }
        return 0.0f;
    }

    internal static void GetGroupFeelings(Reputation.ReputationGroup? group, ReputationGroupId id, ReputationGroupId other, ref float feelings)
    {
        if (group == null || other == ReputationGroupId.None)
        {
            feelings = 0.0f;
        }
        else if (id == other)
        {
            feelings = 1.0f;
        }
        else
        {
            if (group.Feelings.TryGetValue(other, out float found))
            {
                feelings = found;
            }
        }
    }

    internal static VibeInfo? FindStaticVibe(int id)
    {
        if (Reputation.s_staticVibesLoading)
        {
            foreach (Reputation.StaticVibe entry in Reputation.s_staticVibes)
            {
                if (entry.Id == id)
                {
                    return entry.Vibe;
                }
            }
            return null;
        }

        int low = 0;
        int high = Reputation.s_staticVibes.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (Reputation.s_staticVibes[middle].Id < id)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return low < Reputation.s_staticVibes.Count && Reputation.s_staticVibes[low].Id == id ? Reputation.s_staticVibes[low].Vibe : null;
    }

    internal static VibeInfo? GetVibe(int id)
    {
        return Reputation.s_dynamicVibes.TryGetValue(id, out VibeInfo? vibe) ? vibe : Reputation.FindStaticVibe(id);
    }

    internal static float Attitude(VibeInfo from, VibeInfo towards, int towardsId)
    {
        if (!GameMode.IsSinglePlayer() && !GameMode.IsMultiplayerServer())
        {
            return from.PlayerAttitude;
        }

        float feelings = 0.0f;
        Reputation.GetGroupFeelings(from.Group, from.Affiliation, towards.Affiliation, ref feelings);

        float attitude = towards.IsPlayer() ? 0.0f : feelings;
        attitude += towards.FeelingsTowards(from.Affiliation);
        foreach (Reputation.Adjustment adjustment in from.Adjustments)
        {
            if (adjustment.Vibe == towardsId)
            {
                attitude += adjustment.Offset;
                break;
            }
        }
        return attitude;
    }

    internal static bool GetAttitude(int from, int towards, ref float attitude, out VibeInfo? fromVibe, out VibeInfo? towardsVibe)
    {
        attitude = Reputation.NeutralReputation;
        towardsVibe = null;

        fromVibe = Reputation.GetVibe(from);
        if (fromVibe == null)
        {
            return false;
        }
        towardsVibe = Reputation.GetVibe(towards);
        if (towardsVibe == null)
        {
            return false;
        }

        attitude = Reputation.RoundAttitude(Reputation.ClampFeelings(Reputation.Attitude(fromVibe, towardsVibe, towards)));
        return true;
    }

    internal static float GroupFeelingsTowards(int id, ReputationGroupId group)
    {
        float feelings = Reputation.NeutralReputation;
        Reputation.Vibe.GetGroupFeelingsTowards(id, group, ref feelings);
        return feelings;
    }

    internal class VibeInfo
    {
        public void SetName(string text)
        {
            Name = text;
        }

        public bool IsPlayer()
        {
            return Client != ClientId.None;
        }

        public float FeelingsTowards(ReputationGroupId towards)
        {
            if (towards != ReputationGroupId.None)
            {
                foreach ((ReputationGroupId group, float feelings) in Relations)
                {
                    if (group == towards)
                    {
                        return feelings;
                    }
                }
            }
            return 0.0f;
        }

        public void SetRelation(ReputationGroupId towards, float feelings)
        {
            int index = Relations.FindIndex(relation => relation.group == towards);
            if (index >= 0)
            {
                Relations[index] = (towards, feelings);
                return;
            }
            Relations.Add((towards, feelings));
        }

        public void RemoveAdjustments(int vibe)
        {
            for (int index = Adjustments.Count - 1; index >= 0; index--)
            {
                if (Adjustments[index].Vibe == vibe)
                {
                    Adjustments.RemoveAt(index);
                }
            }
        }

        public Reputation.Adjustment? FindAdjustment(int vibe)
        {
            foreach (Reputation.Adjustment adjustment in Adjustments)
            {
                if (adjustment.Vibe == vibe)
                {
                    return adjustment;
                }
            }
            return null;
        }

        public const int NameLength = 23;

        public ReputationGroupId Affiliation = ReputationGroupId.None;

        public float PlayerAttitude = 0.0f;

        public ClientId Client;

        public Reputation.ReputationGroup? Group;

        public FormattedText FirstName = new();
        public FormattedText SecondName = new();
        public StringId InfoCard = StringId.None;
        public string Name { get; set => field = value is { Length: > NameLength } ? value[..NameLength] : value; } = "";
        public uint Rank = 0;

        public List<(ReputationGroupId group, float feelings)> Relations = [];

        public List<Reputation.Adjustment> Adjustments = [];

        public void CopyFrom(VibeInfo other)
        {
            Affiliation = other.Affiliation;
            Group = other.Group;
            Client = other.Client;
            foreach (Reputation.Adjustment adjustment in other.Adjustments)
            {
                Adjustments.Insert(0, new Reputation.Adjustment { Vibe = adjustment.Vibe, Offset = adjustment.Offset });
            }
            Rank = other.Rank;
            if (!ReferenceEquals(Relations, other.Relations))
            {
                Relations.Clear();
                Relations.AddRange(other.Relations);
            }
            FirstName.CopyFrom(other.FirstName);
            SecondName.CopyFrom(other.SecondName);
            PlayerAttitude = other.PlayerAttitude;
            InfoCard = other.InfoCard;
            Name = other.Name;
        }

        public void UpdateAffiliation()
        {
            if (Client == ClientId.None)
            {
                return;
            }

            ReputationGroupId bestGroup = ReputationGroupId.None;
            float best = Reputation.NewAffiliationFeelings;
            foreach ((ReputationGroupId group, float feelings) in Relations)
            {
                if (group == Affiliation && feelings > Reputation.KeepAffiliationFeelings)
                {
                    return;
                }
                if (feelings > best && !Reputation.IsStoryFaction(group))
                {
                    bestGroup = group;
                    best = feelings;
                }
            }

            if (bestGroup != Affiliation)
            {
                ReputationGroupId old = Affiliation;
                Affiliation = bestGroup;
                if (!GameMode.IsSinglePlayer())
                {
                    Reputation.s_changedAffiliations[Client] = old;
                }
                Group = null;
            }
        }
    }

    public static class Vibe
    {
        public static void FreeDynamic()
        {
            foreach (int id in s_dynamicVibes.Keys)
            {
                foreach (StaticVibe staticVibe in s_staticVibes)
                {
                    staticVibe.Vibe.RemoveAdjustments(id);
                }
            }
            s_dynamicVibes.Clear();
        }

        public static bool Verify(int id)
        {
            return GetVibe(id) != null;
        }

        public static bool Alloc(int id)
        {
            if (id == -1)
            {
                return false;
            }

            if (s_staticVibesLoading)
            {
                VibeInfo? vibe = FindStaticVibe(id);
                if (vibe != null)
                {
                    vibe.CopyFrom(new VibeInfo());
                }
                else
                {
                    s_staticVibes.Add(new StaticVibe { Id = id });
                }
            }
            else
            {
                if (s_dynamicVibes.TryGetValue(id, out VibeInfo? vibe))
                {
                    vibe.CopyFrom(new VibeInfo());
                }
                else
                {
                    s_dynamicVibes.Add(id, new VibeInfo());
                }
            }
            return true;
        }

        public static void EnsureExists(int id)
        {
            if (GetVibe(id) == null)
            {
                Alloc(id);
            }
        }

        public static void Free(int id)
        {
            if (!s_dynamicVibes.Remove(id))
            {
                return;
            }
            foreach (VibeInfo vibe in s_dynamicVibes.Values)
            {
                vibe.RemoveAdjustments(id);
            }
            foreach (StaticVibe staticVibe in s_staticVibes)
            {
                staticVibe.Vibe.RemoveAdjustments(id);
            }
        }

        public static void Get(int id, ref ReputationGroupId affiliation, ref uint rank, ref byte count, Span<Reputation.Relation> relations, FormattedText firstName, FormattedText secondName, ref string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }

            affiliation = vibe.Affiliation;
            rank = vibe.Rank;
            count = 0;
            foreach ((ReputationGroupId group, float feelings) in vibe.Relations)
            {
                relations[count].Group = group;
                relations[count].Feelings = feelings;
                count++;
            }
            firstName.CopyFrom(vibe.FirstName);
            secondName.CopyFrom(vibe.SecondName);
            name = vibe.Name;
        }

        public static void Set(int id, ReputationGroupId affiliation, uint rank, byte count, ReadOnlySpan<Reputation.Relation> relations, FormattedText firstName, FormattedText secondName, string name)
        {
            if (id == -1)
            {
                return;
            }
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }

            vibe.Affiliation = affiliation;
            if (vibe.Client == ClientId.None)
            {
                vibe.Group = s_groups.GetValueOrDefault(affiliation);
            }
            vibe.Rank = rank;

            vibe.Relations.Clear();
            vibe.Relations.EnsureCapacity(count);
            for (byte relationIndex = 0; relationIndex < count; relationIndex++)
            {
                if (s_groups.ContainsKey(relations[relationIndex].Group))
                {
                    vibe.Relations.Add((relations[relationIndex].Group, relations[relationIndex].Feelings));
                }
            }
            vibe.FirstName.CopyFrom(firstName);
            vibe.SecondName.CopyFrom(secondName);
            vibe.SetName(name);
            vibe.UpdateAffiliation();
        }

        public static void SetClientId(int id, ClientId client)
        {
            if (!s_dynamicVibes.TryGetValue(id, out VibeInfo? dynamic))
            {
                return;
            }
            dynamic.Client = client;
        }

        public static ClientId GetClientId(int id)
        {
            return s_dynamicVibes.TryGetValue(id, out VibeInfo? vibe) ? vibe.Client : ClientId.None;
        }

        public static uint Count()
        {
            return (uint)(s_staticVibes.Count + s_dynamicVibes.Count);
        }

        public static bool GetGroupFeelingsTowards(int id, ReputationGroupId group, ref float feelings)
        {
            feelings = NeutralReputation;

            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }
            if (!GetFeelingsTowards(group, vibe.Affiliation, ref feelings))
            {
                return false;
            }
            if (vibe.IsPlayer())
            {
                feelings = 0.0f;
            }
            feelings = ClampFeelings(feelings + vibe.FeelingsTowards(group));
            return true;
        }

        public static bool SetRank(int id, uint rank)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }
            vibe.Rank = rank;
            return true;
        }

        public static bool GetRank(int id, ref uint rank)
        {
            rank = 0;
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }
            rank = vibe.Rank;
            return true;
        }

        public static bool GetName(int id, FormattedText firstName, FormattedText secondName, [NotNullIfNotNull(nameof(name))] ref string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }
            firstName.CopyFrom(vibe.FirstName);
            secondName.CopyFrom(vibe.SecondName);
            name = vibe.Name;
            return true;
        }

        public static void SetName(int id, FormattedText firstName, FormattedText secondName, string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            vibe.FirstName.CopyFrom(firstName);
            vibe.SecondName.CopyFrom(secondName);
            if (name != null)
            {
                vibe.SetName(name);
            }
            else
            {
                vibe.Name = "";
            }
        }

        public static void GetInfocard(int id, ref StringId infoCard)
        {
            infoCard = StringId.None;
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            infoCard = vibe.InfoCard;
        }

        public static void SetInfocard(int id, StringId infoCard)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            vibe.InfoCard = infoCard;
        }

        public static bool SetAffiliation(int id, ReputationGroupId affiliation, bool notify)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }
            if (!s_groups.TryGetValue(affiliation, out ReputationGroup? affiliationGroup))
            {
                return false;
            }

            if (vibe.Affiliation != affiliation)
            {
                ReputationGroupId old = vibe.Affiliation;
                vibe.Affiliation = affiliation;
                if (GameMode.IsSinglePlayer() || !notify)
                {
                    vibe.Group = affiliationGroup;
                }
                else
                {
                    s_changedAffiliations[vibe.Client] = old;
                    vibe.Group = null;
                }
            }
            return true;
        }

        public static bool SetGroupFeelingsTowards(int id, ReputationGroupId group, float feelings)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }

            bool result = false;
            float groupFeelings = 0.0f;
            if (GetFeelingsTowards(group, vibe.Affiliation, ref groupFeelings))
            {
                result = true;
                feelings -= vibe.IsPlayer() ? 0.0f : groupFeelings;
                if (s_groups.ContainsKey(group))
                {
                    vibe.SetRelation(group, ClampFeelings(feelings));
                }
            }

            if (vibe.IsPlayer())
            {
                ReputationGroupId affiliation = vibe.Affiliation;
                if (affiliation != ReputationGroupId.None)
                {
                    if (!(vibe.FeelingsTowards(affiliation) <= KeepAffiliationFeelings))
                    {
                        return result;
                    }
                    vibe.Affiliation = ReputationGroupId.None;
                }
                vibe.UpdateAffiliation();
            }
            return result;
        }

        public static bool GetAffiliation(int id, ref ReputationGroupId affiliation, bool notPlayer)
        {
            affiliation = ReputationGroupId.None;
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return false;
            }
            if (!notPlayer || !vibe.IsPlayer())
            {
                affiliation = vibe.Affiliation;
            }
            return true;
        }

        public static bool AttitudeTowards(int from, int towards, ref float attitude)
        {
            return Reputation.GetAttitude(from, towards, ref attitude, out _, out _);
        }

        public static bool AttitudeTowardsSymmetrical(int from, int towards, ref float attitude, ref float back)
        {
            bool result = Reputation.GetAttitude(from, towards, ref attitude, out VibeInfo? fromVibe, out VibeInfo? towardsVibe);
            if (fromVibe != null && towardsVibe != null)
            {
                back = RoundAttitude(ClampFeelings(Attitude(towardsVibe, fromVibe, from)));
            }
            return result;
        }

        public static void SetAttitudeTowardsPlayer(int id, float attitude)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            vibe.PlayerAttitude = attitude;
        }

        public static bool AdjustAttitude(int from, int towards, float attitude)
        {
            VibeInfo? vibe = GetVibe(from);
            if (vibe == null)
            {
                return false;
            }
            if (GetVibe(towards) == null)
            {
                return false;
            }

            Adjustment? adjustment = vibe.FindAdjustment(towards);
            if (adjustment == null)
            {
                adjustment = new Adjustment { Vibe = towards, Offset = 0.0f };
                vibe.Adjustments.Insert(0, adjustment);
            }

            ReputationGroupId affiliation = default;
            GetAffiliation(from, ref affiliation, false);
            adjustment.Offset = attitude - GroupFeelingsTowards(towards, affiliation);
            return true;
        }
    }
}
