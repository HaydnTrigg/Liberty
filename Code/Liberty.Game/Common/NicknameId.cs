namespace Liberty.Game.Common;

public static class NicknameId
{
    public static bool IsNull(uint id)
    {
        return (id & 0x3FFFFFFF) == 0;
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
