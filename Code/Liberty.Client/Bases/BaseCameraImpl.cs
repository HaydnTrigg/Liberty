namespace Liberty.Client.Bases;

public abstract class BaseCameraImpl : global::Liberty.Engine.Cameras.IRenderCamera
{
    public void Initialize(global::Liberty.Engine.Cameras.ViewPane? pane)
    {
        VerticalProjection = 1.0f;
        HorizontalProjection = -1.0f;
        Znear = 1.0f;
        Zfar = 100000.0f;
        AspectRatio = 4.0f / 3.0f;
        TanX = 1.0f;
        TanY = 0.75f;
        if (pane != null)
        {
            PaneRectangle = pane.Value;
        }
        else
        {
            PaneRectangle.Left = 0;
            PaneRectangle.Top = 0;
            PaneRectangle.Right = 639;
            PaneRectangle.Bottom = 479;
        }
        float width = (float)(PaneRectangle.Right - PaneRectangle.Left);
        float height = (float)(PaneRectangle.Bottom - PaneRectangle.Top);
        HalfWidth = width * 0.5f;
        HalfHeight = height * 0.5f;
        HorizontalProjection = HalfWidth / TanX;
        VerticalProjection = HalfHeight / -TanY;
        UpdateX();
        UpdateY();
    }

    public virtual global::Liberty.Engine.Cameras.ViewPane? GetPane()
    {
        return PaneRectangle;
    }

    public virtual float GetFovx()
    {
        return Fovx;
    }

    public virtual float GetFovy()
    {
        return Fovy;
    }

    public virtual float GetZnear()
    {
        return Znear;
    }

    public virtual float GetZfar()
    {
        return Zfar;
    }

    public virtual float GetAspect()
    {
        return AspectRatio;
    }

    public virtual float GetHpc()
    {
        return HorizontalProjection / Znear;
    }

    public virtual float GetVpc()
    {
        return VerticalProjection / Znear;
    }

    public abstract ref readonly Vector GetPosition();

    public abstract ref readonly Matrix3 GetOrientation();

    public abstract ref readonly Transform GetInverseTransform();

    public void UpdateX()
    {
        Fovx = (float)(global::System.Math.Atan(TanX) * (180.0 / MathConstants.Pi));
        Right = new Vector(1.0f, 0.0f, TanX);
        Right.Normalize();
        HorizontalProjection = HalfWidth / TanX;
    }

    public void UpdateY()
    {
        Fovy = (float)(global::System.Math.Atan(TanY) * (180.0 / MathConstants.Pi));
        Top = new Vector(0.0f, 1.0f, TanY);
        Top.Normalize();
        VerticalProjection = -(HalfHeight / TanY);
    }

    public virtual global::Liberty.Engine.Cameras.Visibility ObjectVisibility(in Vector viewPosition, float radius)
    {
        if (viewPosition.Z > radius - Znear)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }

