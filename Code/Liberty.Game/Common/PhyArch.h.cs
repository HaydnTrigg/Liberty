using System.Collections.Generic;

namespace Liberty.Game.Common;

public static partial class PhyArch
{
    public partial class Part
    {
        public bool @fixed;
        public global::Liberty.Physics.PhysicsSurface? surface;
        public Vector extentsMin;
        public Vector extentsMax;
        public HashSet<uint> hardpoints = [];

        public Part Clone()
        {
            Part copy = new();
            copy.@fixed = @fixed;
            copy.surface = surface;
            copy.extentsMin = extentsMin;
            copy.extentsMax = extentsMax;
            copy.hardpoints = [.. hardpoints];
            if (copy.surface != null)
            {
                copy.surface.AddRef();
            }
            return copy;
        }
    }
}
