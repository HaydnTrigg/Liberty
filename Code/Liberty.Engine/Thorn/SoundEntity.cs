namespace Liberty.Engine.Thorn;

internal sealed class SoundEntity : ScriptEntity
{
    private readonly ThornSoundEntity _data = new();

    public SoundEntity(ThornEntity entity) : base(entity)
    {
        _data.Properties.Attenuation = 0.0f;
        _data.Properties.Pan = 0.0f;
        _data.Properties.MinimumDistance = 1.0f;
        _data.Properties.MaximumDistance = 1.0e9f;
        _data.Properties.InsideConeAngle = 360;
        _data.Properties.OutsideConeAngle = 360;
        _data.Properties.OutsideConeAttenuation = 0.0f;
        _data.Properties.ReverbMix = 0.0f;

        SetData(entity);
        SetProperties(_data.Properties);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public ISoundControl? SoundControl { get; private set; }

    public ThornAudioProperties Properties;

    public void SetProperties(in ThornAudioProperties properties)
    {
        Properties = properties;
        SoundControl?.SetProperties(Properties, PropertySet<AudioPropertyIndex>.All);
    }

    public ThornAudioProperties GetProperties()
    {
        SoundControl?.GetProperties(ref Properties, PropertySet<AudioPropertyIndex>.All);
        return Properties;
    }

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.Sound) && entity is ThornSoundEntity sound)
        {
            _data.Properties = sound.Properties;
        }
    }

    public override void Bind(IThornComponent component)
    {
        SoundControl = Query<ISoundControl>(component);
        GeoControl = Query<IGeoTransformControl>(component);
    }

    public override void Release()
    {
        GeoControl = null;
        SoundControl = null;
    }
}
