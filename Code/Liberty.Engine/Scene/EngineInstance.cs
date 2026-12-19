using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Engine.Scene;

public sealed class EngineInstance
{
    private const float DirtyRadius = -1.0f;

    private Transform _jointTransform = Transform.Identity;
    private float _boundingSphereRadius = DirtyRadius;
    private Vector _boundingSphereCenter;
    private object?[] _slots = [];

    private readonly SceneEngine _engine;
    private IInstanceHandler _handler;

    internal EngineInstance(SceneEngine engine, int id, EngineArchetype archetype, IInstanceHandler handler)
    {
        _engine = engine;
        Id = id;
        Archetype = archetype;
        _handler = handler;
    }

    public int Id { get; }

    public IInstanceHandler Handler
    {
        get => _handler;
        set
        {
            if (IsDestroyed || value == _handler)
            {
                return;
            }
            value.InitializeInstance(this);
            value.SetTransform(_handler.GetTransform());
            value.Bounds = _handler.Bounds;
            _handler.DestroyInstance();
            _handler = value;
        }
    }

    public EngineArchetype Archetype { get; }

    public EngineArchetype? RootArchetype { get; internal set; }

    public ArchetypePart? Part { get; internal set; }

    public EngineInstance? Parent { get; private set; }

    public EngineInstance? Next { get; private set; }

    public EngineInstance? Previous { get; private set; }

    public EngineInstance? FirstChild { get; private set; }

    public EngineInstance? LastChild { get; private set; }

    public InstanceJoint Joint { get; } = new();

    public bool IsDestroyed { get; private set; }

    public event Action<EngineInstance>? Destroyed;

    public Vector Position
    {
        get => Handler.GetPosition();
        set => Handler.SetPosition(value);
    }

    public Matrix3 Orientation
    {
        get => Handler.GetOrientation();
        set => Handler.SetOrientation(value);
    }

    public Transform Transform
    {
        get => Handler.GetTransform();
        set => Handler.SetTransform(value);
    }

    public EngineInstance Root
    {
        get
        {
            EngineInstance root = this;
            while (root.Parent != null)
            {
                root = root.Parent;
            }
            return root;
        }
    }

    public PartName PartName => RootArchetype == null || Part == null ? new PartName(null, 0) : new PartName(Part.Name, Part.Crc);

    public JointInfo? JointInfo => Parent == null ? null : Joint.Info;

    public ChildWalk Children => new(this, recurse: false);

    public ChildWalk Descendants => new(this, recurse: true);

    public bool TryGet<T>(ComponentSlot<T> slot, [MaybeNullWhen(false)] out T value) => slot.TryGet(_slots, out value);

    public void Set<T>(ComponentSlot<T> slot, T value) => slot.Set(ref _slots, value);

    public void Clear(ComponentSlot slot) => slot.Clear(_slots);

    public static EngineInstance? Live(EngineInstance? instance) => instance is { IsDestroyed: false } ? instance : null;

    public void Destroy() => _engine.Destroy(this);

    public bool Attach(EngineInstance? child, in JointInfo info)
    {
        if (IsDestroyed)
        {
            return false;
        }
        if (child is not { IsDestroyed: false })
        {
            Log.Warning($"EngineInstance.Attach: Failing to connect {Id} <- {child?.Id ?? -1}, invalid instances.");
            return false;
        }
        if (child.Parent != null)
        {
            Log.Warning($"EngineInstance.Attach: Failing to connect {Id} <- {child.Id}, child already has a parent.");
            return false;
        }
        AddChild(child, info);
        child.UpdateJoints();
        return true;
    }

    public bool Detach()
    {
        if (IsDestroyed || Parent == null)
        {
            Log.Warning($"EngineInstance.Detach: Failing to disconnect {Id}, {(IsDestroyed ? "destroyed" : "not connected")}.");
            return false;
        }
        Parent.RemoveChild(this);
        return true;
    }

    public bool GetJointState(Span<float> state)
    {
        if (Parent == null)
        {
            return false;
        }
        Joint.GetStateVector(state);
        return true;
    }

    public bool SetJointState(ReadOnlySpan<float> state)
    {
        if (Parent == null)
        {
            return false;
        }
        Joint.SetStateVector(state);
        return true;
    }

    public void SetBoundingSphere(float radius, in Vector center, bool recurse = true) => ApplyBoundingSphere(radius, center, !recurse);

    public void GetBoundingSphere(out float radius, out Vector center, bool recurse = true) => ComputeBoundingSphere(recurse, out radius, out center);

