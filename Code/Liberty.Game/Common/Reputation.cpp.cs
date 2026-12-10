
namespace Liberty.Game.Common;
using static Liberty.Game.Common.Reputation_cpp;

public static partial class Reputation
{
    public static StdMap<uint, uint>? GetChangedAffiliationClientMap()
    {
        if (ChangedAffiliations.size() == 0)
        {
            return null;
        }
        return ChangedAffiliations;
    }

    public static void Shutdown()
    {
        Groups.clear();
    }

    public static bool Startup(string? file)
    {
        using INI_Reader ini = new INI_Reader();
        if (!ini.open(file, false))
        {
            return false;
        }

        while (ini.read_header())
        {
            if (!ini.is_header("Group"))
            {
                continue;
            }

            string nickname = "";
            ini.read_value();
            nickname = Text.Fit(ini.get_value_string() ?? "", 16 - 1);

            RepGroup group = Groups[MakeId(nickname)];
            group.nickname = nickname;
            ini.read_value();
            group.name = (uint)FloatToInt(ini.get_value_float(0));
            ini.read_value();
            group.infoCard = ini.is_value("ids_info") ? (uint)FloatToInt(ini.get_value_float(0)) : 0;
            ini.read_value();
            group.shortName = ini.is_value("ids_short_name") ? (uint)FloatToInt(ini.get_value_float(0)) : 0;
        }
        return true;
    }

