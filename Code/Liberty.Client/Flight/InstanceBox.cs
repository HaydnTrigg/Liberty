using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class InstanceBox
{
    public void Set(EngineInstance? instance, in Transform frame, bool shields)
    {
        Vector center = default;
        float radius = GetInstanceSphere(instance, ref center);
        Min = frame.InverseRotateTranslate(center) - new Vector(radius, radius, radius);
        Max = frame.InverseRotateTranslate(center) + new Vector(radius, radius, radius);
        AddChildren(instance, frame, shields);
    }

    public float GetInstanceSphere(EngineInstance? instance, ref Vector center)
    {
        float radius = -1.0f;
        center = default;
        EngineInstance? live = EngineInstance.Live(instance);
        live?.GetBoundingSphere(out radius, out center);
        center = (live?.Transform ?? Transform.Identity).RotateTranslate(center);
        return radius;
    }

    public Vector GetCenter() => (Min + Max) * 0.5f;

    public void GetSphere(ref Vector center) => center = GetCenter();

    public ref readonly Vector GetMax() => ref Max;

    public ref readonly Vector GetMin() => ref Min;

    public Vector Max;
    public Vector Min;

    public void AddChildren(EngineInstance? parent, in Transform frame, bool shields)
    {
        if (parent == null)
        {
            return;
        }
        foreach (EngineInstance child in parent.Children)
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

    public bool IsShieldPart(EngineInstance instance)
    {
        GameObject @object = Hierarchy.RequireObject(instance);
        return @object.IsShieldPart(@object.InstanceToPart(instance));
    }
}