    internal void MarkDestroyed()
    {
        IsDestroyed = true;
        Action<EngineInstance>? destroyed = Destroyed;
        Destroyed = null;
        destroyed?.Invoke(this);
    }

    public struct ChildWalk
    {
        private readonly EngineInstance _parent;
        private readonly bool _recurse;
        private EngineInstance? _current;
        private bool _started;

        internal ChildWalk(EngineInstance parent, bool recurse)
        {
            _parent = parent;
            _recurse = recurse;
            _current = null;
            _started = false;
        }

        public readonly ChildWalk GetEnumerator() => this;

        public readonly EngineInstance Current => _current!;

        public bool MoveNext()
        {
            if (!_started)
            {
                _started = true;
                _current = _parent.FirstChild;
                return _current != null;
            }
            if (_current == null)
            {
                return false;
            }
            if (!_recurse)
            {
                _current = _current.Next;
                return _current != null;
            }
            if (_current.FirstChild != null)
            {
                _current = _current.FirstChild;
                return true;
            }
            EngineInstance? step = _current;
            do
            {
                if (step.Next != null)
                {
                    _current = step.Next;
                    return true;
                }
                step = step.Parent;
            }
            while (step != null && step != _parent);
            _current = null;
            return false;
        }
    }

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

    internal void ApplyBoundingSphere(float radius, in Vector center, bool dontRecurse)
    {
        if (dontRecurse)
        {
            Handler.Bounds = new(radius, center);
        }
        else
        {
            _boundingSphereRadius = radius;
            _boundingSphereCenter = center;
        }

        SetDirtyBoundingSphere(dontRecurse);
    }

    internal void SetDirtyBoundingSphere(bool dirtySelfAlso)
    {
        EngineInstance? instance = dirtySelfAlso ? this : Parent;

        while (instance != null && instance._boundingSphereRadius != DirtyRadius)
        {
            instance._boundingSphereRadius = DirtyRadius;
            instance = instance.Parent;
        }
    }

    internal void ComputeBoundingSphere(bool recursive, out float radius, out Vector center)
    {
        if (!recursive)
        {
            (radius, center) = Handler.Bounds;
            return;
        }

        if (_boundingSphereRadius > 0.0f)
        {
            radius = _boundingSphereRadius;
            center = _boundingSphereCenter;
            return;
        }

        Transform rootTransform = Handler.GetTransform();

        (float rootRadius, Vector rootCenter) = Handler.Bounds;

        rootCenter = rootTransform * rootCenter;

        float minX = rootCenter.X - rootRadius;
        float maxX = rootCenter.X + rootRadius;
        float minY = rootCenter.Y - rootRadius;
        float maxY = rootCenter.Y + rootRadius;
        float minZ = rootCenter.Z - rootRadius;
        float maxZ = rootCenter.Z + rootRadius;

        for (EngineInstance? child = FirstChild; child != null; child = child.Next)
        {
            Transform childTransform = child.Handler.GetTransform();

            child.ComputeBoundingSphere(true, out float childRadius, out Vector childCenter);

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
            Transform childTransform = child.Handler.GetTransform();

            child.ComputeBoundingSphere(true, out float childRadius, out Vector childCenter);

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

    public void UpdateJoints()
    {
        if (!IsDestroyed)
        {
            UpdateJointsAbove();
            UpdateJointsBelow();
        }
    }

    public void UpdateBranch()
    {
        if (!IsDestroyed)
        {
            UpdateJoint();
            UpdateJointsBelow();
        }
    }

    internal void UpdateJointsAbove()
    {
        if (Parent != null)
        {
            Parent.UpdateJointsAbove();
            UpdateJoint();
        }
    }

    private void UpdateJointsBelow()
    {
        for (EngineInstance? child = FirstChild; child != null; child = child.Next)
        {
            child.UpdateJoint();
            child.UpdateJointsBelow();
        }
    }

    internal void UpdateJoint()
    {
        if (Parent != null)
        {
            bool changed = Joint.GetTransform(ref _jointTransform, false);

            Transform parentTransform = Parent.Handler.GetTransform();

            Handler.SetTransform(parentTransform * _jointTransform);

            if (changed)
            {
                SetDirtyBoundingSphere(true);

                if (Handler.JointChanged())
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
            if (child.Handler.JointChanged())
            {
                JointsChangedBelow(child);
            }
        }
    }

    private static float Min(float left, float right) => right < left ? right : left;

    private static float Max(float left, float right) => left < right ? right : left;
}
