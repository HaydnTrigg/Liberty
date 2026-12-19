using System;
using Liberty.Files.Utf;
using Liberty.Graphics.Textures;
using Liberty.Platform;
using Liberty.Rendering.Materials;

namespace Liberty.Client.Common;

public class SwappedMaterial
{
    private void ReleaseTextures()
    {
        _ownTexture.Dispose();
        _ownTexture = TextureLease.None;
        _swappedTexture.Dispose();
        _swappedTexture = TextureLease.None;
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

    public string? Material { get; private set; }

    private string? _ownTextureName;

    private TextureLease _ownTexture = TextureLease.None;

    private TextureLease _swappedTexture = TextureLease.None;
    private bool _swapped;

    public SwappedMaterial() => Reset();

    public void Reset()
    {
        Material = null;
        _ownTextureName = null;
        _ownTexture = TextureLease.None;
        _swappedTexture = TextureLease.None;
        _swapped = false;
    }

    public virtual void Delete() => Release();

    public void Release()
    {
        Restore();
        Material = null;
        _ownTextureName = null;
        ReleaseTextures();
        Reset();
    }

    private bool Load()
    {
        if (FindMaterial(Require(Material)) is not { } material)
        {
            return false;
        }

        if (material.DiffuseTexture is MaterialTexture texture)
        {
            _ownTextureName = texture.Name;
            TextureLease found = RenderHost.Textures.Acquire(DacomCrc.Compute(Require(_ownTextureName)));
            if (found != TextureLease.None)
            {
                _ownTexture = found;
            }
        }
        else
        {
            Log.Error($"Cannot find Dt_name parameter in material {Material}");
        }

        return true;
    }

    private void SetTexture(string? name)
    {
        if (FindMaterial(Require(Material)) is not { } material)
        {
            Log.Error($"cannot find material name {Material}");
            return;
        }

        if (material.DiffuseTexture is MaterialTexture texture)
        {
            texture.Name = name;
        }
        else
        {
            Log.Error($"Cannot find Dt_name parameter in material {Material}");
        }

        material.Verify();
    }

    public bool SetMaterial(string name)
    {
        Material = name;
        bool result = Load();
        _swapped = false;
        return result;
    }

    public void Swap(string? name, string? file)
    {
        Restore();

        using UtfArchive? archive = DataFiles.OpenArchive(file);
        ArgumentNullException.ThrowIfNull(name);
        uint id = DacomCrc.Compute(name);
        TextureSet library = TextureSet.None;
        if (!RenderHost.Textures.LoadTexture(archive?.Root, name))
        {
            library = RenderHost.Textures.LoadLibrary(archive?.Root);
        }
        TextureLease found = RenderHost.Textures.Acquire(id);
        if (found != TextureLease.None)
        {
            _swappedTexture = found;
        }
        library.Dispose();

        SetTexture(name);
        _swapped = true;
    }

    internal static MaterialBase? FindMaterial(string name)
    {
        uint count;
        count = (uint)RenderHost.Materials.MaterialCount;

        for (uint materialIndex = 0; materialIndex < count; materialIndex++)
        {
            MaterialBase found = ListedMaterial((int)materialIndex);
            if (found.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            {
                return found;
            }
        }
        return null;
    }

    private static MaterialBase ListedMaterial(int index) =>
        RenderHost.Materials.GetMaterial(index) ?? throw new InvalidOperationException($"The batcher has no material {index}.");
}
