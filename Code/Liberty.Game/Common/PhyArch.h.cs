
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

        public void CopyFrom(Part other)
        {
            if (other.surface != null)
            {
                other.surface.AddRef();
            }
            if (surface != null)
            {
                surface.Release();
            }
            surface = other.surface;
            @fixed = other.@fixed;
            extentsMin = other.extentsMin;
            extentsMax = other.extentsMax;
            hardpoints.elems.CopyFrom(other.hardpoints.elems);
        }
    }
}
