using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene;

public sealed class EngineInstance
{
    private const float DirtyRadius = -1.0f;

    private Transform _jointTransform = Transform.Identity;
    private float _boundingSphereRadius = DirtyRadius;
    private Vector _boundingSphereCenter;

    internal EngineInstance(int id, EngineArchetype archetype, IInstanceHandler handler)
    {
        Id = id;
        Archetype = archetype;
        Handler = handler;
    }

    public int Id { get; }

    public IInstanceHandler Handler { get; internal set; }

    public EngineArchetype Archetype { get; }

    public EngineArchetype? RootArchetype { get; internal set; }

    public ArchetypePart? Part { get; internal set; }

    public EngineInstance? Parent { get; private set; }

    public EngineInstance? Next { get; private set; }

    public EngineInstance? Previous { get; private set; }

    public EngineInstance? FirstChild { get; private set; }

    public EngineInstance? LastChild { get; private set; }

    public nint UserData { get; set; }

    public IInstanceUserObject? UserObject { get; set; }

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

        child.Parent = this;

        SetDirtyBoundingSphere(true);

        return true;
    }

    internal void RemoveChild(EngineInstance child)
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

        child.Parent = null;
        child.Next = null;
        child.Previous = null;
    }

    internal void SetBoundingSphere(float radius, in Vector center, bool dontRecurse)
    {
        if (dontRecurse)
        {
            Handler.SetCenteredRadius(Id, radius, center);
        }
        else
        {
            _boundingSphereRadius = radius;
            _boundingSphereCenter = center;
        }

        SetDirtyBoundingSphere(dontRecurse);
    }

    internal void GetCenteredRadius(out float radius, out Vector center) => Handler.GetCenteredRadius(Id, out radius, out center);

    internal void SetDirtyBoundingSphere(bool dirtySelfAlso)
    {
        EngineInstance? instance = dirtySelfAlso ? this : Parent;

        while (instance != null && instance._boundingSphereRadius != DirtyRadius)
        {
            instance._boundingSphereRadius = DirtyRadius;
            instance = instance.Parent;
        }
    }

    internal void GetBoundingSphere(bool recursive, out float radius, out Vector center)
    {
        if (!recursive)
        {
            GetCenteredRadius(out radius, out center);
            return;
        }

        if (_boundingSphereRadius > 0.0f)
        {
            radius = _boundingSphereRadius;
            center = _boundingSphereCenter;
            return;
        }

        Transform rootTransform = Handler.GetTransform(Id);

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
            Transform childTransform = child.Handler.GetTransform(child.Id);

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
            Transform childTransform = child.Handler.GetTransform(child.Id);

            child.GetBoundingSphere(true, out float childRadius, out Vector childCenter);

            childRadius += ((childTransform * childCenter) - compoundCenter).Magnitude();

            if (childRadius > compoundRadius)
            {
                compoundRadius = childRadius;
            }
        }

        compoundCenter = rootTransform.InverseRotateTranslate(compoundCenter);

        radius = _boundingSphereRadius = compoundRadius;
        center = _boundingSphereCenter = compoundCenter;
    }

    internal void UpdateJoint()
    {
        if (Parent != null)
        {
            bool changed = Joint.GetTransform(ref _jointTransform, false);

            Transform parentTransform = Parent.Handler.GetTransform(Parent.Id);

            Handler.SetTransform(Id, parentTransform * _jointTransform);

            if (changed)
            {
                SetDirtyBoundingSphere(true);

                if (Handler.JointChanged(Id))
                {
                    JointsChangedBelow(this);
                }
            }
        }
    }

    private static void JointsChangedBelow(EngineInstance instance)
    {
        for (EngineInstance? child = instance.FirstChild; child != null; child = child.Next)
        {
            if (child.Handler.JointChanged(child.Id))
            {
                JointsChangedBelow(child);
            }
        }
    }

    private static float Min(float left, float right) => right < left ? right : left;

    private static float Max(float left, float right) => left < right ? right : left;
}
