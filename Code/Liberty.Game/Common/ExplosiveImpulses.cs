using System;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public static class ExplosiveImpulses
{
    public static void Compute(EngineInstance? instance, ref Vector away, ref Vector axis, ref Vector point)
    {
        JointInfo joint = Hierarchy.RequireJoint(instance);
        EngineInstance parent = instance?.Parent ?? throw new InvalidOperationException("The engine instance has no joint.");
        if (joint.Type > JointType.Fixed && joint.Type <= JointType.Spherical)
        {
            point = instance.Orientation * joint.ChildPoint;
            point = instance.Position + point;
            axis = parent.Orientation * joint.ParentPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = point - instance.Position;
            length = away.Magnitude();
            if (length != 0.0f)
            {
                away *= 1.0f / length;
            }
        }
        else
        {
            point = instance.Position;
            axis = parent.Orientation * joint.ChildPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = -axis;
        }
    }
}
