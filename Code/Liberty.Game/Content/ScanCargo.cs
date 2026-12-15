using System;

namespace Liberty.Game.Content;

public class ScanCargo : IEquatable<ScanCargo>
{
    public ScanCargo()
    {
        Archetype = ArchetypeId.None;
        Level = 0;
    }

    public bool Equals(ScanCargo? other)
    {
        return other != null && Archetype == other.Archetype && Level == other.Level;
    }

    public ArchetypeId Archetype;
    public int Level;
}
