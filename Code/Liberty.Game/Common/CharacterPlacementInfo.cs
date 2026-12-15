using System;

namespace Liberty.Game.Common;

public class CharacterPlacementInfo
{
    public string? Name;
    public string RequiredName => Name ?? throw new InvalidOperationException("The placement has no name.");
    public Csys Csys = new();
    public Occupancy Occupancy;
    public Posture Posture;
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
        Occupancy = Occupancy.None;
        Posture = Posture.None;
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
