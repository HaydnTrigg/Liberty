using System.Collections.Generic;

namespace Liberty.Game.Server.Space;

public class ServerFuseDatabase : FuseDatabase
{
    internal global::System.Collections.Generic.SortedDictionary<uint, ServerFuse> _fuses = new();

    public static global::System.Collections.Generic.SortedDictionary<uint, ServerFuse> GetFuses()
    {
        return ServerModule.Current._fuseDatabase._fuses;
    }

    public static void Load()
    {
        foreach (string file in FuseIniFiles)
        {
            ServerModule.Current._fuseDatabase.LoadFile(file);
        }
    }

    public new static void Shutdown()
    {
        ServerFuseDatabase database = ServerModule.Current._fuseDatabase;
        foreach (ServerFuse fuse in database._fuses.Values)
        {
            fuse.Delete();
        }
        database._fuses.Clear();
    }

    internal void LoadFile(string? file)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            return;
        }

        ini.ReadHeader();
        while (!ini.IsEnd())
        {
            if (!ini.IsHeader("fuse"))
            {
                ini.ReadHeader();
                continue;
            }

            ServerFuse fuse = new ServerFuse();
            if (!fuse.Read(ini) || !_fuses.TryAdd(fuse.GetName().Id, fuse))
            {
                fuse.Delete();
            }
        }
    }
}
