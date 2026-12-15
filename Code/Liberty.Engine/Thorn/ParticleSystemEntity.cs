namespace Liberty.Engine.Thorn;

internal sealed class ParticleSystemEntity : ScriptEntity
{
    private readonly ThornParticleSystemEntity _data = new();

    public ParticleSystemEntity(ThornEntity entity) : base(entity)
    {
        _data.Parameter = 0.0f;
        Parameter = 0.0f;

        SetData(entity);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public IParticleSystemControl? ParticleSystemControl { get; private set; }

    public float Parameter;

    public void SetParameter(float value)
    {
        Parameter = value;
        ParticleSystemControl?.SetParticleSystemParameter(Parameter);
    }

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.ParticleSystem) && entity is ThornParticleSystemEntity particleSystem)
        {
            _data.Parameter = particleSystem.Parameter;
        }
    }

    public override void Bind(IThornComponent component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        ParticleSystemControl = Query<IParticleSystemControl>(component);
    }

    public override void Release()
    {
        GeoControl = null;
        ParticleSystemControl = null;
    }
}
