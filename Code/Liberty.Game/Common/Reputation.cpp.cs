using System.Collections.Generic;

namespace Liberty.Game.Common;
using static Liberty.Game.Common.Reputation_cpp;

public static partial class Reputation
{
    public static SortedDictionary<uint, uint>? GetChangedAffiliationClientMap()
    {
        if (ChangedAffiliations.Count == 0)
        {
            return null;
        }
        return ChangedAffiliations;
    }

    public static void Shutdown()
    {
        Groups.Clear();
    }

    public static void Startup(string? file)
    {
        INI_Reader ini = new INI_Reader();
        if (!ini.open(file))
        {
            return;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Group"))
            {
                continue;
            }

            ini.read_value();
            string nickname = ini.get_value_string() ?? "";

            uint id = MakeId(nickname);
            if (!Groups.TryGetValue(id, out RepGroup? group))
            {
                group = new RepGroup();
                Groups.Add(id, group);
            }
            group.nickname = nickname;
            ini.read_value();
            group.name = (uint)FloatToInt(ini.get_value_float(0));
            ini.read_value();
            group.infoCard = ini.is_value("ids_info") ? (uint)FloatToInt(ini.get_value_float(0)) : 0;
            ini.read_value();
            group.shortName = ini.is_value("ids_short_name") ? (uint)FloatToInt(ini.get_value_float(0)) : 0;
        }
    }

    public static void Save(ISave? save)
    {
        foreach (RepGroup group in Groups.Values)
        {
            save.write_header("Group");
            save.write_string("nickname", group.nickname);
            foreach ((uint otherID, float feeling) in group.feelings)
            {
                string feelingText = global::Liberty.Files.Ini.CNumbers.FormatG(feeling);
                save.write_string("rep", feelingText + ", " + (Groups.TryGetValue(otherID, out RepGroup? other) ? other.nickname : ""));
            }
        }
    }

    public static void LoadFeelings(INI_Reader ini)
    {
        while (ini.read_header())
        {
            if (!ini.is_header("Group"))
            {
                continue;
            }

            ini.read_value();
            string nickname = ini.get_value_string() ?? "";

            if (!Groups.TryGetValue(MakeId(nickname), out RepGroup? group))
            {
                continue;
            }

            int count = 0;
            while (ini.read_value())
            {
                if (ini.is_value("rep"))
                {
                    count++;
                    string other = ini.get_value_string(1) ?? "";
                    float feelings = (float)ini.value_num(0);
                    uint id = MakeId(other);
                    group.feelings.TryAdd(id, feelings);
                }
            }

            if (count == 0)
            {
                COMMON_ERROR("Common/Reputation.cpp", 508, $"FACTION: save game has corrupted reputation data for group {group.nickname}, please re-create the savegame");
            }
        }
    }

    public static void FreeFeelings()
    {
        foreach (RepGroup group in Groups.Values)
        {
            group.feelings.Clear();
        }
    }

    public static uint get_id(string nickname)
    {
        if (nickname.Length != 0)
        {
            uint id = MakeId(nickname);
            if (Groups.ContainsKey(id))
            {
                return id;
            }
        }
        return unchecked((uint)(-1));
    }

    public static void get_nickname(ref string nickname, uint id)
    {
        if (Groups.TryGetValue(id, out RepGroup? group))
        {
            nickname = group.nickname;
        }
    }

    public static uint get_name(uint id)
    {
        return Groups.TryGetValue(id, out RepGroup? group) ? group.name : 0;
    }

    public static uint get_short_name(uint id)
    {
        return Groups.TryGetValue(id, out RepGroup? group) ? group.shortName : 0;
    }

    public static uint get_info_card(uint id)
    {
        return Groups.TryGetValue(id, out RepGroup? group) ? group.infoCard : 0;
    }

    public static uint group_count()
    {
        return (uint)Groups.Count;
    }

    public static void enumerate(Reputation.RepGroupCB? callback)
    {
        foreach (uint id in Groups.Keys)
        {
            if (!callback.process(id))
            {
                break;
            }
        }
    }

