using System.Collections.Generic;
using Liberty.Files.Ini;

namespace Liberty.Client.Flight;

public class ClientFuseDatabase : FuseDatabase
{
    protected readonly Dictionary<uint, ClientFuse> Fuses = [];
    protected static readonly ClientFuseDatabase Instance = new();

    public static Dictionary<uint, ClientFuse> GetFuses() => Instance.Fuses;

    public new static void Shutdown()
    {
        foreach (ClientFuse fuse in Instance.Fuses.Values)
        {
            fuse.Delete();
        }
        Instance.Fuses.Clear();
    }

    public static void Load()
    {
        foreach (string file in FuseIniFiles)
        {
            Instance.LoadFile(file);
        }
    }

    protected void LoadFile(string file)
    {
        IniReader ini = new IniReader();
        if (!ini.Open(file))
        {
            return;
        }

        ini.ReadHeader();
        while (!ini.IsEnd)
        {
            if (ini.IsHeader("fuse"))
            {
                ClientFuse fuse = new ClientFuse();
                if (fuse.Read(ini) && !Fuses.ContainsKey(fuse.GetName().Id))
                {
                    Fuses.Add(fuse.GetName().Id, fuse);
                }
                else
                {
                    fuse.Delete();
                }
            }
            else
            {
                ini.ReadHeader();
            }
        }
    }

    internal static ClientFuse? Find(in IdString name) => ClientFuseDatabase.GetFuses().GetValueOrDefault(name.Id);
}
