
using System.Collections.Generic;
namespace Liberty.Client;

public static partial class CliAsteroid
{
    public partial class AsteroidCube
    {
        public SortedDictionary<uint, GameObject> asteroids = [];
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
    public SortedDictionary<uint, CliAsteroid.AsteroidCube> cubes = [];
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
    public List<PieceGroup> groups = [];
    public int groupPieces;
    public bool hasBillboards;
    public AsteroidBillboards billboards = new();
    public bool findNebula;
    public List<DynamicAsteroidManager> managers = [];
    public float scale;
    public bool piecesEnabled;
}