    public static int get_feelings_towards(uint from, uint to, ref float feelings)
    {
        if (from == unchecked((uint)(-1)) || to == unchecked((uint)(-1)))
        {
            feelings = 0.0f;
            return 0;
        }

        if (!Groups.TryGetValue(from, out RepGroup? group))
        {
            return -1;
        }
        if (!Groups.ContainsKey(to))
        {
            return -2;
        }
        feelings = 0.0f;
        GetGroupFeelings(group, from, to, ref feelings);
        return 0;
    }

    public static bool IsStoryFaction(uint group)
    {
        if (StoryFactions.Count == 0)
        {
            foreach (string name in STORY_FACTION_NAMES)
            {
                StoryFactions.Add(MakeId(name));
            }
        }
        return StoryFactions.Contains(group);
    }

    public static void BeginStaticVibes()
    {
        StaticVibesLoading = true;
        StaticVibes.EnsureCapacity(4096);
    }

    public static void EndStaticVibes()
    {
        StaticVibesLoading = false;
        StaticVibes.Sort((a, b) => a.id.CompareTo(b.id));
    }

    public static void FreeStaticVibes()
    {
        StaticVibes.Clear();
    }
}

public static partial class Reputation
{
    public static partial class Vibe
    {
        public static void FreeDynamic()
        {
            foreach (int id in DynamicVibes.Keys)
            {
                foreach (StaticVibe staticVibe in StaticVibes)
                {
                    staticVibe.vibe.RemoveAdjustments(id);
                }
            }
            DynamicVibes.Clear();
        }

        public static bool Verify(int id)
        {
            return GetVibe(id) != null;
        }

        public static int Alloc(int id)
        {
            if (id == -1)
            {
                return -1;
            }

            if (StaticVibesLoading)
            {
                VibeInfo? vibe = FindStaticVibe(id);
                if (vibe != null)
                {
                    vibe.CopyFrom(new VibeInfo());
                }
                else
                {
                    StaticVibes.Add(new StaticVibe { id = id });
                }
            }
            else
            {
                if (DynamicVibes.TryGetValue(id, out VibeInfo? vibe))
                {
                    vibe.CopyFrom(new VibeInfo());
                }
                else
                {
                    DynamicVibes.Add(id, new VibeInfo());
                }
            }
            return 0;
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
            if (!DynamicVibes.Remove(id))
            {
                return;
            }
            foreach (VibeInfo vibe in DynamicVibes.Values)
            {
                vibe.RemoveAdjustments(id);
            }
            foreach (StaticVibe staticVibe in StaticVibes)
            {
                staticVibe.vibe.RemoveAdjustments(id);
            }
        }

        public static void Get(int id, ref uint affiliation, ref uint rank, ref byte count, global::System.Span<Reputation.Relation> relations, FmtStr firstName, FmtStr secondName, ref string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }

            affiliation = (uint)vibe.affiliation;
            rank = vibe.rank;
            count = 0;
            foreach ((uint group, float feelings) in vibe.relations)
            {
                relations[count].group = group;
                relations[count].feelings = feelings;
                count++;
            }
            firstName.CopyFrom(vibe.firstName);
            secondName.CopyFrom(vibe.secondName);
            name = vibe.name;
        }

        public static void Set(int id, uint affiliation, uint rank, byte count, global::System.ReadOnlySpan<Reputation.Relation> relations, FmtStr firstName, FmtStr secondName, string? name)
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

            vibe.affiliation = (int)affiliation;
            if (vibe.client == 0)
            {
                vibe.group = Groups.GetValueOrDefault(affiliation);
            }
            vibe.rank = rank;

