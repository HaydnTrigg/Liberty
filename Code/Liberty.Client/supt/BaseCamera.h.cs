
namespace Liberty.Client;

public abstract partial class __baseCameraImpl : global::Liberty.Engine.Cameras.IRenderCamera
{

    public void init(global::Liberty.Engine.Cameras.ViewPane? p)
    {
        vpc = 1.0f;
        hpc = -1.0f;
        znear = 1.0f;
        zfar = 100000.0f;
        aspect = 4.0f / 3.0f;
        tan_x = 1.0f;
        tan_y = 0.75f;
        if (p != null)
        {
            pane = p.Value;
        }
        else
        {
            pane.X0 = 0;
            pane.Y0 = 0;
            pane.X1 = 639;
            pane.Y1 = 479;
        }
        float width = (float)(pane.X1 - pane.X0);
        float height = (float)(pane.Y1 - pane.Y0);
        half_width = width * 0.5f;
        half_height = height * 0.5f;
        hpc = half_width / tan_x;
        vpc = half_height / -tan_y;
        update_x();
        update_y();
    }

    public virtual global::Liberty.Engine.Cameras.ViewPane? get_pane()
    {
        return pane;
    }

    public virtual float get_fovx()
    {
        return fovx;
    }

    public virtual float get_fovy()
    {
        return fovy;
    }

    public virtual float get_znear()
    {
        return znear;
    }

    public virtual float get_zfar()
    {
        return zfar;
    }

    public virtual float get_aspect()
    {
        return aspect;
    }

    public virtual float get_hpc()
    {
        return hpc / znear;
    }

    public virtual float get_vpc()
    {
        return vpc / znear;
    }

    public abstract ref readonly Vector get_position();

    public abstract ref readonly Matrix3 get_orientation();

    public abstract ref readonly Transform get_inverse_transform();

    public void update_x()
    {
        fovx = (float)(global::System.Math.Atan(tan_x) * (180.0 / MathConstants.Pi));
        right = new Vector(1.0f, 0.0f, tan_x);
        right.Normalize();
        hpc = half_width / tan_x;
    }

    public void update_y()
    {
        fovy = (float)(global::System.Math.Atan(tan_y) * (180.0 / MathConstants.Pi));
        top = new Vector(0.0f, 1.0f, tan_y);
        top.Normalize();
        vpc = -(half_height / tan_y);
    }

    public virtual global::Liberty.Engine.Cameras.Visibility ObjectVisibility(in Vector viewPosition, float radius)
    {
        if (viewPosition.Z > radius - znear)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }

