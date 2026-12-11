
using System.Collections.Generic;
using System.IO;
using System;
namespace Liberty.Client;
using static Liberty.Client.ShapeDB_cpp;

public partial class TextureRef
{
    public void load(string? name)
    {
        release();

        if (GetTextureID(name, ref texture) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Error($"Lancer/cmn/ShapeDB.cpp(125) : *** ERROR: texture ({name}) is not defined");
        }
    }

    public uint get_rp_texture(uint frame)
    {
        if (texture == 0)
        {
            return 0;
        }

        global::Liberty.Graphics.Textures.TextureFrame image;
        RenderHost.Textures!.GetFrame(texture, frame, out image);
        return image.Texture;
    }

    public void set(uint id)
    {
        release();
        texture = id;
        if (texture != 0)
        {
            RenderHost.Textures!.AddReference(texture, false, out _);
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
        RenderHost.Textures!.GetFrame(texture, 0, out image);
        RenderHost.Pipeline.GetTextureSize(image.Texture, out tex_width, out tex_height);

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

    }
}

public partial class ShapeMap
{
    public void unload()
    {
        foreach (Shape shape in shapes.Values)
        {
            shape.release();
        }
        clear();
    }

    public void load(string? file, global::Liberty.Files.FileSystems.FileSystem? dir)
    {
        INI_Reader ini = new();
        List<uint> libraries = [];

        uint old_lod_min = 0;
        old_lod_min = RenderHost.Textures!.GetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin);
        RenderHost.Textures.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, 0);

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

                            string name = ini.get_value_string(0);
                            if (name.Length != 0 && !string.Equals(current, name, StringComparison.OrdinalIgnoreCase))
                            {
                                current = name;

                                global::Liberty.Files.FileSystems.FileSystem? fs = null;
                                try
                                {
                                    global::Liberty.Files.FileSystems.OpenDescription desc = new(current);
                                    if (global::Liberty.Files.FileSystems.DataFolder.Files!.CreateInstance(desc, out fs) == global::Liberty.Files.FileSystems.GenResult.Ok)
                                    {
                                        uint library;
                                        RenderHost.Textures.LoadLibrary(fs, out library);
                                        libraries.Add(library);
                                    }
                                    else
                                    {
                                        GameLog.Error($"Lancer/cmn/ShapeDB.cpp(329) : *** ERROR: \nfile not found ({current})");
                                    }
                                }
                                finally
                                {
                                    fs?.Release();
                                }
                            }
                        }
                        else if (ini.is_value("name") || ini.is_value("texture_name"))
                        {
                            if (!shaped)
                            {
                                GameLog.Error("Lancer/cmn/ShapeDB.cpp(337) : *** ERROR: \nshape definition never followed texture");
                            }

                            shape = null;
                            shaped = false;
                            string name = ini.get_value_string(0);
                            texture = FindTexture(name);
                        }
                        else if (ini.is_value("shape_name"))
                        {
                            shaped = true;
                            if (texture == 0)
                            {
                                GameLog.Error("Lancer/cmn/ShapeDB.cpp(350) : *** ERROR: \n'shape_name' field must be preceeded by valid 'texture_name' field");
                                continue;
                            }

                            string name = ini.get_value_string(0);
                            Shape found = this[name!];
                            if (found.texture == 0)
                            {
                                found.set_texture(texture);
                                shape = found;
                            }
                            else
                            {
                                shape = null;
                                GameLog.Error($"Lancer/cmn/ShapeDB.cpp(364) : *** ERROR: \nshape name ({name}) already found");
                            }
                        }
                        else if (ini.is_value("tex_shape"))
                        {
                            shape = null;
                            texture = 0;
                            if (!shaped)
                            {
                                GameLog.Error("Lancer/cmn/ShapeDB.cpp(373) : *** ERROR: \nshape definition never followed texture");
                            }

                            string? name = ini.get_value_string(0);
                            uint id = FindTexture(name);
                            if (id != 0)
                            {
                                Shape found = this[name!];
                                if (found.texture == 0)
                                {
                                    found.set_texture(id);
                                }
                                else
                                {
                                    GameLog.Error($"Lancer/cmn/ShapeDB.cpp(387) : *** ERROR: \nshape name ({name}) already found");
                                }
                            }
                        }
                        else if (ini.is_value("dim"))
                        {
                            if (texture == 0)
                            {
                                GameLog.Error("Lancer/cmn/ShapeDB.cpp(395) : *** ERROR: \n'dim' field must be preceeded by 'texture_name' field");
                            }
                            else if (shape == null)
                            {
                                GameLog.Error("Lancer/cmn/ShapeDB.cpp(399) : *** ERROR: \n'dim' field must be preceeded by 'shape_name' field");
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
                            string text = $"unknown [Shape] parameter {ini.get_name_ptr()}";
                            GameLog.Warning($"Lancer/cmn/ShapeDB.cpp(420) : *** WARNING: {text}");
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
                            name = ini.get_value_string(0);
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
                            GameLog.Warning("Lancer/cmn/ShapeDB.cpp(483) : *** WARNING: \nunknown shape parameter");
                        }
                    }

                    if (name.Length == 0)
                    {
                        GameLog.Error("Lancer/cmn/ShapeDB.cpp(489) : *** ERROR: \nno shape name was specified");
                    }
                    else if (texture == 0)
                    {
                        GameLog.Error("Lancer/cmn/ShapeDB.cpp(494) : *** ERROR: bad texture id");
                    }
                    else
                    {
                        Shape found = this[name!];
                        if (found.texture != 0)
                        {
                            GameLog.Error($"Lancer/cmn/ShapeDB.cpp(501) : *** ERROR: \nshape name ({name}) already found");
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
            GameLog.Error($"Lancer/cmn/ShapeDB.cpp(514) : *** ERROR: unable to load ShapeDB file '{file}'");
        }

        foreach (uint library in libraries)
        {
            RenderHost.Textures.FreeLibrary(library);
        }
        RenderHost.Textures.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, old_lod_min);

    }
}

