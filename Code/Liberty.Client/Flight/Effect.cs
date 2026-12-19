using System;
using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public abstract class Effect
{
    public abstract float GetSphere(ref Vector center);

    public abstract bool IsActive();

    public abstract bool UpdateVisibility(float seconds, IRenderCamera camera);

    public abstract bool Update(float seconds, IRenderCamera camera);

    public abstract void Draw(IRenderCamera camera);

    public void Show()
    {
        ShownThisFrame = true;
        AddToKindList();
    }

    public void SetTransform(in Transform transform) => Transform = transform;

    public void SetVelocity(in Vector velocity) => Velocity = velocity;

    public VisualEffectArchetype? Look;
    public bool ShownThisFrame;
    public bool Stopped;
    public float Priority;
    public Transform Transform = Transform.Identity;
    public EngineInstance? AttachedInstance { get; private set; }
    public readonly Watcher<SpaceObject> Owner = new();
    public Vector Velocity;
    public int ReferenceCount;
    public EffectType Kind;
    public readonly EffectLink Link = new();

    public Effect(EffectType kind)
    {
        Priority = 1.0f;
        ReferenceCount = 1;
        this.Kind = kind;
    }

    public virtual void Delete()
    {
        Owner.Delete();
        SetAttachedInstance(null);
    }

    public void AddReference() => ++ReferenceCount;

    public void Release()
    {
        int left = --ReferenceCount;
        if (left <= 0)
        {
            Delete();
        }
    }

    public virtual bool StartEffect(EffectArchetype? archetype)
    {
        if (archetype != null)
        {
            if (Kind == EffectType.None)
            {
                Kind = archetype.EffectType;
            }
            if (EffectTypes.Get(Kind) is { } effectType)
            {
                Priority = effectType.Priority;
            }
        }
        return true;
    }

    public void AddToKindList()
    {
        if (Link.Effect == null && !Stopped)
        {
            Link.Effect = this;
            EffectSystem.s_lists[(int)Kind].Append(Link);
            AddReference();
        }
    }

    public bool Visible(IRenderCamera camera)
    {
        Vector center = default;
        float radius = GetSphere(ref center);
        Vector view = camera.InverseTransform.RotateTranslate(center);
        return camera.ObjectVisibility(view, radius) >= Visibility.PartiallyVisible;
    }

    public virtual void Stop() => StopOwn();

    public void StopOwn()
    {
        AddToKindList();
        Detach();
        Stopped = true;
    }

    public virtual void SetStrength(float strength)
    {
    }

    public void Attach(SpaceObject? @object, EngineInstance? engineInstance, in Transform transform)
    {
        Owner.CopyFrom(@object);
        SetAttachedInstance(engineInstance);
        Transform = transform;
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void SetOwner(ClientGameObject? @object) => Owner.Set(@object);

    public void Detach()
    {
        if (AttachedInstance == null)
        {
            return;
        }
        if (Owner.Get() == null)
        {
            SetAttachedInstance(null);
            StopOwn();
            return;
        }

        if (AttachedInstance.Owner is { } @object)
        {
            Velocity = @object.GetVelocity();
        }
        else
        {
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
        }
        Transform world = GetWorldTransform();
        SetAttachedInstance(null);
        Transform = world;
    }

    public void GetWorldTransform(ref Transform world) => world = GetWorldTransform();

    public Transform GetWorldTransform()
    {
        if (Owner.Get() != null && AttachedInstance != null)
        {
            return AttachedInstance.Transform * Transform;
        }
        return Transform;
    }

    private void SetAttachedInstance(EngineInstance? instance)
    {
        AttachedInstance?.Destroyed -= AttachedInstanceDestroyedHandler;
        AttachedInstance = EngineInstance.Live(instance);
        AttachedInstance?.Destroyed += AttachedInstanceDestroyedHandler;
    }

    private Action<EngineInstance>? _attachedInstanceDestroyed;

    private Action<EngineInstance> AttachedInstanceDestroyedHandler => _attachedInstanceDestroyed ??= AttachedInstanceDestroyed;

    private void AttachedInstanceDestroyed(EngineInstance instance)
    {
        if (Owner.Get() == null)
        {
            Stopped = true;
        }
        Transform = GetWorldTransform();
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
        AttachedInstance = null;
    }
}
