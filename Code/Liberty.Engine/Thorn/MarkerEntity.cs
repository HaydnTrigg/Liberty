namespace Liberty.Engine.Thorn;

internal sealed class MarkerEntity : ScriptEntity
{
    private readonly ThornEntity _data = new();

    public MarkerEntity(ThornEntity entity) : base(entity)
    {
        SetData(entity);
        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public override void SetData(ThornEntity entity) => SetCommonData(entity);

    public override void Bind(IThornComponent component)
    {
        GeoControl = Query<IGeoTransformControl>(component);
    }

    public override void Release()
    {
        GeoControl = null;
    }
}
