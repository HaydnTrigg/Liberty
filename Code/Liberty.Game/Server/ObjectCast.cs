namespace Liberty.Game.Server;

public static class ObjectCast
{
    public static T? To<T>(GameObject? @object) where T : GameObject
    {
        uint bits = (uint)ObjectClassOf<T>.Value;
        return @object != null && ((uint)@object.ObjectClass & bits) == bits ? (T)@object : null;
    }

    public static T? To<T>(ICommonObjectLink? @base) where T : GameObject
    {
        return @base != null ? To<T>(@base.CommonObject) : null;
    }
}
