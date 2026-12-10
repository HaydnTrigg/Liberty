
namespace Liberty.Client;
using static Liberty.Client.SwappedMaterial_cpp;

public partial class SwappedMaterial
{
    public SwappedMaterial()
    {
        reset();
    }

    public void reset()
    {
        material = null;
        texture = null;
        texture_id = 0;
        swap_id = 0;
        swapped = false;
    }

    protected virtual void Destruct()
    {
        release();
    }

    public void Delete() => Destruct();

    public void release()
    {
        restore();
        malloc_strfree(ref material);
        malloc_strfree(ref texture);
        release_textures();
        reset();
    }

    private bool load()
    {
        global::Liberty.Rendering.Materials.IMaterial? mat = FindMaterial(material);
        if (mat == null)
        {
            return false;
        }

        bool found = ForEachTextureOption(mat, (uint arg0, global::Liberty.Rendering.Materials.MaterialOptionValue value) =>
        {
            malloc_strcpy(ref texture, value.Text);
            uint id = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(texture));
            global::Liberty.Graphics.GraphicsResult result = ClientDALib.TextureLib!.GetTextureIdByCrc(id, true, out uint found_id);
            if (result == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                texture_id = found_id;
            }
        });
        if (!found)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot find Dt_name parameter in material %s", "Lancer/cmn/SwappedMaterial.cpp", 182, get_material());
        }

        return true;
    }

    private void set_texture(string? name)
    {
        global::Liberty.Rendering.Materials.IMaterial? mat = FindMaterial(material);
        if (mat == null)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: cannot find material name %s\n", "Lancer/cmn/SwappedMaterial.cpp", 194, get_material());
            return;
        }

        bool found = ForEachTextureOption(mat, (uint index, global::Liberty.Rendering.Materials.MaterialOptionValue value) =>
        {
            value.Text = name;
            mat.SetOptionValue((int)index, value);
        });
        if (!found)
        {
            Fdump.Report(Fdump.ErrorCode(Fdump.ERR_GENERAL, Fdump.SEV_ERROR), "%s(%d) : *** ERROR: Cannot find Dt_name parameter in material %s", "Lancer/cmn/SwappedMaterial.cpp", 205, get_material());
        }

        mat.Verify(0, 1.0f);
    }

    public bool set_material(string? name)
    {
        malloc_strcpy(ref material, name);
        bool result = load();
        swapped = false;
        return result;
    }

    public void swap(string? name, string? file)
    {
        restore();

        global::Liberty.Files.FileSystems.FileSystem? fs = null;
        DAEngine_create_filesystem(file, ref fs, "UTF");
        uint id = global::Liberty.Engine.Components.DacomCrc.Compute(CRuntime.Ansi(name));
        uint found;
        if (ClientDALib.TextureLib!.LoadTexture(fs, name) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            uint library;
            ClientDALib.TextureLib.LoadLibrary(fs, out library);
            if (ClientDALib.TextureLib.GetTextureIdByCrc(id, true, out found) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                swap_id = found;
            }
            ClientDALib.TextureLib.FreeLibrary(library);
        }
        else
        {
            if (ClientDALib.TextureLib.GetTextureIdByCrc(id, true, out found) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                swap_id = found;
            }
        }
        DAEngine_release_filesystem(ref fs);

        set_texture(name);
        swapped = true;
    }
}

public static partial class Globals
{
    public static bool ForEachTextureOption(global::Liberty.Rendering.Materials.IMaterial? material, global::System.Action<uint, global::Liberty.Rendering.Materials.MaterialOptionValue> use)
    {
        uint options;
        options = (uint)material!.OptionCount;

        bool found = false;
        for (uint i = 0; i < options; i++)
        {
            global::Liberty.Rendering.Materials.MaterialOption option;
            material.GetOption((int)i, out option);
            if (string.CompareOrdinal(option.Name, "Dt_name") == 0)
            {
                global::Liberty.Rendering.Materials.MaterialOptionValue value;
                material.GetOptionValue((int)i, out value);
                if (value.Type == global::Liberty.Rendering.Materials.MaterialOptionType.TextureName)
                {
                    use(i, value);
                    found = true;
                }
            }
        }
        return found;
    }
}

internal static partial class SwappedMaterial_cpp
{
    internal static global::Liberty.Rendering.Materials.IMaterial? FindMaterial(string? name)
    {
        uint count;
        count = (uint)ClientDALib.MaterialLib!.GetMaterialCount(0);

        for (uint i = 0; i < count; i++)
        {
            global::Liberty.Rendering.Materials.IMaterial? found = null;
            found = ClientDALib.MaterialLib.GetMaterial(0, (int)i);

            string buffer;
            buffer = Text.Fit(found!.Name, 1022);
            if (CRuntime.StrICmp(buffer, name, name!.Length) == 0)
            {
                return found;
            }

        }
        return null;
    }
}
