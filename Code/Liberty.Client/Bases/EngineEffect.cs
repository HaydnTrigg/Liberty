using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class EngineEffect
{
    protected virtual void Destruct()
    {
        Effect.Stop();
    }

    public void Delete() => Destruct();

    public void SetSparam(float sparam)
    {
        if (Effect.Effect != null)
        {
            Effect.Effect.SetParameter(sparam);
        }
    }

    public void Finish()
    {
        if (Effect.Effect != null)
        {
            Effect.Effect.RemoveNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Emitter);
        }
        Finishing = true;
        Lifetime = 0.0f;
    }

    public AlchemyEffect Effect = new();

    public int Instance = -1;

    public Csys Frame = new();

    public bool Finishing = false;

    public float Lifetime = 0.0f;

    public void Start(uint engine, float time, int part, in Vector position, in Matrix3 orientation)
    {
        Effect.Stop();
        Instance = part;
        Finishing = false;
        Lifetime = 0.0f;
        Frame.Orientation = orientation;
        Frame.Position = position;

        Archetype.Equipment? equipment = Archetype.GetEquipment(engine);
        if (equipment.GetClassType() == Archetype.ClassType.Engine)
        {
            IdString flame = ((ArchetypeClient.Engine)equipment.ClientObject).FlameEffect;
            if (!flame.IsEmpty())
            {
                EffectArchetype? effectArchetype = EffectArchetype.Find(flame.Id);
                if (effectArchetype != null)
                {
                    if (Effect.Start(effectArchetype.VisualEffect))
                    {
                        Finishing = false;
                        Lifetime = time;
                    }
                }
                else
                {
                    GameLog.Error($"Cannot load engine flame effect ID={flame.Id}, name={flame.GetString()}");
                }
            }
        }
        Update(0.0f);
    }

    public void Update(float deltaTime)
    {
        global::Liberty.Rendering.Alchemy.FxEffect? effect = Effect.GetEffect();
        if (effect == null)
        {
            return;
        }

        Transform transform = EngineHost.Engine.GetTransform(Instance) * Frame.GetTransform();
        effect.SetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.World, transform);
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
        else if (effect.LacksNodes(global::Liberty.Rendering.Alchemy.FxNodeKinds.Appearance))
        {
            Effect.Stop();
        }
    }
}
