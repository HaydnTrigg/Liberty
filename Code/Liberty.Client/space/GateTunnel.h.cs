
namespace Liberty.Client;

public partial class GateTunnelLayer : TextureRef
{
    public Vector color;
    public float nearAlpha;
    public float farAlpha;
    public float radiusFactor;
    public float uOffset;
    public float vOffset;
    public float du;
    public float dv;
    public float vScale;
}

public partial class SplineSpan
{
    public float evaluate(float t)
    {
        return ((c3 * t + c2) * t + c1) * t + c0;
    }

    public float c0;
    public float c1;
    public float c2;
    public float c3;
}

public partial class SplineValues
{
    public StdVector<float> values = new();
    public StdVector<SplineSpan> spans = new(() => new SplineSpan());
}

public partial class GateTunnelSpline : SplineValues
{
    public GateTunnelSpline()
    {
        tMin = 0.0f;
        tMax = 1.0f;
    }

    public float tMin;
    public float tMax;
}

public partial class GateTunnel
{
    public Vector point_at(float t)
    {
        float z = centerZ.evaluate(t);
        float y = centerY.evaluate(t);
        float x = centerX.evaluate(t);
        return transform * new Vector(x, y, z);
    }

    public void release_light()
    {
        if (light != null)
        {
            if (light.on)
            {
                light.disable();
            }
            light.release();
            light = null;
        }
    }

    public ID_String nickname = new();
    public int layerCount;
    public GateTunnelLayer[] layers = Arrays.New<GateTunnelLayer>(2);
    public bool writeDepthBuffer;
    public int controlPoints;
    public float xRange;
    public float yRange;
    public float zRange;
    public float minRadius;
    public float maxRadius;
    public float farRadiusFactor;
    public float minSpeed;
    public float maxSpeed;
    public float timeToMaxSpeed;
    public float tSteps;
    public float sSteps;
    public float minRotation;
    public float maxRotation;
    public Vector minRGB;
    public Vector maxRGB;
    public GateTunnelSpline centerX = new();
    public GateTunnelSpline centerY = new();
    public GateTunnelSpline centerZ = new();
    public GateTunnelSpline radius = new();
    public GateTunnelSpline rotation = new();
    public GateTunnelSpline intensity = new();
    public GateTunnelSpline red = new();
    public GateTunnelSpline green = new();
    public GateTunnelSpline blue = new();
    public Transform transform = Transform.Identity;
    public Ship? ship;
    public float time;
    public byte[] unknown268 = new byte[4];
    public int span;
    public float progress;
    public Vector shipPosition;
    public Matrix3 shipOrientation;
    public int state;
    public GameLight? light;
    public Vector lightDirection;
}