    public static void Save(ISave? save)
    {
        foreach (ref var entry in Groups)
        {
            RepGroup group = entry.second;
            save.write_header("Group");
            save.write_string("nickname", group.nickname);
            foreach (ref var feeling in group.feelings)
            {
                var other = Groups.find(feeling.first);
                string buffer;
                buffer = CFormat.Sprintf("%g", (double)feeling.second);
                buffer = CRuntime.LegacyExponent(buffer);
                buffer += ", ";
                buffer += other != Groups.end() ? other.Value.second.nickname : "";
                save.write_string("rep", buffer);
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

            string nickname = "";
            ini.read_value();
            nickname = Text.Fit(ini.get_value_string() ?? "", 16 - 1);

            var it = Groups.find(MakeId(nickname));
            if (it == Groups.end())
            {
                continue;
            }
            RepGroup group = it.Value.second;

            int count = 0;
            while (ini.read_value())
            {
                if (ini.is_value("rep"))
                {
                    count++;
                    string other = "";
                    other = Text.Fit(ini.get_value_string(1) ?? "", 16 - 1);
                    float feelings = (float)ini.value_num(0);
                    uint id = MakeId(other);
                    group.feelings.insert(new StdPair<uint, float>(id, feelings));
                }
            }

            if (count == 0)
            {
                COMMON_ERROR("Common/Reputation.cpp", 508, "FACTION: save game has corrupted reputation data for group %s, please re-create the savegame",
                    group.nickname);
            }
        }
    }

    public static void FreeFeelings()
    {
        foreach (ref var entry in Groups)
        {
            entry.second.feelings.clear();
        }
    }

    public static void set(string nickname, global::System.ReadOnlySpan<Reputation.Relation> relations, uint count)
    {
        RepGroup group = Groups[MakeId(nickname)];
        group.feelings.clear();

        for (uint i = 0; i < count; i++)
        {
            group.feelings.insert(new StdPair<uint, float>(relations[(int)i].group, relations[(int)i].feelings));
        }
    }

    public static uint get_id(string nickname)
    {
        if (nickname.Length != 0)
        {
            var it = Groups.find(MakeId(nickname));
            if (it != Groups.end())
            {
                return it.Value.first;
            }
        }
        return unchecked((uint)(-1));
    }

    public static int get_nickname(ref string nickname, uint id)
    {
        var it = Groups.find(id);
        if (it == Groups.end())
        {
            return -1;
        }
        nickname = it.Value.second.nickname;
        return 0;
    }

    public static uint get_name(uint id)
    {
        var it = Groups.find(id);
        return it != Groups.end() ? it.Value.second.name : 0;
    }

    public static uint get_short_name(uint id)
    {
        var it = Groups.find(id);
        return it != Groups.end() ? it.Value.second.shortName : 0;
    }

    public static uint get_info_card(uint id)
    {
        var it = Groups.find(id);
        return it != Groups.end() ? it.Value.second.infoCard : 0;
    }

    public static uint group_count()
    {
        return (uint)Groups.size();
    }

    public static void enumerate(Reputation.RepGroupCB? callback)
    {
        foreach (ref var entry in Groups)
        {
            if (!callback.process(entry.first))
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

        var it = Groups.find(from);
        if (it == Groups.end())
        {
            return -1;
        }
        if (Groups.find(to) == Groups.end())
        {
            return -2;
        }
        feelings = 0.0f;
        GetGroupFeelings(it.Value.second, from, to, ref feelings);
        return 0;
    }

    public static int affect_relation(uint from, uint to, float change)
    {
        var it = Groups.find(from);
        if (it == Groups.end())
        {
            return -1;
        }

        StdMap<uint, float> feelings = it.Value.second.feelings;
        var feeling = feelings.find(to);
        if (feeling != feelings.end())
        {
            feeling.Value.second = ClampFeelings(feeling.Value.second + change);
            return 0;
        }
        if (Groups.find(to) == Groups.end())
        {
            return -2;
        }
        feelings.insert(new StdPair<uint, float>(to, ClampFeelings(change)));
        return 0;
    }

    public static bool IsStoryFaction(uint group)
    {
        if (StoryFactions.empty())
        {
            foreach (string name in STORY_FACTION_NAMES)
            {
                StoryFactions.push_back(MakeId(name));
            }
        }
        return Std.find(StoryFactions.begin(), StoryFactions.end(), group) != StoryFactions.end();
    }

    public static void BeginStaticVibes()
    {
        StaticVibesLoading = true;
        StaticVibes.reserve(4096);
    }

    public static void EndStaticVibes()
    {
        StaticVibesLoading = false;
        Std.sort(StaticVibes.begin(), StaticVibes.end(), (StaticVibe a, StaticVibe b) =>
        {
            return a.id < b.id;
        });
    }

    public static void FreeStaticVibes()
    {
        StaticVibes.clear();
    }
}

public static partial class Reputation
{
    public static partial class Vibe
    {
        public static void FreeDynamic()
        {
            foreach (ref var entry in DynamicVibes)
            {
                foreach (StaticVibe staticVibe in StaticVibes)
                {
                    staticVibe.vibe.RemoveAdjustments(entry.first);
                }
            }
            DynamicVibes.clear();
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
                    StaticVibes.push_back(new StaticVibe { id = id });
                }
            }
            else
            {
                DynamicVibes[id].CopyFrom(new VibeInfo());
            }
            return 0;
        }

        public static int EnsureExists(int id)
        {
            if (GetVibe(id) == null)
            {
                Alloc(id);
            }
            return 0;
        }

        public static int Free(int id)
        {
            if (DynamicVibes.erase(id) == 0)
            {
                return -2;
            }
            foreach (ref var entry in DynamicVibes)
            {
                entry.second.RemoveAdjustments(id);
            }
            foreach (StaticVibe staticVibe in StaticVibes)
            {
                staticVibe.vibe.RemoveAdjustments(id);
            }
            return 0;
        }

        public static int Get(int id, ref uint affiliation, ref uint rank, ref byte count, global::System.Span<Reputation.Relation> relations, FmtStr firstName, FmtStr secondName, ref string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }

            affiliation = (uint)vibe.affiliation;
            rank = vibe.rank;
            count = 0;
            foreach (StdPair<uint, float> relation in vibe.relations)
            {
                relations[count].group = relation.first;
                relations[count].feelings = relation.second;
                count++;
            }
            firstName.CopyFrom(vibe.firstName);
            secondName.CopyFrom(vibe.secondName);
            name = vibe.name;
            return 0;
        }