            vibe.relations.Clear();
            vibe.relations.EnsureCapacity(count);
            for (byte i = 0; i < count; i++)
            {
                if (Groups.ContainsKey(relations[i].group))
                {
                    vibe.relations.Add((relations[i].group, relations[i].feelings));
                }
            }
            vibe.firstName.CopyFrom(firstName);
            vibe.secondName.CopyFrom(secondName);
            vibe.SetName(name);
            vibe.UpdateAffiliation();
        }

        public static void SetClientID(int id, uint client)
        {
            if (!DynamicVibes.TryGetValue(id, out VibeInfo? dynamic))
            {
                return;
            }
            dynamic.client = client;
        }

        public static uint GetClientID(int id)
        {
            return DynamicVibes.TryGetValue(id, out VibeInfo? vibe) ? vibe.client : 0;
        }

        public static uint Count()
        {
            return (uint)(StaticVibes.Count + DynamicVibes.Count);
        }

        public static int GetGroupFeelingsTowards(int id, uint group, ref float feelings)
        {
            feelings = NEUTRAL_REPUTATION;

            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            if (get_feelings_towards(group, (uint)vibe.affiliation, ref feelings) != 0)
            {
                return -3;
            }
            if (vibe.IsPlayer())
            {
                feelings = 0.0f;
            }
            feelings = ClampFeelings(feelings + vibe.FeelingsTowards(group));
            return 0;
        }

        public static int SetRank(int id, uint rank)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            vibe.rank = rank;
            return 0;
        }

        public static int GetRank(int id, ref uint rank)
        {
            rank = 0;
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            rank = vibe.rank;
            return 0;
        }

        public static int GetName(int id, FmtStr firstName, FmtStr secondName, ref string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            firstName.CopyFrom(vibe.firstName);
            secondName.CopyFrom(vibe.secondName);
            name = vibe.name;
            return 0;
        }

        public static void SetName(int id, FmtStr firstName, FmtStr secondName, string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            vibe.firstName.CopyFrom(firstName);
            vibe.secondName.CopyFrom(secondName);
            if (name != null)
            {
                vibe.SetName(name);
            }
            else
            {
                vibe.name = "";
            }
        }

        public static void GetInfocard(int id, ref uint infoCard)
        {
            infoCard = 0;
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            infoCard = vibe.infoCard;
        }

        public static void SetInfocard(int id, uint infoCard)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return;
            }
            vibe.infoCard = infoCard;
        }

        public static int SetAffiliation(int id, uint affiliation, bool notify)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            if (!Groups.TryGetValue(affiliation, out RepGroup? affiliationGroup))
            {
                return -3;
            }

            if ((uint)vibe.affiliation != affiliation)
            {
                int old = vibe.affiliation;
                vibe.affiliation = (int)affiliation;
                if (SinglePlayer() || !notify)
                {
                    vibe.group = affiliationGroup;
                }
                else
                {
                    ChangedAffiliations[vibe.client] = (uint)old;
                    vibe.group = null;
                }
            }
            return 0;
        }

        public static int SetGroupFeelingsTowards(int id, uint group, float feelings)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }

            int result = -3;
            float groupFeelings = 0.0f;
            if (get_feelings_towards(group, (uint)vibe.affiliation, ref groupFeelings) == 0)
            {
                result = 0;
                feelings -= vibe.IsPlayer() ? 0.0f : groupFeelings;
                if (Groups.ContainsKey(group))
                {
                    vibe.SetRelation(group, ClampFeelings(feelings));
                }
            }

            if (vibe.IsPlayer())
            {
                uint affiliation = (uint)vibe.affiliation;
                if (affiliation != unchecked((uint)(-1)))
                {
                    if (!(vibe.FeelingsTowards(affiliation) <= AFFILIATION_KEEP))
                    {
                        return result;
                    }
                    vibe.affiliation = -1;
                }
                vibe.UpdateAffiliation();
            }
            return result;
        }

        public static int GetAffiliation(int id, ref uint affiliation, bool notPlayer)
        {
            affiliation = unchecked((uint)(-1));
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            if (!notPlayer || !vibe.IsPlayer())
            {
                affiliation = (uint)vibe.affiliation;
            }
            return 0;
        }

        public static int AttitudeTowards(int from, int to, ref float attitude)
        {
            return Reputation_cpp.AttitudeTowards(from, to, ref attitude, out _, out _);
        }

        public static int AttitudeTowardsSymmetrical(int from, int to, ref float attitude, ref float back)
        {
            int result = Reputation_cpp.AttitudeTowards(from, to, ref attitude, out VibeInfo? a, out VibeInfo? b);
            if (result == 0)
            {
                back = RoundAttitude(ClampFeelings(Attitude(b!, a!, from)));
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
            vibe.playerAttitude = attitude;
        }

        public static int AdjustAttitude(int from, int to, float attitude)
        {
            VibeInfo? vibe = GetVibe(from);
            if (vibe == null)
            {
                return -2;
            }
            if (GetVibe(to) == null)
            {
                return -3;
            }

            Adjustment? adjustment = vibe.FindAdjustment(to);
            if (adjustment == null)
            {
                adjustment = new Adjustment { vibe = to, offset = 0.0f };
                vibe.adjustments.Insert(0, adjustment);
            }

            uint affiliation = 0;
            GetAffiliation(from, ref affiliation, false);
            adjustment.offset = attitude - GroupFeelingsTowards(to, affiliation);
            return 0;
        }
    }
}

