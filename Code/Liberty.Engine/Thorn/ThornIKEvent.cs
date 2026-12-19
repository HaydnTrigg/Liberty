using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornIKEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartIK, entity, target)
{
    public uint CountToRoot;

    public Axis UpAxis = Axis.Y;

    public Axis FrontAxis = Axis.NegativeZ;

    public float DampingFactor = 1.0f;

    public bool PointAt;

    public bool MoveTo;

    public float TransitionDuration = 1.0f;

    public string? EndEffector;

    public string? TargetPart;

    public ThornTargetType TargetType;

    public ThornIKFlags Flags => (ThornIKFlags)EventFlags;

    public Transform EndEffectorTransform = Transform.Identity;

    internal override bool Start(uint now)
    {
        SetEndTime();
        if (Entity is ThornCompoundEntity { Control: ThornControl control } entity && Target is ThornEntity target)
        {
            Aim(entity, target, out Vector position, out Matrix3 orientation);
            return control.StartIK(this, position, orientation);
        }
        return false;
    }

    internal override bool Update(uint now)
    {
        if (Entity is ThornCompoundEntity { Control: ThornControl control } entity && Target is ThornEntity target)
        {
            Aim(entity, target, out Vector position, out Matrix3 orientation);
            control.UpdateIK(this, position, orientation);
        }
        return IsRunning(now);
    }

    internal override void Stop()
    {
        if (Entity is ThornCompoundEntity { Control: ThornControl control } && Target != null)
        {
            control.StopIK(this);
        }
    }

    private void Aim(ThornCompoundEntity entity, ThornEntity targetEntity, out Vector position, out Matrix3 orientation)
    {
        if (entity.Control != null)
        {
            EndEffectorTransform = entity.Control.GetPartTransform(ThornTargetType.Part, EndEffector, EndEffectorTransform);
            if (Scene != null)
            {
                EndEffectorTransform = Scene.Transform.Inverse() * EndEffectorTransform;
            }
        }

        Transform target = Transform.Identity;
        target.Translation = targetEntity.GetPosition();
        GetPartTransform(targetEntity, TargetType, TargetPart, ref target);

        position = target.Translation;
        orientation = Matrix3.Identity;
        ThornUtilities.ComputeOrientation(ref orientation, target.Translation - EndEffectorTransform.Translation, FrontAxis,
            UpAxis, Scene);

        if (Scene != null)
        {
            position = Scene.Transform * position;
            orientation = Scene.Transform.Orientation * orientation;
        }
    }
}
