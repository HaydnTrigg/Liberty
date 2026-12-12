using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ThornParticleSystem : ThornComponent
{
    public override int GetInstance()
    {
        return -1;
    }

    public AlchemyEffect Effect = new();

    public VisualEffectArchetype? Archetype;

    public Csys Frame = new();

    public float Parameter;

    public ThornParticleSystem(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Archetype = null;
        Frame.SetIdentity();
        Parameter = 0;
    }

    public override void Stop()
    {
        StopParticleSystem();
        if (Archetype != null)
        {
            Archetype.Release();
        }
    }

    public override void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        Effect.Draw(camera);
    }

    public void SetEffect(string? name)
    {
        Archetype = VisualEffectArchetype.Find(new CacheString(name));
        if (Archetype != null)
        {
            Archetype.AddRef();
        }
        else
        {
            GameLog.Error($"ThornParticleSystem: Failed to find [VisEffect] {name}.");
        }
    }

    public override void SetPosition(Vector position)
    {
        Frame.Position = position;
    }

    public override void SetOrientation(Matrix3 orientation)
    {
        Frame.Orientation = orientation;
    }

    public override void GetPosition(ref Vector position)
    {
        position = Frame.Position;
    }

    public override void GetOrientation(ref Matrix3 orientation)
    {
        orientation = Frame.Orientation;
    }

    public override bool StartParticleSystem()
    {
        if (Archetype != null)
        {
            Effect.Start(Archetype);
        }
        return true;
    }

    public override void StopParticleSystem()
    {
        Effect.Stop();
    }

    public override void UpdateParticleSystem(uint deltaTime)
    {
        float seconds = (float)((int)deltaTime * 0.001);
        if (Effect.Effect != null)
        {
            Transform transform = Frame.GetTransform();
            Effect.Effect.SetTransform(global::Liberty.Rendering.Alchemy.FxTransformSelector.Local, transform);
            Effect.Effect.UpdateTransforms();
            Effect.Effect.Update(seconds);
        }
    }

    public override void SetParticleSystemParameter(float parameter)
    {
        this.Parameter = parameter;
        if (Effect.Effect != null)
        {
            Effect.Effect.SetParameter(parameter);
        }
    }

    public override void GetParticleSystemParameter(ref float parameter)
    {
        parameter = this.Parameter;
    }
}
