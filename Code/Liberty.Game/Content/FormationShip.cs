using System;
namespace Liberty.Game.Content;

public class FormationShip
{
    public FormationShip()
    {
        Archetype = null;
        MinCount = 1;
        MaxCount = 1;
        Difficulty = 0;
    }

    public VectorSet<uint> Classes = new();
    public IdString NpcShipArchetype = new();
    public NpcShipArchetype? Archetype;
    public IdString Pilot = new();
    public int MinCount;
    public int MaxCount;
    public VectorSet<uint> MakeClass = new();
    public int Difficulty;

    public FormationShip Clone()
    {
        FormationShip copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(FormationShip other)
    {
        Classes.Clear();
        Classes.AddRange(other.Classes);
        NpcShipArchetype = other.NpcShipArchetype;
        Archetype = other.Archetype;
        Pilot = other.Pilot;
        MinCount = other.MinCount;
        MaxCount = other.MaxCount;
        MakeClass.Clear();
        MakeClass.AddRange(other.MakeClass);
        Difficulty = other.Difficulty;
    }
}
