
using System;
namespace Liberty.Client;
using static Liberty.Client.EngineCamera_cpp;

public partial class EngineCamera
{
    public EngineCamera()
    {
        transform = Transform.Identity;
        dirty = true;
        cut = false;
        aspect = 4.0f / 3.0f;
        set_clip(cameraDefaultZNear, cameraMaxZFar);
        half_width = 320.0f;
        half_height = 240.0f;
        set_fovx(35.0f);
    }

    public virtual bool vector_to_screen(ref Vector screen, in Vector world_vector)
    {
        return PointToScreen(ref screen.X, ref screen.Y, ref screen.Z, world_vector);
    }

    public virtual float ScreenToPoint(ref Vector worldVector, float screenX, float screenY)
    {
        Vector v = default;
        v.X = znear / hpc * (screenX - center_x);
        v.Y = znear / vpc * (screenY - center_y);
        v.Z = -znear;
        worldVector = transform.Orientation * v;
        return znear;
    }

    public virtual Vector get_look_pos()
    {
        return new Vector(0.0f, 0.0f, 0.0f);
    }

    public virtual bool set_parameter(string? name, string? value)
    {
        if (string.Equals(name, "fovx", StringComparison.OrdinalIgnoreCase))
        {
            set_fovx((float)(LeadingNumber.Real(value) * 0.5));
        }
        else if (string.Equals(name, "fovy", StringComparison.OrdinalIgnoreCase))
        {
            set_fovy((float)(LeadingNumber.Real(value) * 0.5));
        }
        else if (string.Equals(name, "znear", StringComparison.OrdinalIgnoreCase))
        {
            znear = (float)LeadingNumber.Real(value);
        }
        else if (string.Equals(name, "zfar", StringComparison.OrdinalIgnoreCase))
        {
            zfar = (float)LeadingNumber.Real(value);
        }
        else
        {
            return false;
        }
        return true;
    }

    public void update_frustum(float tan_x, float tan_y)
    {
        right = new Vector(1.0f, 0.0f, tan_x);
        right.Normalize();
        if (tan_x > 0.0f)
        {
            hpc = half_width / tan_x;
        }

        top = new Vector(0.0f, 1.0f, tan_y);
        top.Normalize();
        if (tan_y > 0.0f)
        {
            vpc = -(half_height / tan_y);
        }
    }

    public void set_fovx(float _fovx)
    {
        fovx = _fovx;

        float tx = (float)global::System.Math.Tan(fovx * MathConstants.DegreesToRadians);
        float ty = tx / aspect;
        fovy = (float)(global::System.Math.Atan(ty) * (180.0 / MathConstants.Pi));

        update_frustum(tx, ty);
    }

    public void set_fovy(float _fovy)
    {
        fovy = _fovy;

        float ty = (float)global::System.Math.Tan(fovy * MathConstants.DegreesToRadians);
        float tx = ty * aspect;
        fovx = (float)(global::System.Math.Atan(tx) * (180.0 / MathConstants.Pi));

        update_frustum(tx, ty);
    }

    public void set_clip(float _znear, float _zfar)
    {
        znear = _znear;
        zfar = _zfar;
    }

    public void set_pane(global::Liberty.Engine.Cameras.ViewPane _pane)
    {
        set_viewport(_pane);
    }

    public bool set_viewport(global::Liberty.Engine.Cameras.ViewPane _pane)
    {
        pane = _pane;

        float width = (float)(pane.X1 - pane.X0 + 1);
        float height = (float)(pane.Y1 - pane.Y0 + 1);
        aspect = width / height;
        half_width = width * 0.5f;
        half_height = height * 0.5f;
        center_x = pane.X0 + half_width;
        center_y = pane.Y0 + half_height;

        set_fovx(fovx);
        return true;
    }

    public virtual bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector)
    {
        Vector view = transform.InverseRotateTranslate(worldVector);
        if (view.Z <= -znear)
        {
            float w = -1.0f / view.Z;
            screenX = view.X * hpc * w + center_x;
            screenY = view.Y * vpc * w + center_y;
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
        if (farthest < znear)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (nearest < znear)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        float d = global::System.MathF.Abs(viewPosition.X) * right.X + right.Z * viewPosition.Z;
        if (d > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (d > -radius)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        d = global::System.MathF.Abs(viewPosition.Y) * top.Y + top.Z * viewPosition.Z;
        if (d > radius)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (d > -radius)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        if (nearest > zfar)
        {
            return global::Liberty.Engine.Cameras.Visibility.NotVisible;
        }
        if (farthest > zfar)
        {
            result = global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
        }

        return result;
    }
}

public static partial class Globals
{
    public static global::Liberty.Engine.Cameras.IRenderCamera? GetCurrentCamera()
    {
        return currentCamera;
    }

    public static void SetCurrentCamera(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        currentCamera = camera;
    }

    public static void ResetCameraFarDistance()
    {
        cameraFadeDistance = CAMERA_FADE_DISTANCE;
        cameraFarDistance = CAMERA_FADE_DISTANCE + CAMERA_FADE_RANGE;
    }

    public static void SetCameraFarDistance(float distance)
    {
        if (distance <= CAMERA_FADE_RANGE)
        {
            distance = CAMERA_FADE_RANGE;
        }
        cameraFarDistance = distance;
        cameraFadeDistance = distance - CAMERA_FADE_RANGE;
    }
}

internal static partial class EngineCamera_cpp
{
    internal static global::Liberty.Engine.Cameras.IRenderCamera? currentCamera;
    internal const float cameraDefaultZNear = 3.0f;
    internal const float CAMERA_FADE_RANGE = 1000.0f;
    internal const float CAMERA_FADE_DISTANCE = 20000.0f;
}
