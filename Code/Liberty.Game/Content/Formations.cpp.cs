
namespace Liberty.Game.Content;
using System.Collections.Generic;

public partial class Formation
{
    public Vector get_position(uint index)
    {
        if (index < (uint)positions.Count)
        {
            return orient * positions[(int)index].pos + pos;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public void get_placement(uint index, ref Vector position, ref Matrix3 orientation)
    {
        if (index >= (uint)positions.Count)
        {
            return;
        }
        position = orient * positions[(int)index].pos + pos;
        orientation = orient * positions[(int)index].orient;
    }

    public bool is_player_position(uint index)
    {
        return index < (uint)positions.Count && positions[(int)index].player;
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
                formation.positions.Add(new FormationPos(position, orient, player));
            }
        }

        ContentModule.Current.formations.TryAdd(nickname.get_id(), formation);
    }

    public static void ClearFormations()
    {
        ContentModule.Current.formations.Clear();
    }

    public static Formation? FindFormation(uint id)
    {
        return ContentModule.Current.formations.GetValueOrDefault(id);
    }

    public static SortedDictionary<uint, Formation> CensusFormations()
    {
        return ContentModule.Current.formations;
    }
}

public sealed partial class ContentModule
{
    internal readonly SortedDictionary<uint, Formation> formations = new();
}
