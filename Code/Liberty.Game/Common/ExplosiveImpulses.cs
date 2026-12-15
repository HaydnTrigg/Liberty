namespace Liberty.Game.Common;

public static class ExplosiveImpulses
{
    public static void Compute(int instance, ref Vector away, ref Vector axis, ref Vector point)
    {
        int parent = EngineHost.Engine.GetInstanceParent(instance);
        global::Liberty.Engine.Scene.JointInfo joint = Hierarchy.RequireJoint(instance);
        if (joint.Type > global::Liberty.Engine.Scene.JointType.Fixed && joint.Type <= global::Liberty.Engine.Scene.JointType.Spherical)
        {
            point = EngineHost.Engine.GetOrientation(instance) * joint.ChildPoint;
            point = EngineHost.Engine.GetPosition(instance) + point;
            axis = EngineHost.Engine.GetOrientation(parent) * joint.ParentPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = point - EngineHost.Engine.GetPosition(instance);
            length = away.Magnitude();
            if (length != 0.0f)
            {
                away *= 1.0f / length;
            }
        }
        else
        {
            point = EngineHost.Engine.GetPosition(instance);
            axis = EngineHost.Engine.GetOrientation(parent) * joint.ChildPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = -axis;
        }
    }
}
