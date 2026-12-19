using Liberty.Client.Common;
using Liberty.Engine.Cameras;
using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;
using Liberty.Rendering.Alchemy;

namespace Liberty.Client.Bases;

public class ThornParticleSystem : ThornComponent
{
    public override EngineInstance? GetInstance() => null;

    public readonly AlchemyEffect Effect = new();

    public VisualEffectArchetype? Archetype;

    public readonly Csys Frame = new();

    public float Parameter;

    public ThornParticleSystem(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity)
    {
        Frame.SetIdentity();
        Parameter = 0;
    }

    public override void Stop()
    {
        StopParticleSystem();
        Archetype?.Release();
    }

    public override void Draw(IRenderCamera camera) => Effect.Draw(camera);

    public void SetEffect(string? name)
    {
        Archetype = VisualEffectArchetype.Find(new CacheString(name));
        if (Archetype != null)
        {
            Archetype.AddRef();
        }
        else
        {
            Log.Error($"ThornParticleSystem: Failed to find [VisEffect] {name}.");
        }
    }

    public override void SetPosition(Vector position) => Frame.Position = position;

    public override void SetOrientation(Matrix3 orientation) => Frame.Orientation = orientation;

    public override Vector GetPosition(Vector position) => Frame.Position;

    public override Matrix3 GetOrientation(Matrix3 orientation) => Frame.Orientation;

    public override bool StartParticleSystem()
    {
        if (Archetype != null)
        {
            Effect.Start(Archetype);
        }
        return true;
    }

    public override void StopParticleSystem() => Effect.Stop();

    public override void UpdateParticleSystem(uint deltaTime)
    {
        float seconds = (float)((int)deltaTime * 0.001);
        if (Effect.Effect != null)
        {
            Transform transform = Frame.GetTransform();
            Effect.Effect.SetTransform(FxTransformSelector.Local, transform);
            Effect.Effect.UpdateTransforms();
            Effect.Effect.Update(seconds);
        }
    }

    public override void SetParticleSystemParameter(float parameter)
    {
        this.Parameter = parameter;
        Effect.Effect?.SetParameter(parameter);
    }

    public override float GetParticleSystemParameter(float parameter) => this.Parameter;
}
