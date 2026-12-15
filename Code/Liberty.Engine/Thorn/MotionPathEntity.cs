namespace Liberty.Engine.Thorn;

internal sealed class MotionPathEntity : ScriptEntity
{
    private readonly ThornMotionPathEntity _data = new();

    public MotionPathEntity(ThornEntity entity) : base(entity)
    {
        SetData(entity);
        SetProperties(_data.Properties);

        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public IMotionPath? MotionPath { get; private set; }

    public MotionPathProperties Properties;

    public void SetProperties(in MotionPathProperties properties)
    {
        Properties = properties;
        if (Properties.Path != null)
        {
            MotionPath = Properties.Path;
        }
    }

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if (HasProperties(entity, ThornEntityType.MotionPath) && entity is ThornMotionPathEntity path)
        {
            _data.Properties = path.Properties;
        }
    }

    public override void Bind(IThornComponent component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
        MotionPath = Query<IMotionPath>(component);
    }

    public override void Release()
    {
        MotionPath = null;
        GeoControl = null;
    }
}
