using System.Collections.Generic;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Thorn;

internal sealed class PathAnimationEvent() : TypedEvent<ThornPathAnimationEvent>(ThornEventType.StartPathAnimation)
{
    public override bool Start(List<ScriptEntity> entities, uint now)
    {
        SetEndTime();
        EventData.Length = EventData.StopPercent - EventData.StartPercent;
        return true;
    }

    public override bool Update(uint now, List<ScriptEntity> entities)
    {
        ScriptEntity? entity = Find<ScriptEntity>(entities, EntityIndex);
        MotionPathEntity? path = Find<MotionPathEntity>(entities, TargetEntityIndex);
        if (entity != null && path?.MotionPath != null)
        {
            float percent = GetPathPercent(now);

            Vector position = entity.GetPosition();
            Matrix3 orientation = entity.GetOrientation();

            if (EventData.UpdatePosition)
            {
                Vector pathPosition = default;
                if (path.MotionPath.GetPosition(percent, ref pathPosition))
                {
                    Transform pathTransform = Transform.Identity;
                    pathTransform.Orientation = path.GetOrientation();
                    pathTransform.Translation = path.GetPosition();
                    position = pathTransform * (pathPosition + EventData.Offset);
                }
            }

            if (EventData.UpdateOrientation)
            {
                if (EventData.LookAtEntity)
                {
                    Vector direction = default;
                    if (path.MotionPath.GetTangent(percent, ref direction))
                    {
                        Transform pathTransform = Transform.Identity;
                        pathTransform.Orientation = path.GetOrientation();
                        direction = pathTransform.Rotate(direction);
                        ThornUtilities.ComputeOrientation(ref orientation, direction, EventData.FrontAxis, EventData.UpAxis, Scene);
                    }
                }
                else
                {
                    Quaternion pathOrientation = default;
                    if (path.MotionPath.GetOrientation(percent, ref pathOrientation))
                    {
                        orientation = path.GetOrientation() * new Matrix3(pathOrientation);
                    }
                }
            }

            entity.SetOrientation(orientation);
            entity.SetPosition(position);
        }
        return IsRunning(now);
    }

    protected override void SetProperties(ThornPathAnimationEvent path)
    {
        EventData.StartPercent = path.StartPercent;
        EventData.StopPercent = path.StopPercent;
        EventData.Length = path.Length;
        EventData.Offset = path.Offset;
        EventData.UpAxis = path.UpAxis;
        EventData.FrontAxis = path.FrontAxis;
        EventData.UpdatePosition = path.UpdatePosition;
        EventData.UpdateOrientation = path.UpdateOrientation;
        EventData.LookAtEntity = path.LookAtEntity;
    }

    protected override void ClearProperties()
    {
        EventData.StartPercent = 0.0f;
        EventData.StopPercent = 1.0f;
        EventData.Length = 1.0f;
        EventData.Offset = default;
        EventData.UpAxis = Axis.Y;
        EventData.FrontAxis = Axis.NegativeZ;
        EventData.UpdatePosition = false;
        EventData.UpdateOrientation = false;
        EventData.LookAtEntity = false;
    }

    private float GetPathPercent(uint now)
    {
        if (EventData.Length != 0.0f)
        {
            uint elapsed = now - EventData.EventTime;
            float percent = (float)elapsed / EventData.Duration;
            if (EventData.ParameterCurve != null)
            {
                percent = EventData.ParameterCurvePeriod > 0 ? EventData.ParameterCurve.EvaluateStep((int)elapsed, EventData.ParameterCurvePeriod) :
                    EventData.ParameterCurve.Evaluate(percent);
            }
            return percent * EventData.Length + EventData.StartPercent;
        }
        return 1.0f;
    }
}