public static partial class Globals
{
    public static SortedDictionary<uint, float>? CensusGroupFeelings(uint group)
    {
        return Groups.TryGetValue(group, out RepGroup? repGroup) ? repGroup.feelings : null;
    }
}

internal static partial class Reputation_cpp
{
    public partial class RepGroup
    {
        public string nickname = "";
        public uint name = 0;
        public uint infoCard = 0;
        public uint shortName = 0;
        public SortedDictionary<uint, float> feelings = [];
    }

    public partial class Adjustment
    {
        public int vibe;
        public float offset;
    }

    public partial class VibeInfo
    {
        public void SetName(string? text)
        {
            name = text;
        }

        public bool IsPlayer()
        {
            return client != 0;
        }

        public float FeelingsTowards(uint towards)
        {
            if (towards != unchecked((uint)(-1)))
            {
                foreach ((uint group, float feelings) in relations)
                {
                    if (group == towards)
                    {
                        return feelings;
                    }
                }
            }
            return 0.0f;
        }

        public void SetRelation(uint towards, float feelings)
        {
            int index = relations.FindIndex(relation => relation.group == towards);
            if (index >= 0)
            {
                relations[index] = (towards, feelings);
                return;
            }
            relations.Add((towards, feelings));
        }

        public void RemoveAdjustments(int vibe)
        {
            adjustments.RemoveAll(adjustment => adjustment.vibe == vibe);
        }

        public Adjustment? FindAdjustment(int vibe)
        {
            foreach (Adjustment adjustment in adjustments)
            {
                if (adjustment.vibe == vibe)
                {
                    return adjustment;
                }
            }
            return null;
        }

        public const int NAME_LENGTH = 23;
        public int affiliation = -1;
        public float playerAttitude = 0.0f;
        public uint client = 0;
        public RepGroup? group;
        public FmtStr firstName = new();
        public FmtStr secondName = new();
        public uint infoCard = 0;
        public string name { get; set => field = value is { Length: > NAME_LENGTH } ? value[..NAME_LENGTH] : value; } = "";
        public uint rank = 0;
        public List<(uint group, float feelings)> relations = [];
        public List<Adjustment> adjustments = [];

        public void CopyFrom(VibeInfo other)
        {
            affiliation = other.affiliation;
            group = other.group;
            client = other.client;
            foreach (Adjustment adjustment in other.adjustments)
            {
                adjustments.Insert(0, new Adjustment { vibe = adjustment.vibe, offset = adjustment.offset });
            }
            rank = other.rank;
            if (!ReferenceEquals(relations, other.relations))
            {
                relations.Clear();
                relations.AddRange(other.relations);
            }
            firstName.CopyFrom(other.firstName);
            secondName.CopyFrom(other.secondName);
            playerAttitude = other.playerAttitude;
            infoCard = other.infoCard;
            name = other.name;
        }
    }

    public partial class StaticVibe
    {
        public int id;
        public VibeInfo vibe = new();
    }

    internal const double ATTITUDE_SCALE = 100.0;
    internal const double ATTITUDE_HALF_STEP = 0.005;
    internal const double ATTITUDE_EPSILON = 1e-8;
    internal const float AFFILIATION_KEEP = 0.65f;
    internal const float AFFILIATION_TAKE = 0.9f;
    internal static readonly string?[] STORY_FACTION_NAMES =
    {
        "fc_ln_grp", "fc_kn_grp", "fc_rn_grp", "fc_n_grp", "fc_or_grp", "fc_f_grp", "fc_q_grp", "fc_ouk_grp", "fc_uk_grp",
    };
    internal static SortedDictionary<uint, RepGroup> Groups = [];
    internal static List<uint> StoryFactions = [];
    internal static SortedDictionary<uint, uint> ChangedAffiliations = [];
    internal static Dictionary<int, VibeInfo> DynamicVibes = [];
    internal static List<StaticVibe> StaticVibes = [];
    internal static bool StaticVibesLoading = false;

