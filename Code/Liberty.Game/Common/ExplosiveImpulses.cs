namespace Liberty.Game.Common;

public static class ExplosiveImpulses
{
    public static void Compute(int instance, ref Vector away, ref Vector axis, ref Vector point)
    {
        int parent = EngineHost.Engine.GetInstanceParent(instance);
        global::Liberty.Engine.Scene.JointInfo? joint = EngineHost.Engine.GetJointInfo(instance);
        if (joint.Value.Type > global::Liberty.Engine.Scene.JointType.Fixed && joint.Value.Type <= global::Liberty.Engine.Scene.JointType.Spherical)
        {
            point = EngineHost.Engine.GetOrientation(instance) * joint.Value.ChildPoint;
            point = EngineHost.Engine.GetPosition(instance) + point;
            axis = EngineHost.Engine.GetOrientation(parent) * joint.Value.ParentPoint;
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
            axis = EngineHost.Engine.GetOrientation(parent) * joint.Value.ChildPoint;
            float length = axis.Magnitude();
            if (length != 0.0f)
            {
                axis *= 1.0f / length;
            }
            away = -axis;
        }
    }
}
