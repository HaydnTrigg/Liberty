
namespace Liberty.Game.Content;
using static Liberty.Game.Content.Formations_cpp;

public partial class Formation
{
    public int count_player_positions()
    {
        int count = 0;
        foreach (FormationPos position in positions)
        {
            if (position.player)
            {
                count++;
            }
        }
        return count;
    }

    public int count_npc_positions()
    {
        int count = 0;
        foreach (FormationPos position in positions)
        {
            if (!position.player)
            {
                count++;
            }
        }
        return count;
    }

    public Vector get_position(uint index)
    {
        if (index < (uint)positions.size())
        {
            return orient * positions[(int)index].pos + pos;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public bool get_placement(uint index, ref Vector position, ref Matrix3 orientation)
    {
        if (index >= (uint)positions.size())
        {
            return false;
        }
        position = orient * positions[(int)index].pos + pos;
        orientation = orient * positions[(int)index].orient;
        return true;
    }

    public bool is_player_position(uint index)
    {
        return index < (uint)positions.size() && positions[(int)index].player;
    }
}

public static partial class Globals
{
    public static void ReadFormation(INI_Reader ini)
    {
        Formation formation = new();
        ID_String nickname = new();
        Matrix3 orient = Matrix3.Identity;

        while (ini.read_value())
        {
            if (ini.is_value("nickname"))
            {
                nickname = new ID_String(ini.get_value_string());
                formation.id = nickname;
            }
            else if (ini.is_value("pos") || ini.is_value("pl_pos"))
            {
                bool player = ini.is_value("pl_pos");
                Vector position = ini.get_vector();
                formation.positions.push_back(new FormationPos(position, orient, player));
            }
        }

        formations.insert(new StdPair<uint, Formation>(nickname.get_id(), formation));
    }

    public static void ClearFormations()
    {
        formations.clear();
    }

    public static Formation? FindFormation(uint id)
    {
        StdMap<uint, Formation>.Iterator it = formations.find(id);
        return it != formations.end() ? it.Value.second : null;
    }

    public static StdMap<uint, Formation> CensusFormations()
    {
        return formations;
    }
}

internal static partial class Formations_cpp
{
    internal static StdMap<uint, Formation> formations = new();
}
