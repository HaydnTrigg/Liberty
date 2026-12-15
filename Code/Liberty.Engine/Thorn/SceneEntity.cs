namespace Liberty.Engine.Thorn;

internal sealed class SceneEntity : ScriptEntity
{
    private readonly ThornSceneEntity _data = new();

    public SceneEntity(ThornEntity entity) : base(entity)
    {
        _data.Properties.UpAxis = Axis.Undefined;
        _data.Properties.FrontAxis = Axis.Undefined;

        SetData(entity);
        SetProperties(_data.Properties);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public ThornSceneEntity SceneData => _data;

    public IScriptControl? ScriptControl { get; private set; }

    public IFogControl? FogControl { get; private set; }

    public IReverbControl? ReverbControl { get; private set; }

    public SceneEntityProperties Properties;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.Scene) && entity is ThornSceneEntity scene)
        {
            _data.Properties = scene.Properties;
            SetProperties(_data.Properties);
        }
    }

    public void SetFog(PropertySet<FogPropertyIndex> fogMask)
    {
        if (FogControl == null)
        {
            return;
        }
        if (fogMask.Contains(FogPropertyIndex.IsOn))
        {
            FogControl.SetFogOn(Properties.Fog.FogOn);
        }
        if (fogMask.Contains(FogPropertyIndex.Table) || fogMask.Contains(FogPropertyIndex.Mode))
        {
            FogControl.SetFogMode(Properties.Fog.FogTable, Properties.Fog.FogMode);
        }
        if (fogMask.Contains(FogPropertyIndex.Start) || fogMask.Contains(FogPropertyIndex.End) || fogMask.Contains(FogPropertyIndex.Density))
        {
            FogControl.SetFogRange(Properties.Fog.FogStart, Properties.Fog.FogEnd, Properties.Fog.FogDensity);
        }
        if (fogMask.Contains(FogPropertyIndex.Color))
        {
            FogControl.SetFogColor(Properties.Fog.FogColor);
        }
    }

    public void SetProperties(in SceneEntityProperties properties)
    {
        Properties = properties;
        if (Scene != null)
        {
            Scene.UpAxis = Properties.UpAxis;
            Scene.FrontAxis = Properties.FrontAxis;
        }
    }

    public override void Bind(IThornComponent component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        ScriptControl = Query<IScriptControl>(component);
        FogControl = Query<IFogControl>(component);
        ReverbControl = Query<IReverbControl>(component);

        if (_data.Properties.FrontAxis == Axis.Undefined)
        {
            _data.Properties.FrontAxis = Axis.NegativeZ;
            Properties.FrontAxis = Axis.NegativeZ;
        }
        if (_data.Properties.UpAxis == Axis.Undefined)
        {
            _data.Properties.UpAxis = Axis.Y;
            Properties.UpAxis = Axis.Y;
        }
    }

    public override void Release()
    {
        GeoControl = null;
        ScriptControl = null;
        FogControl = null;
    }
}
