
namespace Liberty.Game.Common;

public static partial class PhyArch
{
    public partial class Part : IClone<Part>
    {
        public bool @fixed;
        public global::Liberty.Physics.PhysicsSurface? surface;
        public Vector extentsMin;
        public Vector extentsMax;
        public CheapSet<uint, object> hardpoints = new();

        public Part Clone()
        {
            Part copy = new();
            copy.@fixed = @fixed;
            copy.surface = surface;
            copy.extentsMin = extentsMin;
            copy.extentsMax = extentsMax;
            copy.hardpoints.elems.CopyFrom(hardpoints.elems);
            if (copy.surface != null)
            {
                copy.surface.AddRef();
            }
            return copy;
        }
    }
}
