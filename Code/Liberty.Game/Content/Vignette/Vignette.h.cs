
namespace Liberty.Game.Content;

public partial class VignetteOfferLine
{
    public VignetteOfferLine()
    {
        strid = 0;
        number = 3;
    }

    public bool has_param(int param)
    {
        foreach (int value in @params)
        {
            if (value == param)
            {
                return true;
            }
        }
        return false;
    }

    public uint strid;
    public int number;
    public StdVector<int> @params = new();
}

public partial class VignetteOfferText
{
    public VignetteOfferText()
    {
        append_mode = false;
    }

    public bool append_mode;
    public StdVector<VignetteOfferLine> lines = new(() => new VignetteOfferLine());
}

public partial class VignetteCommLine
{
    public VignetteCommLine()
    {
        @event = 0;
        receiver = COMM_BASE;
        min_delay = 0.0f;
        max_delay = 0.0f;
    }

    public int @event;
    public int receiver;
    public float min_delay;
    public float max_delay;
    public StdVector<SceneString> lines = new(() => new SceneString());
}

public partial struct VignetteRange
{
    public VignetteRange()
    {
        low = 0.0f;
        high = 0.0f;
    }

    public VignetteRange(float low, float high)
    {
        this.low = low;
        this.high = high;
    }

    public readonly bool contains(float value)
    {
        return low <= value && value <= high;
    }

    public static bool operator ==(VignetteRange left, VignetteRange right)
    {
        return right.low == left.low && right.high == left.high;
    }

    public static bool operator !=(VignetteRange left, VignetteRange right)
    {
        return !(left == right);
    }

    public override readonly bool Equals(object? obj)
    {
        return obj is VignetteRange other && this == other;
    }

    public override readonly int GetHashCode()
    {
        return global::System.HashCode.Combine(low, high);
    }

    [global::System.Diagnostics.CodeAnalysis.UnscopedRef]
    public void AddAssign(in VignetteRange other)
    {
        low += other.low;
        high += other.high;
    }

    public float low;
    public float high;
}

public partial class VignetteRangeList : IClone<VignetteRangeList>
{
    public void add(VignetteRangeList other)
    {
        foreach (ref VignetteRange range in other.ranges)
        {
            add(in range);
        }
    }

    public bool contains(float value)
    {
        foreach (ref VignetteRange range in ranges)
        {
            if (range.contains(value))
            {
                return true;
            }
        }
        return false;
    }

    public bool overlaps(in VignetteRange other)
    {
        foreach (ref VignetteRange range in ranges)
        {
            if (range.overlaps(in other))
            {
                return true;
            }
        }
        return false;
    }

    public StdList<VignetteRange> ranges = new();

    public VignetteRangeList Clone()
    {
        VignetteRangeList copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteRangeList other)
    {
        ranges.CopyFrom(other.ranges);
    }
}

public partial class VignetteObjectiveTexts : StdMap<int, EncounterText>
{
    public VignetteObjectiveTexts() : base(() => new EncounterText())
    {
    }
}

public partial class VignetteNodeData
{
    public VignetteNodeData()
    {
        weight = 0.0f;
        zone_types = 7;
    }

    public float weight;
    public StdVector<VignetteOfferText> offer_texts = new(() => new VignetteOfferText());
    public VignetteObjectiveTexts objective_texts = new();
    public EncounterText failure_text = new();
    public EncounterText reward_text = new();
    public VignetteRange difficulty = new();
    public VectorSet<uint> offer_groups = new();
    public VectorSet<uint> hostile_groups = new();
    public StdVector<VignetteCommLine> comm_sequence = new(() => new VignetteCommLine());
    public uint zone_types;
}

public partial class VignetteNode
{
    public VignetteNode()
    {
        id = unchecked((uint)-1);
        implemented = true;
    }

    public float get_first_chance()
    {
        return 1.0f / children.size();
    }

    public bool fits(VignetteParams @params)
    {
        return data.offer_groups.contains(@params.offer_group) && data.hostile_groups.contains(@params.enemy_group) &&
            ranges.contains(@params.difficulty);
    }

    public ID_String nickname = new();
    public uint id;
    public StdVector<uint> parents = new();
    public StdVector<uint> children = new();
    public bool implemented;
    public VignetteRangeList ranges = new();
    public VignetteNodeData data = new();
}

public partial class VignetteShipChoice : IClone<VignetteShipChoice>
{
    public VignetteShipChoice()
    {
        rank = 0;
        count = 0;
    }

    public VignetteShipChoice(int rank, int count)
    {
        this.rank = rank;
        this.count = count;
    }

    public int rank;
    public int count;

    public VignetteShipChoice Clone()
    {
        return new VignetteShipChoice(rank, count);
    }

