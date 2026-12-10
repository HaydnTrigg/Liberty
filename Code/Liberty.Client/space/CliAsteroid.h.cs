
namespace Liberty.Client;

public static partial class CliAsteroid
{
    public partial class AsteroidCube : IClone<AsteroidCube>
    {
        public CmnAsteroid.CAsteroidCube? cmnCube;
        public uint id;
        public Matrix3 orient;
        public Vector pos;
        public int cubeSize;
        public StdMap<uint, GameObject?> asteroids = new();

        public AsteroidCube Clone()
        {
            AsteroidCube copy = new();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(AsteroidCube other)
        {
            cmnCube = other.cmnCube;
            id = other.id;
            orient = other.orient;
            pos = other.pos;
            cubeSize = other.cubeSize;
            asteroids.CopyFrom(other.asteroids);
        }
    }
}

public partial class AsteroidField
{
    public void set_zone(Universe.IZone? z)
    {
        zone = z;
        if (cmnField != null)
        {
            cmnField.set_zone(z);
        }
    }

    public bool testPlacement;
    public CmnAsteroid.CAsteroidField? cmnField;
    public StdMap<uint, CliAsteroid.AsteroidCube> cubes = new(() => new CliAsteroid.AsteroidCube());
    public Universe.IZone? zone;
    public int cubeSize;
    public int fillDist;
    public float emptyFreq;
    public bool loaded;
    public global::Liberty.Graphics.VertexBufferDescription desc = new();
    public global::Liberty.Rendering.Materials.IMaterial? material;
    public FieldVertex[]? vertices;
    public ushort[]? indices;
    public uint indexCount;
    public uint primitiveType;
    public Vector diffuseColor;
    public Vector ambientColor;
    public float maxAlpha;
    public global::Liberty.Client.RGB ambientIncrease;
    public bool containsFog;
    public INebula? nebula;
    public float exclusionTimer;
    public Exclusion.AsteroidExclusionZoneMgr? exclusions;
    public ShapeMap shapes = new();
    public bool hasBand;
    public PieceGroup pieces = new();
    public bool hasExclusionBands;
    public StdVector<PieceGroup?> groups = new();
    public int groupPieces;
    public bool hasBillboards;
    public AsteroidBillboards billboards = new();
    public bool findNebula;
    public StdVector<DynamicAsteroidManager?> managers = new();
    public float scale;
    public bool piecesEnabled;
}
