
namespace Liberty.Client;
using static Liberty.Client.ALELib_cpp;

public static partial class ALELib
{
    public static int Load(in UniqueCacheString file)
    {
        if (file.value.Length == 0)
        {
            return -1;
        }

        StdMap<string, ALELibEntry>.Iterator it = libs.find(file.value);
        if (it != libs.end())
        {
            ++it.Value.second.refs;
            return it.Value.second.id;
        }

        if (ClientDALib.Alchemy == null)
        {
            return -1;
        }

        using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
        var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
        if (DALib.Data!.CreateInstance(desc, out fs.Out()) != global::Liberty.Files.FileSystems.GenResult.Ok)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Failed to load %s.", "Lancer/cmn/ALELib.cpp", 64, (string)file);
            return -1;
        }

        ClientDALib.Alchemy.Nodes.Read(fs.ptr);
        ClientDALib.FxEffectLibrary!.Read(fs.ptr);

        int id = nextID++;
        libs.emplace(file.value, new ALELibEntry { refs = 1, id = id });
        return id;
    }

    public static int Release(int id)
    {
        if (id == -1)
        {
            return -1;
        }

        foreach (ref var e in libs)
        {
            var name = e.first;
            var entry = e.second;
            if (entry.id == id)
            {
                int refs = --entry.refs;
                if (refs < 0)
                {
                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s ref count < 0!", "Lancer/cmn/ALELib.cpp", 90, name);
                }
                return refs;
            }
        }
        return -1;
    }

    public static int Shutdown()
    {
        int dangling = 0;
        foreach (ref var e in libs)
        {
            var name = e.first;
            var entry = e.second;
            if (entry.refs > 0)
            {
                ++dangling;
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: ALELib::Shutdown(): %s has %d dangling refs.", "Lancer/cmn/ALELib.cpp", 106, name, entry.refs);
            }
        }

        libs.clear();
        return dangling;
    }
}

internal static partial class ALELib_cpp
{
    public partial class NoCaseLess
    {
        public bool Invoke(string a, string b)
        {
            return CRuntime.StrICmp(a, b) < 0;
        }
    }

    public partial class ALELibEntry
    {
        public int refs;
        public int id;
    }

    internal static readonly NoCaseLess libsOrder = new();
    internal static StdMap<string, ALELibEntry> libs = new(global::System.Collections.Generic.Comparer<string>.Create((a, b) => libsOrder.Invoke(a, b) ? -1 : libsOrder.Invoke(b, a) ? 1 : 0), () => new ALELibEntry());
    internal static int nextID = 1;
}
