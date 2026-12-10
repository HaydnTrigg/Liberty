
namespace Liberty.Client;
using static Liberty.Client.MaterialLib_cpp;

public partial class MaterialLibEntry
{
    public MaterialLibEntry(uint id)
    {
        this.id = id;
    }

    public void activate()
    {
        if (materials != NO_LIBRARY)
        {
            ClientDALib.MaterialLib!.VerifyLibrary(materials, 0, 1.0f);
            ClientDALib.MaterialLib!.UpdateLibrary(materials, 0.0f);
        }
    }

    public int release()
    {
        if (--refs <= 0)
        {
            unload();
        }
        return refs;
    }

    public void unload()
    {
        if (textures != NO_LIBRARY)
        {
            ClientDALib.TextureLib!.FreeLibrary(textures);
            textures = NO_LIBRARY;
        }
        if (materials != NO_LIBRARY)
        {
            ClientDALib.MaterialLib!.FreeLibrary(materials);
            materials = NO_LIBRARY;
        }
        if (animations != null)
        {
            ClientDALib.MatAnimLibrary!.FreeLibrary(animations);
            animations = null;
        }
        if (meshes != null)
        {
            ClientDALib.VMeshLibrary!.FreeLibrary(meshes);
            meshes = null;
        }
    }

    public uint id;
    public uint textures = NO_LIBRARY;
    public uint materials = NO_LIBRARY;
    public global::System.Collections.Generic.IReadOnlyList<global::Liberty.Rendering.Meshes.VMeshEntry>? meshes;
    public global::System.Collections.Generic.IReadOnlyList<global::Liberty.Rendering.Materials.MaterialAnimationData>? animations;
    public int refs = 1;
}

public partial class MaterialLibEntry
{
    public bool load_textures(global::Liberty.Files.FileSystems.FileSystem? fs, int max_size)
    {
        uint old = 0;
        bool limited = PerfOptions.GetEnumOption(PerfOptions.EnumOptionType.HIGH_DETAIL_TEXTURES) < 1.0f;
        if (limited)
        {
            if (max_size == 0)
            {
                return false;
            }
            if (max_size < 0)
            {
                max_size = 128;
            }
            old = ClientDALib.TextureLib!.GetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin);
            ClientDALib.TextureLib!.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, (uint)max_size);
        }

        global::Liberty.Graphics.GraphicsResult result = ClientDALib.TextureLib!.LoadLibrary(fs, out textures);
        if (limited)
        {
            ClientDALib.TextureLib!.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, old);
        }
        return result >= global::Liberty.Graphics.GraphicsResult.Ok;
    }
}

public static partial class Globals
{
    public static MaterialLibEntry? MaterialLib_Load(string? file, bool activate, int id)
    {
        if (file == null || file.Length == 0)
        {
            return null;
        }

        MaterialLibEntry? entry = null;
        if (MaterialLib_Add(file, ref entry))
        {
            var desc = new global::Liberty.Files.FileSystems.OpenDescription(file);
            using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
            if (DALib.Data!.CreateInstance(desc, out fs.Out()) < global::Liberty.Files.FileSystems.GenResult.Ok)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: DATA: MaterialLib::Load(%s) couldn't load file.", "Lancer/cmn/MaterialLib.cpp", 180, file);
                MaterialLib_Remove(entry);
                return null;
            }
            else if (!MaterialLib_LoadLibraries(entry, fs.ptr, id))
            {
                MaterialLib_Remove(entry);
                return null;
            }
        }

        if (activate)
        {
            entry.activate();
        }
        return entry;
    }

    public static MaterialLibEntry? MaterialLib_LoadFrom(global::Liberty.Files.FileSystems.FileSystem? fs, string? file, bool activate, int id)
    {
        MaterialLibEntry? entry = null;
        if (MaterialLib_Add(file, ref entry) && !MaterialLib_LoadLibraries(entry, fs, id))
        {
            MaterialLib_Remove(entry);
            return null;
        }

        if (activate)
        {
            entry.activate();
        }
        return entry;
    }

    public static int MaterialLib_LoadList(StdVector<Archetype_Client.MaterialLibRef>? libs, global::System.Span<MaterialLibEntry?> loaded, uint max)
    {
        int count = 0;
        if (libs != null)
        {
            if ((uint)libs.size() > max)
            {
                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/cmn/MaterialLib.cpp", 221, "too many material files passed to the material loader");
            }

            foreach (var lib in libs)
            {
                if (count >= (int)max)
                {
                    break;
                }
                loaded[count] = MaterialLib_Load(lib.file, true, lib.id);
                count++;
            }
        }
        return count;
    }

    public static int MaterialLib_Activate(MaterialLibEntry? lib)
    {
        if (lib == null)
        {
            return -1;
        }

        lock (materialLibLock)
        {
            lib.activate();
            return 0;
        }
    }

    public static int MaterialLib_Release(ref MaterialLibEntry? lib)
    {
        int refs = -1;
        if (lib != null)
        {
            lock (materialLibLock)
            {
                MaterialLibEntry entry = lib;
                refs = entry.release();
                if (refs <= 0)
                {
                    materialLibs.erase(entry.id);
                }
            }
        }
        lib = null;
        return refs;
    }

    public static int MaterialLib_ReleaseAll()
    {
        lock (materialLibLock)
        {
            int count = materialLibs.size();
            foreach (ref var e in materialLibs)
            {
                var entry = e.second;
                entry.unload();
            }
            materialLibs.clear();
            return count;
        }
    }

    public static void MaterialLib_Update(float dt)
    {
        ClientDALib.TextureLib!.Update(0, dt);
        ClientDALib.MatAnimLibrary!.Update(dt);
    }
}

internal static partial class MaterialLib_cpp
{
    internal const uint NO_LIBRARY = 4294967295;
    internal static readonly object materialLibLock = new();
    internal static StdMap<uint, MaterialLibEntry> materialLibs = new();

    internal static bool MaterialLib_Add(string? file, ref MaterialLibEntry? entry)
    {
        lock (materialLibLock)
        {
            uint id = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(file));
            StdPair<StdMap<uint, MaterialLibEntry>.Iterator, bool> result = materialLibs.try_emplace(id, new MaterialLibEntry(id));
            StdMap<uint, MaterialLibEntry>.Iterator it = result.first;
            bool inserted = result.second;
            entry = it.Value.second;
            if (!inserted)
            {
                entry.refs++;
            }
            return inserted;
        }
    }

    internal static void MaterialLib_Remove(MaterialLibEntry? entry)
    {
        lock (materialLibLock)
        {
            materialLibs.erase(entry.id);
        }
    }

    internal static bool MaterialLib_LoadLibraries(MaterialLibEntry? entry, global::Liberty.Files.FileSystems.FileSystem? fs, int id)
    {
        bool textures = entry.load_textures(fs, id);
        bool materials = false;
        if (ClientDALib.MaterialLib != null)
        {
            materials = ClientDALib.MaterialLib.LoadLibrary(fs, out entry.materials);
        }
        if (ClientDALib.MatAnimLibrary != null)
        {
            entry.animations = ClientDALib.MatAnimLibrary.LoadLibrary(fs);
        }
        if (ClientDALib.VMeshLibrary != null)
        {
            entry.meshes = ClientDALib.VMeshLibrary.LoadLibrary(fs, -1);
        }
        return textures || materials || entry.meshes != null || entry.animations != null;
    }
}
