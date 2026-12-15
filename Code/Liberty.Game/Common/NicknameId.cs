namespace Liberty.Game.Common;

public static class NicknameId
{
    public const uint IdMask = 0x3FFFFFFF;

    public const uint StaticBit = 0x80000000;

    public static bool IsNull(uint id)
    {
        return (id & IdMask) == 0;
    }

    public static uint Create(string? name)
    {
        IdMaker? maker = IdMaker.GetInstance();
        if (maker == null)
        {
            GameLog.Error("There is no IdMaker instance.");
            return 0;
        }
        return maker.CreateStaticId(name);
    }
}
