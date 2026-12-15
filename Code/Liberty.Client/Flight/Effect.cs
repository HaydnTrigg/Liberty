using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public abstract class Effect
{
    public abstract float GetSphere(ref Vector center);

    public abstract bool IsActive();

    public abstract bool UpdateVisibility(float seconds, global::Liberty.Engine.Cameras.IRenderCamera camera);

    public abstract bool Update(float seconds, global::Liberty.Engine.Cameras.IRenderCamera camera);

    public abstract void Draw(global::Liberty.Engine.Cameras.IRenderCamera camera);

    public void Show()
    {
        ShownThisFrame = true;
        AddToKindList();
    }

    public void SetTransform(in Transform transform)
    {
        Transform = transform;
    }

    public void SetVelocity(in Vector velocity)
    {
        Velocity = velocity;
    }

    public VisualEffectArchetype? Look;
    public bool ShownThisFrame;
    public bool Stopped;
    public float Priority;
    public Transform Transform = Transform.Identity;
    public int AttachedInstance;
    public Watcher<SpaceObject> Owner = new();
    public Vector Velocity;
    public int ReferenceCount;
    public EffectType Kind;
    public EffectLink Link = new();

    public Effect(EffectType kind)
    {
        Look = null;
        ShownThisFrame = false;
        Stopped = false;
        Priority = 1.0f;
        AttachedInstance = -1;
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
        ReferenceCount = 1;
        this.Kind = kind;
    }

    protected virtual void Destruct()
    {
        Owner.Delete();
    }

    public void Delete() => Destruct();

    public void AddReference()
    {
        ++ReferenceCount;
    }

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
            EffectTypeInfo? effectType = EffectTypes.Get(Kind);
            if (effectType != null)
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

    public bool Visible(global::Liberty.Engine.Cameras.IRenderCamera camera)
    {
        Vector center = default;
        float radius = GetSphere(ref center);
        Vector view = camera.InverseTransform.RotateTranslate(center);
        return camera.ObjectVisibility(view, radius) >= global::Liberty.Engine.Cameras.Visibility.PartiallyVisible;
    }

    public virtual void Stop()
    {
        StopOwn();
    }

    public void StopOwn()
    {
        AddToKindList();
        Detach();
        Stopped = true;
    }

    public virtual void SetStrength(float strength)
    {
    }

    public void Attach(SpaceObject? @object, int engineInstance, in Transform transform)
    {
        Owner.CopyFrom(@object);
        AttachedInstance = engineInstance;
        Transform = transform;
        Velocity = new Vector(0.0f, 0.0f, 0.0f);
    }

    public void SetOwner(ClientGameObject? @object)
    {
        Owner.Set(@object);
    }

    public void Detach()
    {
        if (AttachedInstance == -1)
        {
            return;
        }
        if (Owner.Get() == null)
        {
            AttachedInstance = -1;
            StopOwn();
            return;
        }

        GameObject? @object = (GameObject?)EngineHost.Engine.GetUserObject(AttachedInstance);
        if (@object != null)
        {
            Velocity = @object.GetVelocity();
        }
        else
        {
            Velocity = new Vector(0.0f, 0.0f, 0.0f);
        }
        Transform world = Transform.Identity;
        GetWorldTransform(ref world);
        AttachedInstance = -1;
        Transform = world;
    }

    public void GetWorldTransform(ref Transform world)
    {
        if (Owner.Get() != null && AttachedInstance != -1)
        {
            world = EngineHost.Engine.GetTransform(AttachedInstance) * Transform;
        }
        else
        {
            world = Transform;
        }
    }

    public Transform GetWorldTransform()
    {
        if (Owner.Get() != null && AttachedInstance != -1)
        {
            return EngineHost.Engine.GetTransform(AttachedInstance) * Transform;
        }
        return Transform;
    }
}
