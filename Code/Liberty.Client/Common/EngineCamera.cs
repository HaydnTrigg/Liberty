using System;

namespace Liberty.Client.Common;

public class EngineCamera : global::Liberty.Engine.Cameras.IRenderCamera
{
    public virtual Vector Position
    {
        get
        {
            return Transform.Translation;
        }
    }

    public virtual Matrix3 Orientation
    {
        get
        {
            return Transform.Orientation;
        }
    }

    public virtual global::Liberty.Engine.Cameras.ViewPane Pane
    {
        get
        {
            return ScreenPane;
        }
    }

    public virtual float FovX
    {
        get
        {
            return HalfFovX;
        }
    }

    public virtual float FovY
    {
        get
        {
            return HalfFovY;
        }
    }

    public virtual float ZNear
    {
        get
        {
            return NearClip;
        }
    }

    public virtual float ZFar
    {
        get
        {
            return FarClip;
        }
    }

    public virtual float Aspect
    {
        get
        {
            return AspectRatio;
        }
    }

    public virtual float HorizontalProjectionConstant
    {
        get
        {
            return PixelsPerUnitX / NearClip;
        }
    }

    public virtual float VerticalProjectionConstant
    {
        get
        {
            return PixelsPerUnitY / NearClip;
        }
    }

    public virtual Transform InverseTransform
    {
        get
        {
            if (InverseOutOfDate)
            {
                Inverse = Transform.Inverse();
                InverseOutOfDate = false;
            }
            return Inverse;
        }
    }

    public Vector ScreenToView(float screenX, float screenY)
    {
        Vector result = default;
        result.X = (screenX - CenterX) * NearClip / PixelsPerUnitX;
        result.Y = (screenY - CenterY) * NearClip / PixelsPerUnitY;
        result.Z = -NearClip;
        return result;
    }

    public void SetTransform(in Transform transform)
    {
        InverseOutOfDate = true;
        Transform = transform;
    }

    public Transform Transform = Transform.Identity;

    public bool InverseOutOfDate;

    public Transform Inverse = Transform.Identity;

    public float CenterX;

    public float CenterY;

    public float HalfWidth;

    public float HalfHeight;

    public float PixelsPerUnitX;

    public float PixelsPerUnitY;

    public Vector Right;

    public Vector Top;

    public float HalfFovX;

    public float HalfFovY;

    public float AspectRatio;

    public float NearClip;
    public float FarClip;

    public global::Liberty.Engine.Cameras.ViewPane ScreenPane;

    public bool Cut;

    public static global::Liberty.Engine.Cameras.IRenderCamera? GetCurrent()
    {
        return s_current;
    }

    public static void SetCurrent(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        s_current = camera;
    }

    internal static global::Liberty.Engine.Cameras.IRenderCamera? s_current;
    internal const float DefaultZNear = 3.0f;

    public static bool IsSphereVisible(global::Liberty.Engine.Cameras.IRenderCamera? camera, in Vector position, float radius)
    {
        global::Liberty.Engine.Cameras.IRenderCamera drawn = Require(camera);
        Vector view = drawn.InverseTransform.RotateTranslate(position);
        return drawn.ObjectVisibility(view, radius) >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
    }

    public EngineCamera()
    {
        Transform = Transform.Identity;
        InverseOutOfDate = true;
        Cut = false;
        AspectRatio = 4.0f / 3.0f;
        SetClip(DefaultZNear, CameraDistances.MaxZFar);
        HalfWidth = 320.0f;
        HalfHeight = 240.0f;
        SetFovX(35.0f);
    }

