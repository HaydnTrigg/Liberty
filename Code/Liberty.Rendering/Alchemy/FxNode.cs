using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public class FxNode
{
    private int _references = 1;
    private FxNodeProperties? _properties;

    internal AlchemyRenderer _renderer = null!;
    internal FxNodeFlags _flags;
    internal FxNode? _parent;
    internal FxNode? _firstChild;
    internal FxNode? _previousSibling;
    internal FxNode? _nextSibling;
    internal Transform _local = Transform.Identity;
    internal Transform _world = Transform.Identity;
    internal float _age;
    internal float _lifeSpan = 100.0f;
    internal float _parameter;
    internal float _intensity = 1.0f;

    public virtual int ClassId => 400;

    public string? ClassName => Properties.ClassName;

    public string? Name => Properties.Name;

    public bool IsDetached => (_flags & FxNodeFlags.Detached) != 0;

    internal FxNodeProperties Properties => _properties!;

    internal virtual FxNodeProperties CreateProperties() => new();

    internal void Initialize(AlchemyRenderer owner, string? className)
    {
        _renderer = owner;
        _properties = CreateProperties();
        if (className == null)
        {
            Log.Warning("you should set DACOMDESC for create FxNode\n");
        }
        else
        {
            _properties.ClassName = className;
        }
        _lifeSpan = _properties.LifeSpan;
    }

    internal virtual FxNode Clone() => CloneInto(new FxNode());

    internal TNode CloneInto<TNode>(TNode node) where TNode : FxNode
    {
        node._renderer = _renderer;
        node._properties = _properties;
        node._lifeSpan = Properties.LifeSpan;
        return node;
    }

    internal void AddReference() => _references++;

    public void Release()
    {
        if (--_references == 0)
        {
            Destroy();
        }
    }

    internal virtual void Destroy()
    {
    }

    internal void Advance(float seconds)
    {
        _age += seconds;
        if (_age > _lifeSpan)
        {
            _flags |= FxNodeFlags.Expired;
        }
    }

    public virtual void UpdateTransform(in Transform parentTransform)
    {
        if ((_flags & FxNodeFlags.WorldSet) != 0)
        {
            _flags &= ~FxNodeFlags.WorldSet;
            return;
        }
        bool animated = !Properties.Transform.IsIdentity;
        if ((_flags & FxNodeFlags.LocalSet) != 0)
        {
            if (!animated)
            {
                _world = parentTransform * _local;
            }
            else
            {
                Transform animation = Properties.Transform.Sample(_parameter, _age);
                _world = parentTransform * _local;
                _world = _world * animation;
            }
        }
        else if (!animated)
        {
            _local = Transform.Identity;
            _world = parentTransform;
        }
        else
        {
            _local = Properties.Transform.Sample(_parameter, _age);
            _world = parentTransform * _local;
        }
    }

    public virtual void Update(float seconds) => Advance(seconds);

    public virtual void Draw()
    {
    }

    public virtual void SetFlags(FxNodeFlags value) => _flags = value;

    public void SetTransform(FxTransformSelector selector, in Transform transform)
    {
        if (selector == FxTransformSelector.World)
        {
            _world = transform;
            _flags |= FxNodeFlags.WorldSet;
        }
        else
        {
            _local = transform;
            _flags |= FxNodeFlags.LocalSet;
        }
    }

    public Transform GetRelativeTransform(FxNode reference) => reference._world.GeneralInverse() * _world;

    public virtual void SetParameter(float value) => _parameter = value;

    public virtual void SetIntensity(float value) => _intensity = value;

    public virtual bool GetBoundingSphere(out FxSphere sphere)
    {
        sphere = default;
        return false;
    }
}
