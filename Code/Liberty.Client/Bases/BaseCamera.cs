using Liberty.Engine.Cameras;

namespace Liberty.Client.Bases;

public class BaseCamera : BaseCameraImpl
{
    public BaseCamera(ViewPane? pane) => Initialize(pane);

    public override ref readonly Vector GetPosition() => ref Transform.Translation;

    public override ref readonly Matrix3 GetOrientation() => ref Transform.Orientation;

    public override ref readonly Transform GetInverseTransform()
    {
        Inverse = Transform.Inverse();
        return ref Inverse;
    }

    public virtual ref readonly Transform GetTransform() => ref Transform;

    public virtual void SetPosition(in Vector position) => Transform.Translation = position;

    public virtual void SetOrientation(in Matrix3 orientation) => Transform.Orientation = orientation;

    public virtual void SetTransform(in Transform value) => Transform = value;

    public void SetZnear(float z)
    {
        Znear = z;
        SetFovx(Fovx);
        SetFovy(Fovy);
    }

    public void UpdateFov()
    {
        SetFovxAngle(Fovx * 2);
        SetFovyAngle(Fovy * 2);
    }

    public Transform Transform = Transform.Identity;

    public Transform Inverse = Transform.Identity;
}