        global::Liberty.Engine.Cameras.Visibility result = global::Liberty.Engine.Cameras.Visibility.FullyVisible;
        float nearest = radius + viewPosition.Z;
        if (!(nearest < -Znear))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }
        if (nearest < -Zfar)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (!(radius - Zfar < viewPosition.Z))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        float sideDistance = global::System.Math.Abs(viewPosition.X) * Right.X + Right.Z * viewPosition.Z;
        if (sideDistance > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (!(sideDistance < -radius))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        sideDistance = global::System.Math.Abs(viewPosition.Y) * Top.Y + Top.Z * viewPosition.Z;
        if (sideDistance > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (!(sideDistance < -radius))
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        if (global::System.Math.Abs((double)viewPosition.Z) >= 0.0001)
        {
            float projectedScale = -(radius / viewPosition.Z);
            if (VerticalProjection * HorizontalProjection * projectedScale * projectedScale * -MathConstants.Pi < 1.0f)
            {
                return global::Liberty.Engine.Cameras.Visibility.SubPixel;
            }
        }
        return result;
    }

    public virtual bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector)
    {
        Vector view = Matrix3.TransposeMultiply(GetOrientation(), worldVector - GetPosition());
        if (view.Z <= -Znear)
        {
            float w = -1.0f / view.Z;
            screenX = view.X * HorizontalProjection * w + PaneRectangle.Left + HalfWidth;
            screenY = view.Y * VerticalProjection * w + PaneRectangle.Top + HalfHeight;
            depth = -view.Z;
            return true;
        }
        return false;
    }

    public virtual float ScreenToPoint(ref Vector worldVector, float screenX, float screenY)
    {
        float x = (screenX - (PaneRectangle.Left + HalfWidth)) / HorizontalProjection;
        float y = (screenY - (PaneRectangle.Top + HalfHeight)) / VerticalProjection;
        ref readonly Matrix3 orientation = ref GetOrientation();
        worldVector = orientation.GetI() * x + orientation.GetJ() * y - orientation.GetK();
        worldVector *= Znear;
        return Znear;
    }

    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public void SetTanX(float tangent)
    {
        TanX = tangent;
        UpdateX();
        AspectRatio = TanX / TanY;
    }

    public void SetTanY(float tangent)
    {
        TanY = tangent;
        UpdateY();
        AspectRatio = TanX / TanY;
    }

    public void SetFovx(float fov)
    {
        SetTanX((float)global::System.Math.Tan((fov + fov) * (MathConstants.Pi / 360)));
    }

    public void SetFovy(float fov)
    {
        SetTanY((float)global::System.Math.Tan((fov + fov) * (MathConstants.Pi / 360)));
    }

    public void SetFovxAngle(float angle)
    {
        Fovx = angle * 0.5f;
        SetTanX((float)global::System.Math.Tan(Fovx * MathConstants.DegreesToRadians));
    }

    public void SetFovyAngle(float angle)
    {
        Fovy = angle * 0.5f;
        SetTanY((float)global::System.Math.Tan(Fovy * MathConstants.DegreesToRadians));
    }

    public void SetAspect(int width, int height)
    {
        AspectRatio = (float)width / height;
        TanY = TanX / AspectRatio;
        UpdateY();
    }

    public void SetPane(global::Liberty.Engine.Cameras.ViewPane pane)
    {
        PaneRectangle = pane;
        float width = (float)(PaneRectangle.Right - PaneRectangle.Left);
        float height = (float)(PaneRectangle.Bottom - PaneRectangle.Top);
        HalfWidth = width * 0.5f;
        HalfHeight = height * 0.5f;
        HorizontalProjection = HalfWidth / TanX;
        VerticalProjection = -(HalfHeight / TanY);
    }

    public void SetFov(float fov, int width, int height)
    {
        SetFovx(fov);
        SetAspect(width, height);
    }

    public void SetView(global::Liberty.Engine.Cameras.ViewPane pane, float fov, int width, int height)
    {
        SetPane(pane);
        SetFov(fov, width, height);
    }

    public global::Liberty.Engine.Cameras.ViewPane PaneRectangle;

    public float Fovx;

    public float Fovy;

    public float Znear;

    public float Zfar;

    public float TanX;

    public float TanY;

    public float AspectRatio;

    public float HalfWidth;

    public float HalfHeight;

    public float HorizontalProjection;

    public float VerticalProjection;

    public Vector Right;

    public Vector Top;

    public virtual global::Liberty.Engine.Cameras.ViewPane Pane { get => GetPane()!.Value; }

    public virtual float FovX { get => GetFovx(); }

    public virtual float FovY { get => GetFovy(); }

    public virtual float ZNear { get => GetZnear(); }

    public virtual float ZFar { get => GetZfar(); }

    public virtual float Aspect { get => GetAspect(); }

    public virtual float HorizontalProjectionConstant { get => GetHpc(); }

    public virtual float VerticalProjectionConstant { get => GetVpc(); }

    public virtual Vector Position { get => GetPosition(); }

    public virtual Matrix3 Orientation { get => GetOrientation(); }

    public virtual Transform InverseTransform { get => GetInverseTransform(); }
}
