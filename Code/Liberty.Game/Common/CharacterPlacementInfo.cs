using System;

namespace Liberty.Game.Common;

public class CharacterPlacementInfo
{
    public string? Name;
    public Csys Csys = new();
    public uint Occupancy;
    public int Posture;
    public string? StartScript;

    public CharacterPlacementInfo()
    {
        Clear();
    }

    protected virtual void Destruct()
    {
        Destroy();
    }

    public void Delete() => Destruct();

    public void Clear()
    {
        Name = null;
        StartScript = null;
        Csys.SetIdentity();
        Occupancy = unchecked((uint)-1);
        Posture = -1;
    }

    public void Destroy()
    {
        HeapStrings.Free(ref Name);
        HeapStrings.Free(ref StartScript);
        Clear();
    }

    public bool IsNamed(string? placementName)
    {
        return Name != null && string.Equals(Name, placementName, StringComparison.OrdinalIgnoreCase);
    }
}
