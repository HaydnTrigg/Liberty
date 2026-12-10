
namespace Liberty.Client;

public partial class EngineCamera : global::Liberty.Engine.Cameras.IRenderCamera
{

    public virtual Vector Position
    {
        get
        {
            return transform.Translation;
        }
    }

    public virtual Matrix3 Orientation
    {
        get
        {
            return transform.Orientation;
        }
    }

    public virtual global::Liberty.Engine.Cameras.ViewPane Pane
    {
        get
        {
            return pane;
        }
    }

    public virtual float FovX
    {
        get
        {
            return fovx;
        }
    }

    public virtual float FovY
    {
        get
        {
            return fovy;
        }
    }

    public virtual float ZNear
    {
        get
        {
            return znear;
        }
    }

    public virtual float ZFar
    {
        get
        {
            return zfar;
        }
    }

    public virtual float Aspect
    {
        get
        {
            return aspect;
        }
    }

    public virtual float Hpc
    {
        get
        {
            return hpc / znear;
        }
    }

    public virtual float Vpc
    {
        get
        {
            return vpc / znear;
        }
    }

    public virtual Transform InverseTransform
    {
        get
        {
            if (dirty)
            {
                inverse = transform.Inverse();
                dirty = false;
            }
            return inverse;
        }
    }

    public Vector screen_to_view(float x, float y)
    {
        Vector result = default;
        result.X = (x - center_x) * znear / hpc;
        result.Y = (y - center_y) * znear / vpc;
        result.Z = -znear;
        return result;
    }

    public void set_transform(in Transform t)
    {
        dirty = true;
        transform = t;
    }

    public Transform transform = Transform.Identity;
    public bool dirty;
    public Transform inverse = Transform.Identity;
    public float center_x;
    public float center_y;
    public float half_width;
    public float half_height;
    public float hpc;
    public float vpc;
    public Vector right;
    public Vector top;
    public float fovx;
    public float fovy;
    public float aspect;
    public float znear;
    public float zfar;
    public global::Liberty.Engine.Cameras.ViewPane pane;
    public bool cut;
}

public static partial class Globals
{
    public static float cameraMaxZFar = 250000.0f;
    public static float cameraFarDistance = EngineCamera_cpp.CAMERA_FADE_DISTANCE + EngineCamera_cpp.CAMERA_FADE_RANGE;
    public static float cameraFadeDistance = EngineCamera_cpp.CAMERA_FADE_DISTANCE;
    public const float cockpitZNear = 0.05f;
    public const float cockpitZFar = 500.0f;
    public const float interfaceZNear = 0.1f;
    public const float interfaceZFar = 1000.0f;
}
