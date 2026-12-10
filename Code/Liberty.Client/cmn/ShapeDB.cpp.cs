
namespace Liberty.Client;
using static Liberty.Client.ShapeDB_cpp;

public partial class TextureRef
{
    public bool load(string? name)
    {
        release();

        if (GetTextureID(name, ref texture) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: texture (%s) is not defined", "Lancer/cmn/ShapeDB.cpp", 125, name);
        }
        return texture != 0;
    }

    public uint get_rp_texture(uint frame)
    {
        if (texture == 0)
        {
            return 0;
        }

        global::Liberty.Graphics.Textures.TextureFrame image;
        ClientDALib.TextureLib!.GetFrame(texture, frame, out image);
        return image.Texture;
    }

    public void set(uint id)
    {
        release();
        texture = id;
        if (texture != 0)
        {
            ClientDALib.TextureLib!.AddReference(texture, false, out _);
        }
    }
}

public partial class Shape
{
    public void set_rect(float x, float y, float w, float h, float ulx, float uly, float lrx, float lry)
    {
        global::Liberty.Graphics.Textures.TextureFrame image;
        uint tex_width = 0;
        uint tex_height = 0;
        uint levels;
        ClientDALib.TextureLib!.GetFrame(texture, 0, out image);
        ClientDALib.Pipeline!.GetTextureSize(image.Texture, out tex_width, out tex_height, out levels);

        if (x <= 1.0f && y <= 1.0f)
        {
            x *= tex_width;
            y *= tex_height;
        }

        if (w != 0.0f && h != 0.0f)
        {
            if (w <= 1.0f && h <= 1.0f)
            {
                w *= tex_width;
                h *= tex_height;
            }
        }
        else
        {
            w = (float)tex_width;
            h = (float)tex_height;
        }

        float right = x + w;
        float bottom = y + h;
        u0 = (x + 0.01f) / tex_width;
        v0 = (y + 0.01f) / tex_height;
        u1 = (right - 0.01f) / tex_width;
        v1 = (bottom - 0.01f) / tex_height;
        width = FloatToInt(w);
        height = FloatToInt(h);

        if (ulx < 0.0f)
        {
            ulx = x;
        }
        if (uly < 0.0f)
        {
            uly = y;
        }
        if (lrx < 0.0f)
        {
            lrx = right;
        }
        if (lry < 0.0f)
        {
            lry = bottom;
        }

        float odd = FloatToInt(lrx - ulx) % 2 == 1 ? 0.5f : 0.0f;
        float inner_w = lrx - ulx;
        float inner_h = lry - uly;

        float size_x = w != 0.0f ? w : 1.0f;
        float size_y = h != 0.0f ? h : 1.0f;
        float center_x = x + size_x * 0.5f;
        float center_y = y + size_y * 0.5f;
        float inner_center_x = inner_w * 0.5f + ulx + odd;
        float inner_center_y = inner_h * 0.5f + uly;

        float inv_w = 1.0f / (size_x * 0.5f);
        float inv_h = 1.0f / (size_y * 0.5f);
        scale_x = inner_w * inv_w * 0.5f;
        scale_y = inner_h * inv_h * 0.5f;
        offset_x = (inner_center_x - center_x) * inv_w;
        offset_y = (inner_center_y - center_y) * inv_h;
    }
}

public partial class ShapeMap
{
    public void unload()
    {
        foreach (ref var e in this)
        {
            Shape shape = e.second;
            shape.release();
        }
        clear();
    }