        global::Liberty.Engine.Cameras.Visibility result = global::Liberty.Engine.Cameras.Visibility.FullyVisible;
        float nearest = radius + viewPosition.Z;
        if (!(nearest < -znear))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }
        if (nearest < -zfar)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (!(radius - zfar < viewPosition.Z))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        float d = global::System.Math.Abs(viewPosition.X) * right.X + right.Z * viewPosition.Z;
        if (d > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (!(d < -radius))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        d = global::System.Math.Abs(viewPosition.Y) * top.Y + top.Z * viewPosition.Z;
        if (d > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (!(d < -radius))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        if (global::System.Math.Abs((double)viewPosition.Z) >= 0.0001)
        {
            float s = -(radius / viewPosition.Z);
            if (vpc * hpc * s * s * -MathConstants.Pi < 1.0f)
            {
                return global::Liberty.Engine.Cameras.Visibility.SubPixel;
            }
        }
        return result;
    }

    public virtual bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector)
    {
        Vector view = Matrix3.TransposeMultiply(get_orientation(), worldVector - get_position());
        if (view.Z <= -znear)
        {
            float w = -1.0f / view.Z;
            screenX = view.X * hpc * w + pane.X0 + half_width;
            screenY = view.Y * vpc * w + pane.Y0 + half_height;
            depth = -view.Z;
            return true;
        }
        return false;
    }

    public virtual float ScreenToPoint(ref Vector worldVector, float screenX, float screenY)
    {
        float x = (screenX - (pane.X0 + half_width)) / hpc;
        float y = (screenY - (pane.Y0 + half_height)) / vpc;
        ref readonly Matrix3 orientation = ref get_orientation();
        worldVector = orientation.GetI() * x + orientation.GetJ() * y - orientation.GetK();
        worldVector *= znear;
        return znear;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void set_tan_x(float t)
    {
        tan_x = t;
        update_x();
        aspect = tan_x / tan_y;
    }

    public void set_tan_y(float t)
    {
        tan_y = t;
        update_y();
        aspect = tan_x / tan_y;
    }

    public void set_fovx(float fov)
    {
        set_tan_x((float)global::System.Math.Tan((fov + fov) * (MathConstants.Pi / 360)));
    }

    public void set_fovy(float fov)
    {
        set_tan_y((float)global::System.Math.Tan((fov + fov) * (MathConstants.Pi / 360)));
    }

    public void set_fovx_angle(float angle)
    {
        fovx = angle * 0.5f;
        set_tan_x((float)global::System.Math.Tan(fovx * MathConstants.DegreesToRadians));
    }

    public void set_fovy_angle(float angle)
    {
        fovy = angle * 0.5f;
        set_tan_y((float)global::System.Math.Tan(fovy * MathConstants.DegreesToRadians));
    }

    public void set_aspect(int width, int height)
    {
        aspect = (float)width / height;
        tan_y = tan_x / aspect;
        update_y();
    }

    public void set_pane(global::Liberty.Engine.Cameras.ViewPane p)
    {
        pane = p;
        float width = (float)(pane.X1 - pane.X0);
        float height = (float)(pane.Y1 - pane.Y0);
        half_width = width * 0.5f;
        half_height = height * 0.5f;
        hpc = half_width / tan_x;
        vpc = -(half_height / tan_y);
    }

    public void set_fov(float fov, int width, int height)
    {
        set_fovx(fov);
        set_aspect(width, height);
    }

    public void set_view(global::Liberty.Engine.Cameras.ViewPane p, float fov, int width, int height)
    {
        set_pane(p);
        set_fov(fov, width, height);
    }

    public global::Liberty.Engine.Cameras.ViewPane pane;
    public float fovx;
    public float fovy;
    public float znear;
    public float zfar;
    public float tan_x;
    public float tan_y;
    public float aspect;
    public float half_width;
    public float half_height;
    public float hpc;
    public float vpc;
    public Vector right;
    public Vector top;

    public virtual global::Liberty.Engine.Cameras.ViewPane Pane { get => get_pane()!.Value; }

    public virtual float FovX { get => get_fovx(); }

    public virtual float FovY { get => get_fovy(); }

    public virtual float ZNear { get => get_znear(); }

    public virtual float ZFar { get => get_zfar(); }

    public virtual float Aspect { get => get_aspect(); }

    public virtual float Hpc { get => get_hpc(); }

    public virtual float Vpc { get => get_vpc(); }

    public virtual Vector Position { get => get_position(); }

    public virtual Matrix3 Orientation { get => get_orientation(); }

    public virtual Transform InverseTransform { get => get_inverse_transform(); }
}

public partial class BaseCamera : __baseCameraImpl
{
    public BaseCamera(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        init(pane);
    }

    public override ref readonly Vector get_position()
    {
        return ref transform.Translation;
    }

    public override ref readonly Matrix3 get_orientation()
    {
        return ref transform.Orientation;
    }

    public override ref readonly Transform get_inverse_transform()
    {
        inverse = transform.Inverse();
        return ref inverse;
    }

    public virtual ref readonly Transform get_transform()
    {
        return ref transform;
    }

    public virtual void set_position(in Vector position)
    {
        transform.Translation = position;
    }

    public virtual void set_orientation(in Matrix3 orientation)
    {
        transform.Orientation = orientation;
    }

    public virtual void set_transform(in Transform value)
    {
        transform = value;
    }

    public void set_znear(float z)
    {
        znear = z;
        set_fovx(fovx);
        set_fovy(fovy);
    }

    public void set_zfar(float z)
    {
        zfar = z;
    }

    public void update_fov()
    {
        set_fovx_angle(fovx * 2);
        set_fovy_angle(fovy * 2);
    }

    public Transform transform = Transform.Identity;
    public Transform inverse = Transform.Identity;
}
