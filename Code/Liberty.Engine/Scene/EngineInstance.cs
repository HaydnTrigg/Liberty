using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public sealed class EngineInstance
{
    private const float DirtyRadius = -1.0f;

    private Transform jointTransform = Transform.Identity;
    private float boundingSphereRadius = DirtyRadius;
    private Vector boundingSphereCenter;

    internal EngineInstance(int id, EngineArchetype archetype)
    {
        Id = id;
        Archetype = archetype;
    }

    public int Id { get; }

    internal bool HasLocalHandler { get; set; }

    public IInstanceHandler? Handler { get; internal set; }

    public EngineArchetype Archetype { get; }

    public EngineArchetype? RootArchetype { get; internal set; }

    public ArchetypePart? Part { get; internal set; }

    public EngineInstance? Parent { get; private set; }

    public EngineInstance? Next { get; private set; }

    public EngineInstance? Previous { get; private set; }

    public EngineInstance? FirstChild { get; private set; }

    public EngineInstance? LastChild { get; private set; }

    public int ChildCount { get; private set; }

    public nint UserData { get; set; }

    public object? UserObject { get; set; }

    public InstanceJoint Joint { get; } = new();

    internal bool AddChild(EngineInstance child, in JointInfo info)
    {
        child.Joint.SetInfo(info);

        child.Previous = LastChild;
        child.Next = null;
        if (LastChild == null)
        {
            FirstChild = child;
        }
        else
        {
            LastChild.Next = child;
        }
        LastChild = child;
        ChildCount++;

        child.Parent = this;

        SetDirtyBoundingSphere(true);

        return true;
    }

    internal bool RemoveChild(EngineInstance child)
    {
        if (child.Previous == null)
        {
            FirstChild = child.Next;
        }
        else
        {
            child.Previous.Next = child.Next;
        }
        if (child.Next == null)
        {
            LastChild = child.Previous;
        }
        else
        {
            child.Next.Previous = child.Previous;
        }
        ChildCount--;

        child.Parent = null;
        child.Next = null;
        child.Previous = null;

        return true;
    }

    internal void SetBoundingSphere(float radius, in Vector center, bool dontRecurse)
    {
        if (dontRecurse)
        {
            Handler!.SetCenteredRadius(Id, radius, center);
        }
        else
        {
            boundingSphereRadius = radius;
            boundingSphereCenter = center;
        }

        SetDirtyBoundingSphere(dontRecurse);
    }

    internal void GetCenteredRadius(out float radius, out Vector center) => Handler!.GetCenteredRadius(Id, out radius, out center);

    internal bool SetDirtyBoundingSphere(bool dirtySelfAlso)
    {
        EngineInstance? instance = dirtySelfAlso ? this : Parent;

        while (instance != null && instance.boundingSphereRadius != DirtyRadius)
        {
            instance.boundingSphereRadius = DirtyRadius;
            instance = instance.Parent;
        }
        return true;
    }

    internal bool GetBoundingSphere(bool recursive, out float radius, out Vector center)
    {
        if (!recursive)
        {
            GetCenteredRadius(out radius, out center);
            return true;
        }

        if (boundingSphereRadius > 0.0f)
        {
            radius = boundingSphereRadius;
            center = boundingSphereCenter;
            return true;
        }

        Transform rootTransform = Handler!.GetTransform(Id);

        GetCenteredRadius(out float rootRadius, out Vector rootCenter);

        rootCenter = rootTransform * rootCenter;

        float minX = rootCenter.X - rootRadius;
        float maxX = rootCenter.X + rootRadius;
        float minY = rootCenter.Y - rootRadius;
        float maxY = rootCenter.Y + rootRadius;
        float minZ = rootCenter.Z - rootRadius;
        float maxZ = rootCenter.Z + rootRadius;

        for (EngineInstance? child = FirstChild; child != null; child = child.Next)
        {
            Transform childTransform = child.Handler!.GetTransform(child.Id);

            child.GetBoundingSphere(true, out float childRadius, out Vector childCenter);

            childCenter = childTransform * childCenter;

            minX = Min(minX, childCenter.X - childRadius);
            maxX = Max(maxX, childCenter.X + childRadius);

            minY = Min(minY, childCenter.Y - childRadius);
            maxY = Max(maxY, childCenter.Y + childRadius);

            minZ = Min(minZ, childCenter.Z - childRadius);
            maxZ = Max(maxZ, childCenter.Z + childRadius);
        }

        Vector compoundCenter = 0.5f * new Vector(maxX + minX, maxY + minY, maxZ + minZ);
        float compoundRadius = 0.5f * Max(Max(maxX - minX, maxY - minY), maxZ - minZ);

        float rootReach = (compoundCenter - rootCenter).Magnitude() + rootRadius;
        if (rootReach > compoundRadius)
        {
            compoundRadius = rootReach;
        }

        for (EngineInstance? child = FirstChild; child != null; child = child.Next)
        {
            Transform childTransform = child.Handler!.GetTransform(child.Id);

            child.GetBoundingSphere(true, out float childRadius, out Vector childCenter);

            childRadius += ((childTransform * childCenter) - compoundCenter).Magnitude();

            if (childRadius > compoundRadius)
            {
                compoundRadius = childRadius;
            }
        }

        compoundCenter = rootTransform.InverseRotateTranslate(compoundCenter);

        radius = boundingSphereRadius = compoundRadius;
        center = boundingSphereCenter = compoundCenter;
        return true;
    }

    internal bool UpdateJoint()
    {
        if (Parent != null)
        {
            bool changed = Joint.GetTransform(ref jointTransform, false);

            Transform parentTransform = Parent.Handler!.GetTransform(Parent.Id);

            Handler!.SetTransform(Id, parentTransform * jointTransform);

            if (changed)
            {
                SetDirtyBoundingSphere(true);

                if (Handler.JointChanged(Id))
                {
                    JointsChangedBelow(this);
                }
            }
        }
        return false;
    }

    private static void JointsChangedBelow(EngineInstance instance)
    {
        for (EngineInstance? child = instance.FirstChild; child != null; child = child.Next)
        {
            if (child.Handler!.JointChanged(child.Id))
            {
                JointsChangedBelow(child);
            }
        }
    }

    private static float Min(float a, float b) => b < a ? b : a;

    private static float Max(float a, float b) => a < b ? b : a;
}