    public int load(string? file, global::Liberty.Files.FileSystems.FileSystem? dir)
    {
        using INI_Reader ini = new();
        StdVector<uint> libraries = new();

        uint old_lod_min = 0;
        old_lod_min = ClientDALib.TextureLib!.GetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin);
        ClientDALib.TextureLib.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, 0);

        if (OpenShapeFile(ini, file, dir))
        {
            string current = "";
            uint texture = 0;
            bool shaped = true;

            while (ini.read_header())
            {
                Shape? shape = null;

                if (ini.is_header("Texture"))
                {
                    while (ini.read_value())
                    {
                        if (ini.is_value("file"))
                        {
                            texture = 0;
                            shaped = true;
                            shape = null;

                            string name = Text.Fit(ini.get_value_string(0), 259);
                            if (name.Length != 0 && CRuntime.StrICmp(current, name) != 0)
                            {
                                current = name;

                                using ComPtr<global::Liberty.Files.FileSystems.FileSystem> fs = new();
                                global::Liberty.Files.FileSystems.OpenDescription desc = new(current);
                                if (DALib.Data!.CreateInstance(desc, out fs.Out()) == global::Liberty.Files.FileSystems.GenResult.Ok)
                                {
                                    uint library;
                                    ClientDALib.TextureLib.LoadLibrary(fs.ptr, out library);
                                    libraries.push_back(library);
                                }
                                else
                                {
                                    ini.log_link("");
                                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nfile not found (%s)", "Lancer/cmn/ShapeDB.cpp", 329, "", current);
                                }
                            }
                        }
                        else if (ini.is_value("name") || ini.is_value("texture_name"))
                        {
                            if (!shaped)
                            {
                                ini.log_link("");
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nshape definition never followed texture", "Lancer/cmn/ShapeDB.cpp", 337, "");
                            }

                            shape = null;
                            shaped = false;
                            string name = Text.Fit(ini.get_value_string(0), 259);
                            texture = FindTexture(ini, name);
                        }
                        else if (ini.is_value("shape_name"))
                        {
                            shaped = true;
                            if (texture == 0)
                            {
                                ini.log_link("");
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\n'shape_name' field must be preceeded by valid 'texture_name' field", "Lancer/cmn/ShapeDB.cpp", 350, "");
                                continue;
                            }

                            string name = Text.Fit(ini.get_value_string(0), 259);
                            Shape found = this[Text.Fit(name, 23)];
                            if (found.texture == 0)
                            {
                                found.set_texture(texture);
                                shape = found;
                            }
                            else
                            {
                                shape = null;
                                ini.log_link("");
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nshape name (%s) already found", "Lancer/cmn/ShapeDB.cpp", 364, "", name);
                            }
                        }
                        else if (ini.is_value("tex_shape"))
                        {
                            shape = null;
                            texture = 0;
                            if (!shaped)
                            {
                                ini.log_link("");
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nshape definition never followed texture", "Lancer/cmn/ShapeDB.cpp", 373, "");
                            }

                            string? name = ini.get_value_string(0);
                            uint id = FindTexture(ini, name);
                            if (id != 0)
                            {
                                Shape found = this[Text.Fit(name, 23)];
                                if (found.texture == 0)
                                {
                                    found.set_texture(id);
                                }
                                else
                                {
                                    ini.log_link("");
                                    Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nshape name (%s) already found", "Lancer/cmn/ShapeDB.cpp", 387, "", name);
                                }
                            }
                        }
                        else if (ini.is_value("dim"))
                        {
                            if (texture == 0)
                            {
                                ini.log_link("");
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\n'dim' field must be preceeded by 'texture_name' field", "Lancer/cmn/ShapeDB.cpp", 395, "");
                            }
                            else if (shape == null)
                            {
                                ini.log_link("");
                                Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\n'dim' field must be preceeded by 'shape_name' field", "Lancer/cmn/ShapeDB.cpp", 399, "");
                            }
                            else
                            {
                                float value(uint i)
                                {
                                    return (float)(!ini.is_value_empty(i) ? ini.value_num(i) : -1.0);
                                }
                                float lry = value(7);
                                float lrx = value(6);
                                float uly = value(5);
                                float ulx = value(4);
                                float h = (float)ini.value_num(3);
                                float w = (float)ini.value_num(2);
                                float y = (float)ini.value_num(1);
                                float x = (float)ini.value_num(0);
                                shape.set_rect(x, y, w, h, ulx, uly, lrx, lry);
                                shape = null;
                            }
                        }
                        else
                        {
                            string text = Text.Fit(CFormat.Sprintf("unknown [Shape] parameter %s", ini.get_name_ptr()), CRuntime.MAX_PATH - 1);
                            ini.log_link(text);
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s", "Lancer/cmn/ShapeDB.cpp", 420, text);
                        }
                    }
                }
                else if (ini.is_header("Shape"))
                {
                    shaped = true;
                    string name = "";
                    float x = 0.0f;
                    float y = 0.0f;
                    float w = 0.0f;
                    float h = 0.0f;
                    float ulx = -1.0f;
                    float uly = -1.0f;
                    float lrx = -1.0f;
                    float lry = -1.0f;

                    while (ini.read_value())
                    {
                        if (ini.is_value("name") || ini.is_value("shape_name"))
                        {
                            name = Text.Fit(ini.get_value_string(0), 259);
                        }
                        else if (ini.is_value("x"))
                        {
                            x = (float)ini.value_num(0);
                        }
                        else if (ini.is_value("y"))
                        {
                            y = (float)ini.value_num(0);
                        }
                        else if (ini.is_value("w"))
                        {
                            w = (float)ini.value_num(0);
                        }
                        else if (ini.is_value("h"))
                        {
                            h = (float)ini.value_num(0);
                        }
                        else if (ini.is_value("upper_left"))
                        {
                            ulx = (float)ini.value_num(0);
                            uly = (float)ini.value_num(1);
                        }
                        else if (ini.is_value("lower_right"))
                        {
                            lrx = (float)(ini.value_num(0) + 1.0);
                            lry = (float)(ini.value_num(1) + 1.0);
                        }
                        else if (ini.is_value("dim"))
                        {
                            x = (float)ini.value_num(0);
                            y = (float)ini.value_num(1);
                            w = (float)ini.value_num(2);
                            h = (float)ini.value_num(3);
                            ulx = (float)ini.value_num(4);
                            uly = (float)ini.value_num(5);
                            lrx = (float)ini.value_num(6);
                            lry = (float)ini.value_num(7);
                        }
                        else
                        {
                            ini.log_link("");
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: %s\nunknown shape parameter", "Lancer/cmn/ShapeDB.cpp", 483, "");
                        }
                    }

                    if (CRuntime.CharAt(name, 0) == 0)
                    {
                        ini.log_link("");
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nno shape name was specified", "Lancer/cmn/ShapeDB.cpp", 489, "");
                    }
                    else if (texture == 0)
                    {
                        ini.log_link("");
                        Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s", "Lancer/cmn/ShapeDB.cpp", 494, "bad texture id");
                    }
                    else
                    {
                        Shape found = this[Text.Fit(name, 23)];
                        if (found.texture != 0)
                        {
                            ini.log_link("");
                            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: %s\nshape name (%s) already found", "Lancer/cmn/ShapeDB.cpp", 501, "", name);
                        }
                        else
                        {
                            found.set_texture(texture);
                            found.set_rect(x, y, w, h, ulx, uly, lrx, lry);
                        }
                    }
                }
            }
        }
        else
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: unable to load ShapeDB file '%s'", "Lancer/cmn/ShapeDB.cpp", 514, file);
        }

        foreach (uint library in libraries)
        {
            ClientDALib.TextureLib.FreeLibrary(library);
        }
        ClientDALib.TextureLib.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, old_lod_min);

        return (int)size();
    }
}

