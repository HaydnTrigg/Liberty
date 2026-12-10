
namespace Liberty.Game.Content;

public partial class FormationShip : IClone<FormationShip>
{
    public FormationShip()
    {
        arch = null;
        lowest = 1;
        highest = 1;
        difficulty = 0;
    }

    public VectorSet<uint> classes = new();
    public ID_String npc_ship_arch = new();
    public NpcShipArch? arch;
    public ID_String pilot = new();
    public int lowest;
    public int highest;
    public VectorSet<uint> make_class = new();
    public int difficulty;

    public FormationShip Clone()
    {
        FormationShip copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(FormationShip other)
    {
        classes.CopyFrom(other.classes);
        npc_ship_arch = other.npc_ship_arch;
        arch = other.arch;
        pilot = other.pilot;
        lowest = other.lowest;
        highest = other.highest;
        make_class.CopyFrom(other.make_class);
        difficulty = other.difficulty;
    }
}

public partial class EncounterFormation : IClone<EncounterFormation>
{
    public int feeling_type;
    public int reroll;
    public int feeling;
    public int unknown0C;
    public int target;
    public weighted_vector<uint> factions = new();
    public uint faction;
    public StdVector<FormationShip> ships = new(() => new FormationShip());
    public ID_String formation = new();
    public ID_String formation_by_class = new();
    public int behavior;
    public StdVector<bool> arrival = new();
    public double creation_distance;
    public StdVector<uint> spawned = new();
    public int times_to_create;
    public bool allow_simultaneous;
    public int created;
    public int longevity;

    protected virtual void Destruct()
    {
        factions.Delete();
    }

    public void Delete() => Destruct();

    private EncounterFormation(EncounterFormation other)
    {
        CopyFrom(other);
    }

    public EncounterFormation Clone()
    {
        return new EncounterFormation(this);
    }

    public void CopyFrom(EncounterFormation other)
    {
        feeling_type = other.feeling_type;
        reroll = other.reroll;
        feeling = other.feeling;
        unknown0C = other.unknown0C;
        target = other.target;
        factions.CopyFrom(other.factions);
        faction = other.faction;
        ships.CopyFromDeep(other.ships);
        formation = other.formation;
        formation_by_class = other.formation_by_class;
        behavior = other.behavior;
        arrival.CopyFrom(other.arrival);
        creation_distance = other.creation_distance;
        spawned.CopyFrom(other.spawned);
        times_to_create = other.times_to_create;
        allow_simultaneous = other.allow_simultaneous;
        created = other.created;
        longevity = other.longevity;
    }
}

public partial struct EncounterFormationRef
{
    public int formation;
    public bool forced;
}

public partial class Encounter : IClone<Encounter>
{
    public ID_String nickname = new();
    public uint system;
    public uint zone;
    public float period;
    public float last_time;
    public int difficulty;
    public weighted_vector<StdVector<EncounterFormationRef>> permutations = new();
    public StdVector<StdPair<StdVector<EncounterFormationRef>, float>>.Iterator permutation = new();
    public StdVector<EncounterFormation> formations = new();
    public weighted_vector<uint> factions = new();

    protected virtual void Destruct()
    {
        factions.Delete();
        foreach (EncounterFormation formation in formations)
        {
            formation.Delete();
        }
        permutations.Delete();
    }

    public void Delete() => Destruct();

    public Encounter Clone()
    {
        Encounter copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(Encounter other)
    {
        if (ReferenceEquals(this, other))
        {
            return;
        }
        nickname = other.nickname;
        system = other.system;
        zone = other.zone;
        period = other.period;
        last_time = other.last_time;
        difficulty = other.difficulty;
        permutations.clear();
        permutations.reserve(other.permutations.size());
        foreach (StdPair<StdVector<EncounterFormationRef>, float> entry in other.permutations)
        {
            permutations.push_back(new StdPair<StdVector<EncounterFormationRef>, float>(entry.first.Clone(), entry.second));
        }
        permutation = other.permutation;
        formations.CopyFromDeep(other.formations);
        factions.CopyFrom(other.factions);
    }
}

public static partial class Globals
{
    public static float g_density_range = 3750.0f;
    public static float g_density_range2 = 3750.0f;
}
