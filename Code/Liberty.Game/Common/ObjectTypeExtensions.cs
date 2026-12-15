namespace Liberty.Game.Common;

public static class ObjectTypeExtensions
{
    extension(ObjectType type)
    {
        public bool IsShip => ObjectTypeSet.Ships.Contains(type);

        public bool IsSolar => ObjectTypeSet.Solars.Contains(type);

        public bool IsGate => ObjectTypeSet.Gates.Contains(type);

        public bool IsPlanetary => type is ObjectType.Moon or ObjectType.Planet or ObjectType.Sun;

        public bool IsFighterOrFreighter => type is ObjectType.Fighter or ObjectType.Freighter;

        public bool IsDockable => ObjectTypeSet.Dockable.Contains(type);
    }
}