        public static int Set(int id, uint affiliation, uint rank, byte count, global::System.ReadOnlySpan<Reputation.Relation> relations, FmtStr firstName, FmtStr secondName, string? name)
        {
            if (id == -1)
            {
                return -1;
            }
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }

            vibe.affiliation = (int)affiliation;
            if (vibe.client == 0)
            {
                var it = Groups.find(affiliation);
                vibe.group = it != Groups.end() ? it.Value.second : null;
            }
            vibe.rank = rank;

            vibe.relations.clear();
            vibe.relations.reserve(count);
            for (byte i = 0; i < count; i++)
            {
                if (Groups.find(relations[i].group) != Groups.end())
                {
                    vibe.relations.push_back(new StdPair<uint, float>(relations[i].group, relations[i].feelings));
                }
            }
            vibe.firstName.CopyFrom(firstName);
            vibe.secondName.CopyFrom(secondName);
            vibe.SetName(name);
            vibe.UpdateAffiliation();
            return 0;
        }

        public static int SetClientID(int id, uint client)
        {
            var it = DynamicVibes.find(id);
            if (it == DynamicVibes.end())
            {
                return -2;
            }
            it.Value.second.client = client;
            return 0;
        }

        public static uint GetClientID(int id)
        {
            var it = DynamicVibes.find(id);
            return it != DynamicVibes.end() ? it.Value.second.client : 0;
        }

        public static uint Count()
        {
            return (uint)(StaticVibes.size() + DynamicVibes.size());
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

        public static int SetName(int id, FmtStr firstName, FmtStr secondName, string? name)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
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
            return 0;
        }

        public static int GetInfocard(int id, ref uint infoCard)
        {
            infoCard = 0;
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            infoCard = vibe.infoCard;
            return 0;
        }

        public static int SetInfocard(int id, uint infoCard)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            vibe.infoCard = infoCard;
            return 0;
        }

        public static int SetAffiliation(int id, uint affiliation, bool notify)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            var it = Groups.find(affiliation);
            if (it == Groups.end())
            {
                return -3;
            }

            if ((uint)vibe.affiliation != affiliation)
            {
                int old = vibe.affiliation;
                vibe.affiliation = (int)affiliation;
                if (SinglePlayer() || !notify)
                {
                    vibe.group = it.Value.second;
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
                if (Groups.find(group) != Groups.end())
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
            return Reputation_cpp.AttitudeTowards(from, to, ref attitude, ref global::System.Runtime.CompilerServices.Unsafe.NullRef<float>());
        }

        public static int AttitudeTowardsSymmetrical(int from, int to, ref float attitude, ref float back)
        {
            return Reputation_cpp.AttitudeTowards(from, to, ref attitude, ref back);
        }

        public static int SetAttitudeTowardsPlayer(int id, float attitude)
        {
            VibeInfo? vibe = GetVibe(id);
            if (vibe == null)
            {
                return -2;
            }
            vibe.playerAttitude = attitude;
            return 0;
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
                vibe.adjustments.push_front(new Adjustment { vibe = to, offset = 0.0f });
                adjustment = vibe.adjustments.front();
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
    public static StdMap<uint, float>? CensusGroupFeelings(uint group)
    {
        var it = Groups.find(group);
        return it != Groups.end() ? it.Value.second.feelings : null;
    }
}

internal static partial class Reputation_cpp
{
    public partial class RepGroup
    {
        public string nickname { get; set => field = Text.Fit(value, 16 - 1); } = "";
        public uint name = 0;
        public uint infoCard = 0;
        public uint shortName = 0;
        public StdMap<uint, float> feelings = new();
    }

    public partial class Adjustment
    {
        public int vibe;
        public float offset;
    }

    public partial class VibeInfo : IClone<VibeInfo>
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
                foreach (StdPair<uint, float> relation in relations)
                {
                    if (relation.first == towards)
                    {
                        return relation.second;
                    }
                }
            }
            return 0.0f;
        }

        public void SetRelation(uint towards, float feelings)
        {
            foreach (ref StdPair<uint, float> relation in relations)
            {
                if (relation.first == towards)
                {
                    relation.second = feelings;
                    return;
                }
            }
            relations.push_back(new StdPair<uint, float>(towards, feelings));
        }

        public void RemoveAdjustments(int vibe)
        {
            adjustments.remove_if((Adjustment adjustment) =>
            {
                return adjustment.vibe == vibe;
            });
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
        public string name { get; set => field = Text.Fit(value, NAME_LENGTH); } = "";
        public uint rank = 0;
        public StdVector<StdPair<uint, float>> relations = new();
        public StdList<Adjustment> adjustments = new(() => new Adjustment());

        protected virtual void Destruct()
        {
            secondName.Delete();
            firstName.Delete();
        }

        public void Delete() => Destruct();

        public VibeInfo Clone()
        {
            VibeInfo copy = new VibeInfo();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(VibeInfo other)
        {
            affiliation = other.affiliation;
            group = other.group;
            client = other.client;
            foreach (Adjustment adjustment in other.adjustments)
            {
                adjustments.push_front(new Adjustment { vibe = adjustment.vibe, offset = adjustment.offset });
            }
            rank = other.rank;
            relations.CopyFrom(other.relations);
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

        protected virtual void Destruct()
        {
            vibe.Delete();
        }

        public void Delete() => Destruct();
    }

    internal const double ATTITUDE_STEP = 0.01;
    internal const double ATTITUDE_SCALE = 100.0;
    internal const double ATTITUDE_HALF_STEP = 0.005;
    internal const double ATTITUDE_EPSILON = 1e-8;
    internal const float AFFILIATION_KEEP = 0.65f;
    internal const float AFFILIATION_TAKE = 0.9f;
    internal static readonly string?[] STORY_FACTION_NAMES =
    {
        "fc_ln_grp", "fc_kn_grp", "fc_rn_grp", "fc_n_grp", "fc_or_grp", "fc_f_grp", "fc_q_grp", "fc_ouk_grp", "fc_uk_grp",
    };
    internal static StdMap<uint, RepGroup> Groups = new(() => new RepGroup());
    internal static StdVector<uint> StoryFactions = new();
    internal static StdMap<uint, uint> ChangedAffiliations = new();
    internal static StdMap<int, VibeInfo> DynamicVibes = new(() => new VibeInfo());
    internal static StdVector<StaticVibe> StaticVibes = new(() => new StaticVibe());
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
            var it = group.feelings.find(other);
            if (it != group.feelings.end())
            {
                feelings = it.Value.second;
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

        var it = Std.lower_bound(StaticVibes.begin(), StaticVibes.end(), id, (StaticVibe entry, int key) =>
        {
            return entry.id < key;
        });
        return it != StaticVibes.end() && it.Value.id == id ? it.Value.vibe : null;
    }

    internal static VibeInfo? GetVibe(int id)
    {
        var it = DynamicVibes.find(id);
        if (it != DynamicVibes.end())
        {
            return it.Value.second;
        }
        return FindStaticVibe(id);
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

    internal static int AttitudeTowards(int from, int to, ref float attitude, ref float back)
    {
        attitude = Reputation.NEUTRAL_REPUTATION;

        VibeInfo? a = GetVibe(from);
        if (a == null)
        {
            return -2;
        }
        VibeInfo? b = GetVibe(to);
        if (b == null)
        {
            return -3;
        }

        attitude = RoundAttitude(ClampFeelings(Attitude(a, b, to)));
        if (!global::System.Runtime.CompilerServices.Unsafe.IsNullRef(ref back))
        {
            back = RoundAttitude(ClampFeelings(Attitude(b, a, from)));
        }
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
            foreach (StdPair<uint, float> relation in relations)
            {
                if (relation.first == (uint)affiliation && relation.second > AFFILIATION_KEEP)
                {
                    return;
                }
                if (relation.second > best && !Reputation.IsStoryFaction(relation.first))
                {
                    bestGroup = (int)relation.first;
                    best = relation.second;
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
