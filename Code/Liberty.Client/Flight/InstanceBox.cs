namespace Liberty.Client.Flight;

public class InstanceBox
{
    public void Set(int instance, in Transform frame, bool shields)
    {
        Vector center = default;
        float radius = GetInstanceSphere(instance, ref center);
        Min = frame.InverseRotateTranslate(center) - new Vector(radius, radius, radius);
        Max = frame.InverseRotateTranslate(center) + new Vector(radius, radius, radius);
        AddChildren(instance, frame, shields);
    }

    public float GetInstanceSphere(int instance, ref Vector center)
    {
        float radius = 0.0f;
        EngineHost.Engine.GetInstanceBoundingSphere(instance, global::Liberty.Engine.Scene.EngineFlags.None, out radius, out center);
        center = EngineHost.Engine.GetTransform(instance).RotateTranslate(center);
        return radius;
    }

    public Vector GetCenter()
    {
        return (Min + Max) * 0.5f;
    }

    public void GetSphere(ref Vector center)
    {
        center = GetCenter();
    }

    public ref readonly Vector GetMax()
    {
        return ref Max;
    }

    public ref readonly Vector GetMin()
    {
        return ref Min;
    }

    public Vector Max;
    public Vector Min;

    public void AddChildren(int parent, in Transform frame, bool shields)
    {
        int child = global::Liberty.Engine.Scene.SceneEngine.InvalidIndex;
        while ((child = EngineHost.Engine.GetInstanceChildNext(parent, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child)) != global::Liberty.Engine.Scene.SceneEngine.InvalidIndex)
        {
            if (!shields && IsShieldPart(child))
            {
                continue;
            }

            Vector center = default;
            float radius = GetInstanceSphere(child, ref center);
            Vector inner = frame.InverseRotateTranslate(center);

            Vector low = inner - new Vector(radius, radius, radius);
            if (low.X < Min.X)
            {
                Min.X = low.X;
            }
            if (low.Y < Min.Y)
            {
                Min.Y = low.Y;
            }
            if (low.Z < Min.Z)
            {
                Min.Z = low.Z;
            }

            Vector high = inner + new Vector(radius, radius, radius);
            if (high.X > Max.X)
            {
                Max.X = high.X;
            }
            if (high.Y > Max.Y)
            {
                Max.Y = high.Y;
            }
            if (high.Z > Max.Z)
            {
                Max.Z = high.Z;
            }

            AddChildren(child, frame, shields);
        }
    }

    public bool IsShieldPart(int instance)
    {
        GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(instance);
        return @object!.IsShieldPart(@object.InstanceToPart(instance));
    }
}
