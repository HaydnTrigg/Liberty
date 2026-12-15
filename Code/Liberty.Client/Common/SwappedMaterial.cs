using System;

namespace Liberty.Client.Common;

public class SwappedMaterial
{
    public string? GetMaterial()
    {
        return _materialName;
    }

    private void ReleaseTextures()
    {
        if (_ownTextureId != 0)
        {
            RenderHost.Textures.ReleaseTexture(_ownTextureId);
            _ownTextureId = 0;
        }
        if (_swappedTextureId != 0)
        {
            RenderHost.Textures.ReleaseTexture(_swappedTextureId);
            _swappedTextureId = 0;
        }
    }

    private void Restore()
    {
        if (_swapped)
        {
            SetTexture(_ownTextureName);
            ReleaseTextures();
            _swapped = false;
        }
    }

    private string? _materialName;

    private string? _ownTextureName;

    private uint _ownTextureId;

    private uint _swappedTextureId;
    private bool _swapped;

    public SwappedMaterial()
    {
        Reset();
    }

    public void Reset()
    {
        _materialName = null;
        _ownTextureName = null;
        _ownTextureId = 0;
        _swappedTextureId = 0;
        _swapped = false;
    }

    protected virtual void Destruct()
    {
        Release();
    }

    public void Delete() => Destruct();

    public void Release()
    {
        Restore();
        HeapStrings.Free(ref _materialName);
        HeapStrings.Free(ref _ownTextureName);
        ReleaseTextures();
        Reset();
    }

    private bool Load()
    {
        global::Liberty.Rendering.Materials.IMaterial? material = FindMaterial(Require(_materialName));
        if (material == null)
        {
            return false;
        }

        bool found = ForEachTextureOption(material, (uint optionIndex, global::Liberty.Rendering.Materials.MaterialOptionValue value) =>
        {
            HeapStrings.Copy(ref _ownTextureName, value.Text);
            uint id = global::Liberty.Engine.Components.DacomCrc.Compute(Require(_ownTextureName));
            global::Liberty.Graphics.GraphicsResult result = RenderHost.Textures.GetTextureIdByCrc(id, true, out uint foundId);
            if (result == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                _ownTextureId = foundId;
            }
        });
        if (!found)
        {
            GameLog.Error($"Cannot find Dt_name parameter in material {GetMaterial()}");
        }

        return true;
    }

    private void SetTexture(string? name)
    {
        global::Liberty.Rendering.Materials.IMaterial? material = FindMaterial(Require(_materialName));
        if (material == null)
        {
            GameLog.Error($"cannot find material name {GetMaterial()}");
            return;
        }

        bool found = ForEachTextureOption(material, (uint optionIndex, global::Liberty.Rendering.Materials.MaterialOptionValue value) =>
        {
            value.Text = name;
            material.SetOptionValue((int)optionIndex, value);
        });
        if (!found)
        {
            GameLog.Error($"Cannot find Dt_name parameter in material {GetMaterial()}");
        }

        material.Verify(0, 1.0f);
    }

    public bool SetMaterial(string name)
    {
        HeapStrings.Copy(ref _materialName, name);
        bool result = Load();
        _swapped = false;
        return result;
    }

    public void Swap(string? name, string? file)
    {
        Restore();

        global::Liberty.Files.FileSystems.FileSystem? fileSystem = null;
        DataFiles.CreateFileSystem(file, ref fileSystem, "UTF");
        ArgumentNullException.ThrowIfNull(name);
        uint id = global::Liberty.Engine.Components.DacomCrc.Compute(name);
        uint found;
        if (RenderHost.Textures.LoadTexture(fileSystem, name) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            uint library;
            RenderHost.Textures.LoadLibrary(fileSystem, out library);
            if (RenderHost.Textures.GetTextureIdByCrc(id, true, out found) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                _swappedTextureId = found;
            }
            RenderHost.Textures.FreeLibrary(library);
        }
        else
        {
            if (RenderHost.Textures.GetTextureIdByCrc(id, true, out found) == global::Liberty.Graphics.GraphicsResult.Ok)
            {
                _swappedTextureId = found;
            }
        }
        DataFiles.ReleaseFileSystem(ref fileSystem);

        SetTexture(name);
        _swapped = true;
    }

    public static bool ForEachTextureOption(global::Liberty.Rendering.Materials.IMaterial material, global::System.Action<uint, global::Liberty.Rendering.Materials.MaterialOptionValue> use)
    {
        uint optionCount;
        optionCount = (uint)material.OptionCount;

        bool found = false;
        for (uint optionIndex = 0; optionIndex < optionCount; optionIndex++)
        {
            global::Liberty.Rendering.Materials.MaterialOption option;
            material.GetOption((int)optionIndex, out option);
            if (string.CompareOrdinal(option.Name, "Dt_name") == 0)
            {
                global::Liberty.Rendering.Materials.MaterialOptionValue value;
                material.GetOptionValue((int)optionIndex, out value);
                if (value.Type == global::Liberty.Rendering.Materials.MaterialOptionType.TextureName)
                {
                    use(optionIndex, value);
                    found = true;
                }
            }
        }
        return found;
    }

    internal static global::Liberty.Rendering.Materials.IMaterial? FindMaterial(string name)
    {
        uint count;
        count = (uint)RenderHost.Batcher.GetMaterialCount(0);

        for (uint materialIndex = 0; materialIndex < count; materialIndex++)
        {
            global::Liberty.Rendering.Materials.IMaterial found = ListedMaterial((int)materialIndex);
            if (found.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return found;
            }
        }
        return null;
    }

    private static global::Liberty.Rendering.Materials.IMaterial ListedMaterial(int index) =>
        RenderHost.Batcher.GetMaterial(0, index) ?? throw new InvalidOperationException($"The batcher has no material {index}.");
}
