namespace Liberty.Game.Server;

public static class ObjectClassOf<T> where T : GameObject
{
    public static readonly GameObject.Class Value =
        typeof(T) == typeof(SimpleObject) ? GameObject.Class.SimpleMask :
        typeof(T) == typeof(Projectile) ? GameObject.Class.ProjectileMask :
        typeof(T) == typeof(Munition) ? GameObject.Class.MunitionMask :
        typeof(T) == typeof(EquippedObject) ? GameObject.Class.EquippedObjectMask :
        typeof(T) == typeof(Ship) ? GameObject.Class.Ship :
        typeof(T) == typeof(Solar) ? GameObject.Class.Solar :
        typeof(T) == typeof(Loot) ? GameObject.Class.Loot :
        typeof(T) == typeof(Beam) ? GameObject.Class.Beam :
        typeof(T) == typeof(Guided) ? GameObject.Class.Guided :
        typeof(T) == typeof(Mine) ? GameObject.Class.Mine :
        typeof(T) == typeof(CounterMeasure) ? GameObject.Class.Countermeasure :
        throw new global::System.InvalidOperationException("ObjectClassOf<" + typeof(T).Name + "> has no specialization");
}