public static partial class Globals
{
    public static void ShapeDB_LoadEquipment(EquipDescVector equipment)
    {
        foreach (EquipDesc item in equipment.equip)
        {
            Archetype.Equipment? arch = Archetype.GetEquipment(item.get_arch_id());
            if (arch != null && !item.is_internal() && item.is_equipped())
            {
                arch.cliObj!.load();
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
        if (EngineHost.Engine.IsArchetypeCompound(archetype))
        {
            EngineHost.Engine.EnumerateArchetypeParts(archetype, (parent, part) => HookUpPart(part));
        }
        else
        {
            HookUpArchetypeLods(archetype);
        }
    }

    public static void ShapeDB_HookUpInstanceMaterials(int instance)
    {
        HookUpInstanceLods(instance);
        for (int child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, -1);
            child != -1; child = EngineHost.Engine.GetInstanceChildNext(instance, global::Liberty.Engine.Scene.EngineFlags.DontRecurse, child))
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
        RenderHost.Renderer.GetArchetypeLodCount(archetype, out count);
        for (int i = 0; i < count; i++)
        {
            RenderHost.Renderer.SetArchetypeLod(archetype, count - i - 1);
            HookUp(() =>
            {
                return RenderHost.Renderer.QueryArchetype(archetype, typeof(global::Liberty.Rendering.Meshes.IMatHookUp));
            });
        }
    }

    internal static bool HookUpPart(int part)
    {
        HookUpArchetypeLods(part);
        return true;
    }

    internal static void HookUpInstanceLods(int instance)
    {
        int count = 0;
        RenderHost.Renderer.GetInstanceLodCount(instance, out count);
        for (int i = 0; i < count; i++)
        {
            RenderHost.Renderer.SetInstanceLod(instance, count - i - 1);
            HookUp(() =>
            {
                return RenderHost.Renderer.QueryInstance(instance, typeof(global::Liberty.Rendering.Meshes.IMatHookUp));
            });
        }
    }

    internal static global::Liberty.Graphics.GraphicsResult GetTextureID(string? name, ref uint id)
    {
        uint crcname = global::Liberty.Engine.Components.DacomCrc.Compute(name);
        global::Liberty.Graphics.GraphicsResult result = RenderHost.Textures!.GetTextureIdByCrc(crcname, true, out uint found);
        if (result == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            id = found;
        }
        return result;
    }

    internal static uint FindTexture(string? name)
    {
        uint id = 0;
        if (GetTextureID(name, ref id) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Warning($"Lancer/cmn/ShapeDB.cpp(250) : *** WARNING: ''\n\nmissing texture ({name})");
        }
        else
        {
            RenderHost.Textures!.ReleaseTexture(id);
        }
        return id;
    }

    internal static bool OpenShapeFile(INI_Reader ini, string? file, global::Liberty.Files.FileSystems.FileSystem? dir)
    {
        string path;
        if (dir != null)
        {
            path = Path.Join(dir.GetFileName(), file);
        }
        else
        {
            path = file;
        }
        return ini.open(path);
    }
}
