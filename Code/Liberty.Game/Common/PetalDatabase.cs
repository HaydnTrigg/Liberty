namespace Liberty.Game.Common;

public static class PetalDatabase
{
    public static void Load(string? fileName)
    {
        s_database.LoadFromIni(fileName);
    }

    public static void Destroy()
    {
        s_database.Destroy();
    }

    public static PetalInterfaceDatabase? Get()
    {
        return s_database;
    }

    internal static PetalInterfaceDatabase s_database = new();
}