public static partial class Globals
{
    public static void ShapeDB_LoadEquipment(EquipDescVector equipment, bool param)
    {
        foreach (EquipDesc item in equipment.equip)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(item.get_arch_id());
            if (arch != null && !item.is_internal() && item.is_equipped())
            {
                arch.cliObj!.load(param);
            }
        }
    }

    public static void HookUp(global::System.Func<object?> query)
    {
        global::Liberty.Rendering.Meshes.IMatHookUp? hookup = query() as global::Liberty.Rendering.Meshes.IMatHookUp;
        if (hookup != null)
        {
            hookup.HookUp();
        }
    }

    public static void ShapeDB_HookUpMaterials(int archetype)
    {
        if (DALib.Engine.IsArchetypeCompound(archetype))
        {
            DALib.Engine.EnumerateArchetypeParts(archetype, (parent, part) => HookUpPart(parent, part, null, null));
        }
        else
        {
            HookUpArchetypeLods(archetype);
        }
    }

    public static void ShapeDB_HookUpInstanceMaterials(int instance)
    {
        HookUpInstanceLods(instance);
        for (int child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = DALib.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
        {
            HookUpInstanceLods(child);
        }
    }
}

internal static partial class ShapeDB_cpp
{

    internal static void HookUpArchetypeLods(int archetype)
    {
        int count = 0;
        ClientDALib.Renderer!.GetArchetypeLodCount(archetype, out count);
        for (int i = 0; i < count; i++)
        {
            ClientDALib.Renderer.SetArchetypeLod(archetype, count - i - 1);
            HookUp(() =>
            {
                return ClientDALib.Renderer.QueryArchetype(archetype, typeof(global::Liberty.Rendering.Meshes.IMatHookUp));
            });
        }
    }

    internal static bool HookUpPart(int arg0, int part, global::Liberty.Engine.Scene.JointInfo? arg2, object? arg3)
    {
        HookUpArchetypeLods(part);
        return true;
    }

    internal static void HookUpInstanceLods(int instance)
    {
        int count = 0;
        ClientDALib.Renderer!.GetInstanceLodCount(instance, out count);
        for (int i = 0; i < count; i++)
        {
            ClientDALib.Renderer.SetInstanceLod(instance, count - i - 1);
            HookUp(() =>
            {
                return ClientDALib.Renderer.QueryInstance(instance, typeof(global::Liberty.Rendering.Meshes.IMatHookUp));
            });
        }
    }

    internal static global::Liberty.Graphics.GraphicsResult GetTextureID(string? name, ref uint id)
    {
        uint crcname = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(name));
        global::Liberty.Graphics.GraphicsResult result = ClientDALib.TextureLib!.GetTextureIdByCrc(crcname, true, out uint found);
        if (result == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            id = found;
        }
        return result;
    }

    internal static uint FindTexture(INI_Reader ini, string? name)
    {
        uint id = 0;
        if (GetTextureID(name, ref id) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            ini.log_link("");
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_WARNING), "%s(%d) : *** WARNING: '%s'\n\nmissing texture (%s)", "Lancer/cmn/ShapeDB.cpp", 250, "", name);
        }
        else
        {
            ClientDALib.TextureLib!.ReleaseTexture(id);
        }
        return id;
    }

    internal static bool OpenShapeFile(INI_Reader ini, string? file, global::Liberty.Files.FileSystems.FileSystem? dir)
    {
        string path;
        if (dir != null)
        {
            string dir_name = Text.Fit(dir.GetFileName(), CRuntime.MAX_PATH - 1);
            path = CRuntime._makepath(null, dir_name, file, null);
        }
        else
        {
            path = Text.Fit(file, CRuntime.MAX_PATH - 1);
        }
        return ini.open(path, false);
    }
}
