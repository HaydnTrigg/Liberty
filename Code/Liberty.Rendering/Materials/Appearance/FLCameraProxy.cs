using Liberty.Engine.Cameras;
using System;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;
using Liberty.Rendering.Meshes;

namespace Liberty.Rendering.Materials.Appearance;

public sealed class FLCameraProxy : IRenderCamera
{
    public const float OwnZNear = 1.0f;

    public const float OwnZFar = 200000.0f;

    private IRenderCamera? camera;
    private bool ownPlanes;
    private bool ownTransform;
    private Transform transform = Transform.Identity;
    private Transform inverseTransform = Transform.Identity;

    private Vector sidePlane;
    private Vector topPlane;

    private IRenderCamera Camera => camera ?? throw new InvalidOperationException("FLCameraProxy: no camera");

    public void Begin(IRenderCamera newCamera, bool planes, bool ownOrientation, RenderPipeline pipeline)
    {
        camera = newCamera;
        ownPlanes = planes;
        ownTransform = ownOrientation;
        if (ownPlanes)
        {
            pipeline.SetPerspective(FovY, Aspect, ZNear, ZFar);

            ViewPane pane = Camera.Pane;
            float halfWidth = (pane.X1 - pane.X0) * 0.5f;
            float tanX = halfWidth / Hpc;
            float tanY = tanX / Aspect;
            sidePlane = new Vector(1.0f, 0.0f, tanX);
            sidePlane.Normalize();
            topPlane = new Vector(0.0f, 1.0f, tanY);
            topPlane.Normalize();
        }
        if (ownTransform)
        {
            transform = new Transform(newCamera.Orientation, new Vector(0.0f, 0.0f, 0.0f));
            inverseTransform = transform.Inverse();
        }
    }

    public void End(RenderPipeline pipeline)
    {
        if (ownPlanes)
        {
            ownPlanes = false;
            pipeline.SetPerspective(FovY, Aspect, ZNear, ZFar);
        }
        ownTransform = false;
        camera = null;
    }

    public Vector Position => ownTransform ? transform.Translation : Camera.Position;

    public Matrix3 Orientation => ownTransform ? transform.Orientation : Camera.Orientation;

    public Transform InverseTransform => ownTransform ? inverseTransform : Camera.InverseTransform;

    public ViewPane Pane => Camera.Pane;

    public float FovX => Camera.FovX;

    public float FovY => Camera.FovY;

    public float ZNear => ownPlanes ? OwnZNear : Camera.ZNear;

    public float ZFar => ownPlanes ? OwnZFar : Camera.ZFar;

    public float Aspect => Camera.Aspect;

    public float Hpc
    {
        get
        {
            float hpc = Camera.Hpc;
            return ownPlanes ? Camera.ZNear * hpc : hpc;
        }
    }

    public float Vpc
    {
        get
        {
            float vpc = Camera.Vpc;
            return ownPlanes ? Camera.ZNear * vpc : vpc;
        }
    }

    public bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector) =>
        Camera.PointToScreen(ref screenX, ref screenY, ref depth, worldVector);

    public float ScreenToPoint(ref Vector worldVector, float screenX, float screenY) =>
        Camera.ScreenToPoint(ref worldVector, screenX, screenY);

    public Visibility ObjectVisibility(in Vector viewPosition, float radius)
    {
        if (!ownPlanes)
        {
            return Camera.ObjectVisibility(viewPosition, radius);
        }

        float zNear = ZNear;
        float zFar = ZFar;
        if (radius - zNear < viewPosition.Z)
        {
            return Visibility.NotVisible;
        }

        Visibility result = Visibility.FullyVisible;
        float nearest = radius + viewPosition.Z;
        if (!(nearest < -zNear))
        {
            result = Visibility.PartiallyVisible;
        }
        if (nearest < -zFar)
        {
            return Visibility.NotVisible;
        }
        if (!(radius - zFar < viewPosition.Z))
        {
            result = Visibility.PartiallyVisible;
        }

        float distance = MathF.Abs(viewPosition.X) * sidePlane.X + sidePlane.Z * viewPosition.Z;
        if (distance > radius)
        {
            return Visibility.NotVisible;
        }
        if (!(distance < -radius))
        {
            result = Visibility.PartiallyVisible;
        }

        distance = MathF.Abs(viewPosition.Y) * topPlane.Y + topPlane.Z * viewPosition.Z;
        if (distance > radius)
        {
            return Visibility.NotVisible;
        }
        if (!(distance < -radius))
        {
            return Visibility.PartiallyVisible;
        }
        return result;
    }
}
