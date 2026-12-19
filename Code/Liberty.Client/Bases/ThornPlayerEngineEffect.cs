using Liberty.Engine.Scene;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class ThornPlayerEngineEffect : ThornComponent
{
    public float Parameter;

    public ThornPlayerEngineEffect(Csys csys, ThornScript script, ThornEntity entity) : base(csys, script, entity) => Parameter = 0;

    public override void Stop() => StopParticleSystem();

    public override EngineInstance? GetInstance() => null;

    public override bool StartParticleSystem()
    {
        ShipObject.GetPlayer()?.StartEngines();
        return true;
    }

    public override void StopParticleSystem() => ShipObject.GetPlayer()?.StopEngines();

    public override void SetParticleSystemParameter(float parameter)
    {
        this.Parameter = parameter;
        ShipObject.GetPlayer()?.SetEngineSparam(parameter);
    }

    public override float GetParticleSystemParameter(float parameter) => this.Parameter;
}
