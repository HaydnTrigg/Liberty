using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

public sealed class ThornPathAnimationEvent(ThornEntity entity, ThornEntity? target) : ThornEvent(ThornEventType.StartPathAnimation, entity, target)
{
    public float StartPercent;

    public float StopPercent = 1.0f;

    public float Length = 1.0f;

    public Vector Offset;

    public Axis UpAxis = Axis.Y;

    public Axis FrontAxis = Axis.NegativeZ;

    public bool UpdatePosition;

    public bool UpdateOrientation;

    public bool LookAtEntity;

    internal override bool Start(uint now)
    {
        SetEndTime();
        Length = StopPercent - StartPercent;
        return true;
    }

    internal override bool Update(uint now)
    {
        if (Target is ThornMotionPathEntity { MotionPath: IMotionPath motionPath } path)
        {
            float percent = GetPathPercent(now);

            Vector position = Entity.GetPosition();
            Matrix3 orientation = Entity.GetOrientation();

            if (UpdatePosition)
            {
                Vector pathPosition = default;
                if (motionPath.GetPosition(percent, ref pathPosition))
                {
                    Transform pathTransform = Transform.Identity;
                    pathTransform.Orientation = path.GetOrientation();
                    pathTransform.Translation = path.GetPosition();
                    position = pathTransform * (pathPosition + Offset);
                }
            }

            if (UpdateOrientation)
            {
                if (LookAtEntity)
                {
                    Vector direction = default;
                    if (motionPath.GetTangent(percent, ref direction))
                    {
                        Transform pathTransform = Transform.Identity;
                        pathTransform.Orientation = path.GetOrientation();
                        direction = pathTransform.Rotate(direction);
                        ThornUtilities.ComputeOrientation(ref orientation, direction, FrontAxis, UpAxis, Scene);
                    }
                }
                else
                {
                    Quaternion pathOrientation = default;
                    if (motionPath.GetOrientation(percent, ref pathOrientation))
                    {
                        orientation = path.GetOrientation() * new Matrix3(pathOrientation);
                    }
                }
            }

            Entity.SetOrientation(orientation);
            Entity.SetPosition(position);
        }
        return IsRunning(now);
    }

    private float GetPathPercent(uint now)
    {
        if (Length != 0.0f)
        {
            uint elapsed = now - EventTime;
            float percent = (float)elapsed / Duration;
            if (ParameterCurve != null)
            {
                percent = ParameterCurvePeriod > 0 ? ParameterCurve.EvaluateStep((int)elapsed, ParameterCurvePeriod) :
                    ParameterCurve.Evaluate(percent);
            }
            return percent * Length + StartPercent;
        }
        return 1.0f;
    }
}
