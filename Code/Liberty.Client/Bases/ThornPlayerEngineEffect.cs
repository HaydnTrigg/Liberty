namespace Liberty.Client.Bases;

public class ThornPlayerEngineEffect : ThornComponent
{
    public float Parameter;

    public ThornPlayerEngineEffect(Csys csys, ThornScript? script, global::Liberty.Engine.Thorn.ThornEntity entity) : base(csys, script, entity)
    {
        Parameter = 0;
    }

    public override void Stop()
    {
        StopParticleSystem();
    }

    public override int GetInstance()
    {
        return -1;
    }

    public override bool StartParticleSystem()
    {
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.StartEngines();
        }
        return true;
    }

    public override void StopParticleSystem()
    {
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.StopEngines();
        }
    }

    public override void SetParticleSystemParameter(float parameter)
    {
        this.Parameter = parameter;
        ShipObject? ship = ShipObject.GetPlayer();
        if (ship != null)
        {
            ship.SetEngineSparam(parameter);
        }
    }

    public override void GetParticleSystemParameter(ref float parameter)
    {
        parameter = this.Parameter;
    }
}
