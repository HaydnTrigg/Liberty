using System;
using Liberty.Client.Common;
using Liberty.Engine.Scene;
using Liberty.Rendering.Alchemy;

namespace Liberty.Client.Bases;

public class EngineEffect
{
    public virtual void Delete()
    {
        Effect.Stop();
        Instance = null;
    }

    public void SetSparam(float sparam) => Effect.Effect?.SetParameter(sparam);

    public void Finish()
    {
        Effect.Effect?.RemoveEmitters();
        Finishing = true;
        Lifetime = 0.0f;
    }

    public readonly AlchemyEffect Effect = new();

    public EngineInstance? Instance
    {
        get => _instance;
        set
        {
            _instance?.Destroyed -= InstanceDestroyedHandler;
            _instance = EngineInstance.Live(value);
            _instance?.Destroyed += InstanceDestroyedHandler;
        }
    }

    private EngineInstance? _instance;

    public readonly Csys Frame = new();

    public bool Finishing;

    public float Lifetime;

    public void Start(ArchetypeId engine, float time, EngineInstance? part, in Vector position, in Matrix3 orientation)
    {
        Effect.Stop();
        Instance = part;
        Finishing = false;
        Lifetime = 0.0f;
        Frame.Orientation = orientation;
        Frame.Position = position;

        Archetype.Equipment equipment = Archetype.RequireEquipment(engine);
        if (equipment.GetClassType() == Archetype.ClassType.Engine)
        {
            IdString flame = equipment.RequireClientObject<ArchetypeClient.Engine>().FlameEffect;
            if (!flame.IsEmpty())
            {
                if (EffectArchetype.Find(flame.Id) is { } effectArchetype)
                {
                    if (Effect.Start(effectArchetype.VisualEffect))
                    {
                        Finishing = false;
                        Lifetime = time;
                    }
                }
                else
                {
                    Log.Error($"Cannot load engine flame effect ID={flame.Id}, name={flame.GetString()}");
                }
            }
        }
        Update(0.0f);
    }

    public void Update(float deltaTime)
    {
        if (Effect.Effect is not { } effect)
        {
            return;
        }

        Transform transform = (Instance?.Transform ?? Transform.Identity) * Frame.GetTransform();
        effect.SetTransform(FxTransformSelector.World, transform);
        effect.UpdateTransforms();
        effect.Update(deltaTime);
        if (!Finishing)
        {
            if (Lifetime >= 0.0f)
            {
                Lifetime -= deltaTime;
                if (Lifetime <= 0.0f)
                {
                    Finish();
                }
            }
        }
        else if (!effect.HasAppearances())
        {
            Effect.Stop();
        }
    }

    private Action<EngineInstance>? _instanceDestroyed;

    private Action<EngineInstance> InstanceDestroyedHandler => _instanceDestroyed ??= InstanceDestroyed;

    private void InstanceDestroyed(EngineInstance instance)
    {
        Frame.SetTransform(instance.Transform * Frame.GetTransform());
        _instance = null;
    }
}
