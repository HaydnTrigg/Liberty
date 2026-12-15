using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace Liberty.Game.Content;

public class Formation
{
    public Formation()
    {
        Position = new Vector(0.0f, 0.0f, 0.0f);
        Orientation = Matrix3.Identity;
    }

    public IdString Id = new();
    public Vector Position;
    public Matrix3 Orientation;
    public List<FormationPosition> Positions = new();

    public Vector GetPosition(uint index)
    {
        if (index < (uint)Positions.Count)
        {
            return Orientation * Positions[(int)index].Position + Position;
        }
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public void GetPlacement(uint index, ref Vector position, ref Matrix3 orientation)
    {
        if (index >= (uint)Positions.Count)
        {
            return;
        }
        position = Orientation * Positions[(int)index].Position + Position;
        orientation = Orientation * Positions[(int)index].Orientation;
    }

    public bool IsPlayerPosition(uint index)
    {
        return index < (uint)Positions.Count && Positions[(int)index].Player;
    }

    public static void Read(IniFileReader ini)
    {
        Formation formation = new();
        IdString nickname = new();
        Matrix3 orientation = Matrix3.Identity;

        while (ini.ReadValue())
        {
            if (ini.IsValue("nickname"))
            {
                nickname = new IdString(ini.GetValueString());
                formation.Id = nickname;
            }
            else if (ini.IsValue("pos") || ini.IsValue("pl_pos"))
            {
                bool isPlayerPosition = ini.IsValue("pl_pos");
                Vector position = ini.GetVector();
                formation.Positions.Add(new FormationPosition(position, orientation, isPlayerPosition));
            }
        }

        ContentModule.Current._formations.TryAdd(nickname.GetId(), formation);
    }

    public static void ClearAll()
    {
        ContentModule.Current._formations.Clear();
    }

    public static Formation? Find(uint id)
    {
        return ContentModule.Current._formations.GetValueOrDefault(id);
    }

    public static Formation Require(uint id) =>
        Find(id) ?? throw new InvalidOperationException($"There is no formation {id}.");

    public static SortedDictionary<uint, Formation> Census()
    {
        return ContentModule.Current._formations;
    }
}
