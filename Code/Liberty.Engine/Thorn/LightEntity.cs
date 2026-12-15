namespace Liberty.Engine.Thorn;

internal sealed class LightEntity : ScriptEntity
{
    private readonly ThornLightEntity _data = new();

    public LightEntity(ThornEntity entity) : base(entity)
    {
        ThornUtilities.InitializeLight(ref _data.Properties);

        SetData(entity);
        SetProperties(_data.Properties);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public ID3DLightControl? D3DLightControl { get; private set; }

    public ThornLightProperties Properties;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.Light) && entity is ThornLightEntity light)
        {
            _data.Properties = light.Properties;
        }
    }

    public ThornLightProperties GetProperties()
    {
        if (D3DLightControl != null)
        {
            D3DLightControl.GetLight(ref Properties.D3DLight);
            D3DLightControl.GetOn(ref Properties.IsOn);
            D3DLightControl.GetDirection(ref Properties.Direction);
        }
        return Properties;
    }

    public void SetProperties(in ThornLightProperties properties)
    {
        Properties = properties;

        if (D3DLightControl != null)
        {
            D3DLightControl.SetOn(Properties.IsOn);
            D3DLightControl.SetDirection(Properties.Direction);
            D3DLightControl.SetLight(Properties.D3DLight);
        }
    }

    public override void Bind(IThornComponent component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        D3DLightControl = Query<ID3DLightControl>(component);
    }

    public override void Release()
    {
        D3DLightControl = null;
        GeoControl = null;
    }
}
