namespace Liberty.Engine.Thorn;

public sealed class ThornCompoundEntity : ThornEntity
{
    public float FloorHeight;

    internal float CurrentFloorHeight;

    internal override void Initialize() => CurrentFloorHeight = FloorHeight;
}
