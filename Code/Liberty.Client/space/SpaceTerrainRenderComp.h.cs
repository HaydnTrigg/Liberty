
namespace Liberty.Client;

public partial class PieceGroup
{
    public Shape? shape;
    public Universe.IZone? zone;
    public float ambientIntensity;
    public Vector diffuse;
    public Vector ambient;
    public Vector colorShift;
    public Vector color;
    public GroupCell[]? cells;
    public float textureAspect;
    public int cellCount;
    public float height;
    public int vertIncrease;
    public int cullMode;
    public float nearFraction;
    public int count;
    public int first;
    public FieldPiece[]? pieces;
    public float fadeNearOut;
    public float fadeNearIn;
    public float fadeFarIn;
    public float fadeFarOut;
    public bool offsetPercent;
    public float offset;
    public bool lit;
    public int unlitFrames;
}

public partial class BillboardRock
{
    public Vector position;
    public float size;
    public float alpha;
    public bool shown;
    public bool[] flips = new bool[4];
    public float share;
}

public partial class AsteroidBillboards
{
    public AsteroidBillboards()
    {
        upAxis = new Vector(0.0f, 1.0f, 0.0f);
        maxSuns = 4;
        diffuse = new Vector(1.0f, 1.0f, 1.0f);
        ambient = new Vector(1.0f, 1.0f, 1.0f);
        colorShift = new Vector(1.0f, 1.0f, 1.0f);
        sphereRadius = 2500.0f;
        startDist = 1500.0f;
        sphereDistance = 4000.0f;
        rocks = null;
        count = 100;
        rockCount = 100;
        zone = null;
        fieldShare = 1.0f;
        shape = null;
        minSize = 500.0f;
        maxSize = 100.0f;
        fadeDistance = 700.0f;
        fadePercent = 0.3f;
        maximum = 2000.0f;
        minimum = 1500.0f;
        ambientIntensity = 1.0f;
        density = 1.0f;
        distanceScale = 1.0f;
        loaded = false;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public float sphereRadius;
    public float sphereDistance;
    public float startDist;
    public BillboardRock[]? rocks;
    public int count;
    public int rockCount;
    public Universe.IZone? zone;
    public float fieldShare;
    public Shape? shape;
    public float minSize;
    public float maxSize;
    public float fadeDistance;
    public float fadePercent;
    public Vector upAxis;
    public float maximum;
    public float minimum;
    public int maxSuns;
    public Vector diffuse;
    public Vector ambient;
    public Vector colorShift;
    public float ambientIntensity;
    public float density;
    public float distanceScale;
    public bool loaded;
}

public partial class RingClouds
{
    public void unload()
    {
        if (loaded)
        {
            release_puffs();
            puffCount = 0;
            loaded = false;
        }
    }

    public CloudPuff?[]? puffs;
    public int puffCount;
    public float density;
    public int count;
    public int showCount;
    public int shownCount;
    public Shape?[] lightningShapes = new Shape?[4];
    public Shape?[] puffShapes = new Shape?[8];
    public float[] weights = new float[8];
    public int shapeCount;
    public Vector upAxis;
    public Vector[] colors = new Vector[2];
    public Vector lightningColor;
    public float lightningGap;
    public float lightningDuration;
    public float lightningSize;
    public float puffRadius;
    public float radiusScale;
    public float puffDrift;
    public float puffMaxAlpha;
    public float centerDistance;
    public float edgeDistance;
    public float maxDistance;
    public Universe.IZoneImmersion? owner;
    public float lightRange;
    public Vector lightColor;
    public byte[] unknownD8 = new byte[4];
    public float lightningIntensity;
    public float fogFade;
    public float[] nearFade = new float[2];
    public bool loaded;
    public int unknownF0;
    public Vector center;
    public float spread;
    public float fadeFull;
    public float fadeCount;
    public float fadeSpawn;
    public int noCloudBlend;
    public int zwriteClouds;
    public int disableClouds;
    public int disableWisps;
    public int disableLightningBolts;
    public int disableLightningFlash;
    public int disableBatcher;
}

public partial class LightningBolt
{
    public Vector start;
    public Vector end;
    public Shape? shape;
}

public partial class NebulaLightning
{
    public NebulaLightning()
    {
        active = false;
    }

    protected virtual void Destruct()
    {
        stop();
    }

    public void Delete() => Destruct();

    public float timer;
    public byte[] unknown004 = new byte[16];
    public float intensity;
    public float unknown018;
    public Vector color;
    public float gap;
    public float size;
    public float duration;
    public byte[] unknown034 = new byte[4];
    public Shape?[] shapes = new Shape?[4];
    public LightningBolt[] bolts = Arrays.New<LightningBolt>(8);
    public int[] states = new int[8];
    public Universe.IZone? zone;
    public bool active;
}