    public void CopyFrom(VignetteShipChoice other)
    {
        rank = other.rank;
        count = other.count;
    }
}

public partial class VignetteWave : IClone<VignetteWave>
{
    public VignetteWave()
    {
        required = false;
        target = false;
        must_kill = false;
        ends_ship_objectives = false;
        critical_loot = false;
        loot = 0;
        spawn_kind = SPAWN_WITH_PREVIOUS;
        spawn_value = -1;
    }

    public VignetteWave(bool required, bool target, bool must_kill, bool ends_ship_objectives, bool critical_loot)
    {
        this.required = required;
        this.target = target;
        this.must_kill = must_kill;
        this.ends_ship_objectives = ends_ship_objectives;
        this.critical_loot = critical_loot;
        loot = 0;
        spawn_kind = SPAWN_WITH_PREVIOUS;
        spawn_value = -1;
    }

    public bool required;
    public bool target;
    public bool must_kill;
    public bool ends_ship_objectives;
    public bool critical_loot;
    public VignetteShipChoice choice = new();
    public int loot;
    public int spawn_kind;
    public int spawn_value;

    public VignetteWave Clone()
    {
        VignetteWave copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteWave other)
    {
        required = other.required;
        target = other.target;
        must_kill = other.must_kill;
        ends_ship_objectives = other.ends_ship_objectives;
        critical_loot = other.critical_loot;
        choice.CopyFrom(other.choice);
        loot = other.loot;
        spawn_kind = other.spawn_kind;
        spawn_value = other.spawn_value;
    }
}

public partial class VignetteStage : IClone<VignetteStage>
{
    public VignetteStage()
    {
        destroy_solars = false;
        assassinate = false;
        destroy_ships = false;
        loot_item = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public bool destroy_solars;
    public bool assassinate;
    public bool destroy_ships;
    public bool loot_item;

    public VignetteStage Clone()
    {
        VignetteStage copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(VignetteStage other)
    {
        destroy_solars = other.destroy_solars;
        assassinate = other.assassinate;
        destroy_ships = other.destroy_ships;
        loot_item = other.loot_item;
    }
}

public partial class VignetteFinalStage : VignetteStage
{
    public override bool decided()
    {
        return false;
    }

    public override bool select(VignetteNode node, bool branch)
    {
        return false;
    }
}

public partial class VignetteDestroySolarsStage : VignetteStage
{
    public VignetteDestroySolarsStage()
    {
        clear();
    }

    public VignetteDestroySolarsStage(VignetteStage stage)
    {
        CopyFrom(stage);
        clear();
    }

    public override bool decided()
    {
        return cavalry;
    }

    public bool big_solar;
    public bool pk_big_solar;
    public bool defensive_solars;
    public bool pk_defensive_solars;
    public bool cavalry;
    public bool pk_hostile_ships;
    public bool hostile_ships_at_installation;
    public bool hostile_ships_after_30_s;
    public bool hostile_waves;
    public bool friendly_ships_at_installation;
    public bool friendly_ships_after_30_s;
}

public partial class VignetteCavalryStage : VignetteDestroySolarsStage
{
    public override bool decided()
    {
        return false;
    }

    public override bool select(VignetteNode node, bool branch)
    {
        return false;
    }
}

public partial class VignetteAssassinateStage : VignetteStage
{
    public VignetteAssassinateStage(VignetteStage stage)
    {
        CopyFrom(stage);
        clear();
    }

    public override bool decided()
    {
        return false;
    }

    public override VignetteStage? next()
    {
        return null;
    }

    public bool assassinate_ship;
    public bool target_drops_critical_loot;
    public bool bring_back_loot;
    public bool tractor_in_loot;
    public bool destroy_loot;
    public bool pre_battle;
    public bool target_spawns_at_pre_battle;
    public bool pre_battle_non_target_wave;
    public bool pre_battle_wave_runs;
    public bool defensive_solars_at_main_battle;
    public bool target_spawns_at_main_battle;
    public bool main_battle_non_target_wave;
    public bool wave_just_after_main_battle_starts;
    public bool continuous_reenforcements;
    public bool pk_all_ships;
    public bool pre_battle_wave_2;
    public bool main_battle_wave_1;
    public bool main_battle_wave_2;
    public bool friendly_ships_at_main_battle;
    public bool friendly_ships_after_30_s;
    public bool friendly_ships_come_in_to_whoop_up;
}

public partial class VignetteDecisionTree : VignetteGenerator
{
    internal bool built;
    internal uint root;
    internal StdVector<uint> leaves = new();
    internal StdMap<uint, VignetteNode> nodes = new(() => new VignetteNode());
}

