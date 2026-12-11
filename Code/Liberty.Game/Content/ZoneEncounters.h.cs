
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class FormationShip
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
        classes.Clear();
        classes.AddRange(other.classes);
        npc_ship_arch = other.npc_ship_arch;
        arch = other.arch;
        pilot = other.pilot;
        lowest = other.lowest;
        highest = other.highest;
        make_class.Clear();
        make_class.AddRange(other.make_class);
        difficulty = other.difficulty;
    }
}

public partial class EncounterFormation
{
    public int feeling_type;
    public int reroll;
    public int feeling;
    public int target;
    public weighted_vector<uint> factions = new();
    public uint faction;
    public List<FormationShip> ships = new();
    public ID_String formation = new();
    public ID_String formation_by_class = new();
    public int behavior;
    public bool[] arrival = new bool[9];
    public double creation_distance;
    public List<uint> spawned = new();
    public int times_to_create;
    public bool allow_simultaneous;
    public int created;
    public int longevity;

    protected virtual void Destruct()
    {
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
        target = other.target;
        factions.CopyFrom(other.factions);
        faction = other.faction;
        ships.Clear();
        ships.AddRange(other.ships.ConvertAll(ship => ship.Clone()));
        formation = other.formation;
        formation_by_class = other.formation_by_class;
        behavior = other.behavior;
        other.arrival.CopyTo(arrival, 0);
        creation_distance = other.creation_distance;
        spawned.Clear();
        spawned.AddRange(other.spawned);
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

public partial class Encounter
{
    public uint system;
    public uint zone;
    public float period;
    public float last_time;
    public int difficulty;
    public weighted_vector<List<EncounterFormationRef>> permutations = new();
    public int permutation = -1;
    public List<EncounterFormation> formations = new();
    public weighted_vector<uint> factions = new();

    protected virtual void Destruct()
    {
        foreach (EncounterFormation formation in formations)
        {
            formation.Delete();
        }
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
        system = other.system;
        zone = other.zone;
        period = other.period;
        last_time = other.last_time;
        difficulty = other.difficulty;
        permutations.Clear();
        foreach ((List<EncounterFormationRef> formations, float weight) in other.permutations)
        {
            permutations.Add((new List<EncounterFormationRef>(formations), weight));
        }
        permutation = other.permutation;
        formations.Clear();
        formations.AddRange(other.formations.ConvertAll(formation => formation.Clone()));
        factions.CopyFrom(other.factions);
    }
}

public static partial class Globals
{
    public const float DENSITY_RANGE = 3750.0f;
    public const float DENSITY_VIEW_RANGE = 3750.0f;
}