    internal static float ClampFeelings(float feelings)
    {
        float low = feelings < Reputation.MAX_REPUTATION ? feelings : Reputation.MAX_REPUTATION;
        return Reputation.MIN_REPUTATION < low ? low : Reputation.MIN_REPUTATION;
    }

    internal static float RoundAttitude(float attitude)
    {
        if (attitude < -ATTITUDE_EPSILON)
        {
            return (float)(DoubleToInt((attitude - ATTITUDE_HALF_STEP) * ATTITUDE_SCALE) / ATTITUDE_SCALE -
                ATTITUDE_EPSILON);
        }
        if (attitude > ATTITUDE_EPSILON)
        {
            return (float)(DoubleToInt((attitude + ATTITUDE_HALF_STEP) * ATTITUDE_SCALE) / ATTITUDE_SCALE +
                ATTITUDE_EPSILON);
        }
        return 0.0f;
    }

    internal static void GetGroupFeelings(RepGroup? group, uint id, uint other, ref float feelings)
    {
        if (group == null || other == unchecked((uint)(-1)))
        {
            feelings = 0.0f;
        }
        else if (id == other)
        {
            feelings = 1.0f;
        }
        else
        {
            if (group.feelings.TryGetValue(other, out float found))
            {
                feelings = found;
            }
        }
    }

    internal static VibeInfo? FindStaticVibe(int id)
    {
        if (StaticVibesLoading)
        {
            foreach (StaticVibe entry in StaticVibes)
            {
                if (entry.id == id)
                {
                    return entry.vibe;
                }
            }
            return null;
        }

        int low = 0;
        int high = StaticVibes.Count;
        while (low < high)
        {
            int middle = low + (high - low) / 2;
            if (StaticVibes[middle].id < id)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }
        return low < StaticVibes.Count && StaticVibes[low].id == id ? StaticVibes[low].vibe : null;
    }

    internal static VibeInfo? GetVibe(int id)
    {
        return DynamicVibes.TryGetValue(id, out VibeInfo? vibe) ? vibe : FindStaticVibe(id);
    }

    internal static float Attitude(VibeInfo from, VibeInfo to, int toID)
    {
        if (!SinglePlayer() && !IsMPServer())
        {
            return from.playerAttitude;
        }

        float feelings = 0.0f;
        GetGroupFeelings(from.group, (uint)from.affiliation, (uint)to.affiliation, ref feelings);

        float attitude = to.IsPlayer() ? 0.0f : feelings;
        attitude += to.FeelingsTowards((uint)from.affiliation);
        foreach (Adjustment adjustment in from.adjustments)
        {
            if (adjustment.vibe == toID)
            {
                attitude += adjustment.offset;
                break;
            }
        }
        return attitude;
    }

    internal static int AttitudeTowards(int from, int to, ref float attitude, out VibeInfo? a, out VibeInfo? b)
    {
        attitude = Reputation.NEUTRAL_REPUTATION;
        b = null;

        a = GetVibe(from);
        if (a == null)
        {
            return -2;
        }
        b = GetVibe(to);
        if (b == null)
        {
            return -3;
        }

        attitude = RoundAttitude(ClampFeelings(Attitude(a, b, to)));
        return 0;
    }

    internal static float GroupFeelingsTowards(int id, uint group)
    {
        float feelings = Reputation.NEUTRAL_REPUTATION;
        Reputation.Vibe.GetGroupFeelingsTowards(id, group, ref feelings);
        return feelings;
    }

    public partial class VibeInfo
    {
        public void UpdateAffiliation()
        {
            if (client == 0)
            {
                return;
            }

            int bestGroup = -1;
            float best = AFFILIATION_TAKE;
            foreach ((uint group, float feelings) in relations)
            {
                if (group == (uint)affiliation && feelings > AFFILIATION_KEEP)
                {
                    return;
                }
                if (feelings > best && !Reputation.IsStoryFaction(group))
                {
                    bestGroup = (int)group;
                    best = feelings;
                }
            }

            if (bestGroup != affiliation)
            {
                int old = affiliation;
                affiliation = bestGroup;
                if (!SinglePlayer())
                {
                    ChangedAffiliations[client] = (uint)old;
                }
                group = null;
            }
        }
    }
}