    public virtual bool VectorToScreen(ref Vector screen, in Vector worldVector)
    {
        return PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, worldVector);
    }

    public virtual float ScreenToPoint(ref Vector worldVector, float screenX, float screenY)
    {
        Vector viewPoint = default;
        viewPoint.X = NearClip / PixelsPerUnitX * (screenX - CenterX);
        viewPoint.Y = NearClip / PixelsPerUnitY * (screenY - CenterY);
        viewPoint.Z = -NearClip;
        worldVector = Transform.Orientation * viewPoint;
        return NearClip;
    }

    public virtual Vector GetVelocity()
    {
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual bool SetParameter(string? name, string? value)
    {
        if (string.Equals(name, "fovx", StringComparison.OrdinalIgnoreCase))
        {
            SetFovX((float)(LeadingNumber.Real(value) * 0.5));
        }
        else if (string.Equals(name, "fovy", StringComparison.OrdinalIgnoreCase))
        {
            SetFovY((float)(LeadingNumber.Real(value) * 0.5));
        }
        else if (string.Equals(name, "znear", StringComparison.OrdinalIgnoreCase))
        {
            NearClip = (float)LeadingNumber.Real(value);
        }
        else if (string.Equals(name, "zfar", StringComparison.OrdinalIgnoreCase))
        {
            FarClip = (float)LeadingNumber.Real(value);
        }
        else
        {
            return false;
        }
        return true;
    }

    public void UpdateFrustum(float tanX, float tanY)
    {
        Right = new Vector(1.0f, 0.0f, tanX);
        Right.Normalize();
        if (tanX > 0.0f)
        {
            PixelsPerUnitX = HalfWidth / tanX;
        }

        Top = new Vector(0.0f, 1.0f, tanY);
        Top.Normalize();
        if (tanY > 0.0f)
        {
            PixelsPerUnitY = -(HalfHeight / tanY);
        }
    }

    public void SetFovX(float halfFovX)
    {
        HalfFovX = halfFovX;

        float tanX = (float)global::System.Math.Tan(HalfFovX * MathConstants.DegreesToRadians);
        float tanY = tanX / AspectRatio;
        HalfFovY = (float)(global::System.Math.Atan(tanY) * (180.0 / MathConstants.Pi));

        UpdateFrustum(tanX, tanY);
    }

    public void SetFovY(float halfFovY)
    {
        HalfFovY = halfFovY;

        float tanY = (float)global::System.Math.Tan(HalfFovY * MathConstants.DegreesToRadians);
        float tanX = tanY * AspectRatio;
        HalfFovX = (float)(global::System.Math.Atan(tanX) * (180.0 / MathConstants.Pi));

        UpdateFrustum(tanX, tanY);
    }

    public void SetClip(float nearClip, float farClip)
    {
        NearClip = nearClip;
        FarClip = farClip;
    }

    public void SetPane(global::Liberty.Engine.Cameras.ViewPane pane)
    {
        SetViewport(pane);
    }

    public bool SetViewport(global::Liberty.Engine.Cameras.ViewPane pane)
    {
        ScreenPane = pane;

        float width = (float)(ScreenPane.Right - ScreenPane.Left + 1);
        float height = (float)(ScreenPane.Bottom - ScreenPane.Top + 1);
        AspectRatio = width / height;
        HalfWidth = width * 0.5f;
        HalfHeight = height * 0.5f;
        CenterX = ScreenPane.Left + HalfWidth;
        CenterY = ScreenPane.Top + HalfHeight;

        SetFovX(HalfFovX);
        return true;
    }

    public virtual bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector)
    {
        Vector view = Transform.InverseRotateTranslate(worldVector);
        if (view.Z <= -NearClip)
        {
            float inverseDepth = -1.0f / view.Z;
            screenX = view.X * PixelsPerUnitX * inverseDepth + CenterX;
            screenY = view.Y * PixelsPerUnitY * inverseDepth + CenterY;
            depth = -view.Z;
            return true;
        }
        return false;
    }

    public virtual global::Liberty.Engine.Cameras.Visibility ObjectVisibility(in Vector viewPosition, float radius)
    {
        global::Liberty.Engine.Cameras.Visibility result = global::Liberty.Engine.Cameras.Visibility.FullyVisible;

        float nearest = -viewPosition.Z - radius;
        float farthest = radius - viewPosition.Z;
        if (farthest < NearClip)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (nearest < NearClip)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        float planeDistance = global::System.MathF.Abs(viewPosition.X) * Right.X + Right.Z * viewPosition.Z;
        if (planeDistance > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (planeDistance > -radius)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        planeDistance = global::System.MathF.Abs(viewPosition.Y) * Top.Y + Top.Z * viewPosition.Z;
        if (planeDistance > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (planeDistance > -radius)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        if (nearest > FarClip)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (farthest > FarClip)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        return result;
    }
}
