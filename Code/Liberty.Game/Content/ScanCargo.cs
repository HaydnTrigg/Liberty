using System;

namespace Liberty.Game.Content;

public class ScanCargo : IEquatable<ScanCargo>
{
    public ScanCargo()
    {
        Archetype = 0;
        Level = 0;
    }

    public bool Equals(ScanCargo? other)
    {
        return other != null && Archetype == other.Archetype && Level == other.Level;
    }

    public uint Archetype;
    public int Level;
}
