using System;
using Liberty.Engine.Cameras;
using Liberty.Engine.Mathematics;
using Liberty.Graphics;

namespace Liberty.Rendering.Materials.Appearance;

public sealed class BackdropCamera : IRenderCamera
{
    public const float OwnZNear = 1.0f;

    public const float OwnZFar = 200000.0f;

    private IRenderCamera? _camera;
    private bool _ownPlanes;
    private bool _ownTransform;
    private Transform _transform = Transform.Identity;
    private Transform _inverseTransform = Transform.Identity;

    private Vector _sidePlane;

    private Vector _topPlane;

    private IRenderCamera Camera => _camera ?? throw new InvalidOperationException("BackdropCamera: no camera");

    public void Begin(IRenderCamera newCamera, bool planes, bool ownOrientation, RenderPipeline pipeline)
    {
        _camera = newCamera;
        _ownPlanes = planes;
        _ownTransform = ownOrientation;
        if (_ownPlanes)
        {
            pipeline.SetPerspective(FovY, Aspect, ZNear, ZFar);

            ViewPane pane = Camera.Pane;
            float halfWidth = (pane.Right - pane.Left) * 0.5f;
            float tanX = halfWidth / HorizontalProjectionConstant;
            float tanY = tanX / Aspect;
            _sidePlane = new Vector(1.0f, 0.0f, tanX);
            _sidePlane.Normalize();
            _topPlane = new Vector(0.0f, 1.0f, tanY);
            _topPlane.Normalize();
        }
        if (_ownTransform)
        {
            _transform = new Transform(newCamera.Orientation, new Vector(0.0f, 0.0f, 0.0f));
            _inverseTransform = _transform.Inverse();
        }
    }

    public void End(RenderPipeline pipeline)
    {
        if (_ownPlanes)
        {
            _ownPlanes = false;
            pipeline.SetPerspective(FovY, Aspect, ZNear, ZFar);
        }
        _ownTransform = false;
        _camera = null;
    }

    public Vector Position => _ownTransform ? _transform.Translation : Camera.Position;

    public Matrix3 Orientation => _ownTransform ? _transform.Orientation : Camera.Orientation;

    public Transform InverseTransform => _ownTransform ? _inverseTransform : Camera.InverseTransform;

    public ViewPane Pane => Camera.Pane;

    public float FovX => Camera.FovX;

    public float FovY => Camera.FovY;

    public float ZNear => _ownPlanes ? OwnZNear : Camera.ZNear;

    public float ZFar => _ownPlanes ? OwnZFar : Camera.ZFar;

    public float Aspect => Camera.Aspect;

    public float HorizontalProjectionConstant
    {
        get
        {
            float hpc = Camera.HorizontalProjectionConstant;
            return _ownPlanes ? Camera.ZNear * hpc : hpc;
        }
    }

    public float VerticalProjectionConstant
    {
        get
        {
            float vpc = Camera.VerticalProjectionConstant;
            return _ownPlanes ? Camera.ZNear * vpc : vpc;
        }
    }

    public bool PointToScreen(ref float screenX, ref float screenY, ref float depth, in Vector worldVector) =>
        Camera.PointToScreen(ref screenX, ref screenY, ref depth, worldVector);

    public float ScreenToPoint(ref Vector worldVector, float screenX, float screenY) =>
        Camera.ScreenToPoint(ref worldVector, screenX, screenY);

    public Visibility ObjectVisibility(in Vector viewPosition, float radius)
    {
        if (!_ownPlanes)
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

        float distance = MathF.Abs(viewPosition.X) * _sidePlane.X + _sidePlane.Z * viewPosition.Z;
        if (distance > radius)
        {
            return Visibility.NotVisible;
        }
        if (!(distance < -radius))
        {
            result = Visibility.PartiallyVisible;
        }

        distance = MathF.Abs(viewPosition.Y) * _topPlane.Y + _topPlane.Z * viewPosition.Z;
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
