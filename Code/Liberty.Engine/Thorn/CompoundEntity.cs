namespace Liberty.Engine.Thorn;

internal sealed class CompoundEntity : ScriptEntity
{
    private readonly ThornCompoundEntity _data = new();

    public CompoundEntity(ThornEntity entity) : base(entity)
    {
        _data.FloorHeight = 0;
        SetData(entity);
        FloorHeight = _data.FloorHeight;
        SetPosition(InitialPosition);
        SetOrientation(InitialOrientation);
    }

    public override ThornEntity Data => _data;

    public ThornCompoundEntity CompoundData => _data;

    public ICompoundControl? CompoundControl { get; private set; }

    public IIKControl? IKControl { get; private set; }

    public float FloorHeight;

    public override void SetData(ThornEntity entity)
    {
        SetCommonData(entity);
        if ((HasProperties(entity, ThornEntityType.Deformable) || HasProperties(entity, ThornEntityType.Compound)) &&
            entity is ThornCompoundEntity compound)
        {
            _data.FloorHeight = compound.FloorHeight;
        }
    }

    public override void Bind(IThornComponent component)
    {
        CompoundControl = Query<ICompoundControl>(component);
        IKControl = Query<IIKControl>(component);
        GeoControl = Query<IGeoTransformControl>(component);
    }

    public override void Release()
    {
        GeoControl = null;
        IKControl = null;
        CompoundControl = null;
    }
}
