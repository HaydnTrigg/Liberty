using System;

namespace Liberty.Game.Content;

public class ScanCargo : IEquatable<ScanCargo>
{
    public bool Equals(ScanCargo? other)
    {
        return other != null && Archetype == other.Archetype && Level == other.Level;
    }

    public ArchetypeId Archetype;
    public int Level;
}
