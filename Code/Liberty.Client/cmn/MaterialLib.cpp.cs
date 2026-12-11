
using System.Linq;
using System.Collections.Generic;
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
            RenderHost.Batcher.VerifyLibrary(materials, 0, 1.0f);
            RenderHost.Batcher.UpdateLibrary(materials, 0.0f);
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
            RenderHost.Textures!.FreeLibrary(textures);
            textures = NO_LIBRARY;
        }
        if (materials != NO_LIBRARY)
        {
            RenderHost.Batcher.FreeLibrary(materials);
            materials = NO_LIBRARY;
        }
        if (animations != null)
        {
            RenderHost.Animations.FreeLibrary(animations);
            animations = null;
        }
        if (meshes != null)
        {
            RenderHost.Meshes.FreeLibrary(meshes);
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
            old = RenderHost.Textures!.GetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin);
            RenderHost.Textures!.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, (uint)max_size);
        }

        global::Liberty.Graphics.GraphicsResult result = RenderHost.Textures!.LoadLibrary(fs, out textures);
        if (limited)
        {
            RenderHost.Textures!.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, old);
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
            global::Liberty.Files.FileSystems.FileSystem? fs = null;
            try
            {
                if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) < global::Liberty.Files.FileSystems.GenResult.Ok)
                {
                    GameLog.Error($"Lancer/cmn/MaterialLib.cpp(180) : *** ERROR: DATA: MaterialLib::Load({file}) couldn't load file.");
                    MaterialLib_Remove(entry);
                    return null;
                }
                else if (!MaterialLib_LoadLibraries(entry, fs, id))
                {
                    MaterialLib_Remove(entry);
                    return null;
                }
            }
            finally
            {
                fs?.Release();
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

    public static int MaterialLib_LoadList(IEnumerable<Archetype_Client.MaterialLibRef>? libs, global::System.Span<MaterialLibEntry?> loaded, uint max)
    {
        int count = 0;
        if (libs != null)
        {
            if ((uint)libs.Count() > max)
            {
                GameLog.Error("Lancer/cmn/MaterialLib.cpp(221) : *** ERROR: too many material files passed to the material loader");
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

    public static void MaterialLib_Activate(MaterialLibEntry? lib)
    {
        if (lib == null)
        {
            return;
        }

        lock (materialLibLock)
        {
            lib.activate();
            return;
        }
    }

    public static void MaterialLib_Release(ref MaterialLibEntry? lib)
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
                    materialLibs.Remove(entry.id);
                }
            }
        }
        lib = null;
    }

    public static void MaterialLib_ReleaseAll()
    {
        lock (materialLibLock)
        {
            foreach (MaterialLibEntry entry in materialLibs.Values)
            {
                entry.unload();
            }
            materialLibs.Clear();
        }
    }

    public static void MaterialLib_Update(float dt)
    {
        RenderHost.Textures!.Update(0, dt);
        RenderHost.Animations.Update(dt);
    }
}

internal static partial class MaterialLib_cpp
{
    internal const uint NO_LIBRARY = 4294967295;
    internal static readonly object materialLibLock = new();
    internal static SortedDictionary<uint, MaterialLibEntry> materialLibs = [];

    internal static bool MaterialLib_Add(string? file, ref MaterialLibEntry? entry)
    {
        lock (materialLibLock)
        {
            uint id = global::Liberty.Engine.Components.DacomCrc.Compute(file);
            if (materialLibs.TryGetValue(id, out MaterialLibEntry? existing))
            {
                entry = existing;
                entry.refs++;
                return false;
            }
            entry = new MaterialLibEntry(id);
            materialLibs.Add(id, entry);
            return true;
        }
    }

    internal static void MaterialLib_Remove(MaterialLibEntry? entry)
    {
        lock (materialLibLock)
        {
            materialLibs.Remove(entry.id);
        }
    }

    internal static bool MaterialLib_LoadLibraries(MaterialLibEntry? entry, global::Liberty.Files.FileSystems.FileSystem? fs, int id)
    {
        bool textures = entry.load_textures(fs, id);
        bool materials = false;
        if (RenderHost.Started)
        {
            materials = RenderHost.Batcher.LoadLibrary(fs, out entry.materials);
        }
        if (RenderHost.Started)
        {
            entry.animations = RenderHost.Animations.LoadLibrary(fs);
        }
        if (RenderHost.Started)
        {
            entry.meshes = RenderHost.Meshes.LoadLibrary(fs, -1);
        }
        return textures || materials || entry.meshes != null || entry.animations != null;
    }
}
