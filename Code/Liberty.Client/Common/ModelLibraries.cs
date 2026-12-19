using System.Collections.Generic;
using Liberty.Files.Utf;
using Liberty.Graphics.Textures;
using Liberty.Rendering.Materials;
using Liberty.Rendering.Meshes;

namespace Liberty.Client.Common;

public class ModelLibraries
{
    public ModelLibraries(uint id) => this.Id = id;

    public void Activate()
    {
        if (Materials != MaterialSet.None)
        {
            RenderHost.Materials.VerifyLibrary(Materials);
            RenderHost.Materials.UpdateLibrary(Materials, 0.0f);
        }
    }

    public int Release()
    {
        if (--ReferenceCount <= 0)
        {
            Unload();
        }
        return ReferenceCount;
    }

    public void Unload()
    {
        if (Textures != TextureSet.None)
        {
            Textures.Dispose();
            Textures = TextureSet.None;
        }
        Materials.Dispose();
        Materials = MaterialSet.None;
        if (Animations != null)
        {
            RenderHost.Animations.FreeLibrary(Animations);
            Animations = null;
        }
        Meshes.Dispose();
        Meshes = VMeshSet.None;
    }

    public uint Id;
    public TextureSet Textures = TextureSet.None;
    public MaterialSet Materials = MaterialSet.None;
    public VMeshSet Meshes = VMeshSet.None;
    public IReadOnlyList<MaterialAnimationData>? Animations;
    public int ReferenceCount = 1;

    public bool LoadTextures(UtfEntry root, int maxSize)
    {
        uint previousLodLoadMin = 0;
        bool limited = PerformanceOptions.GetEnumOption(PerformanceOptions.EnumOptionType.HighDetailTextures) < 1.0f;
        if (limited)
        {
            if (maxSize == 0)
            {
                return false;
            }
            if (maxSize < 0)
            {
                maxSize = 128;
            }
            previousLodLoadMin = RenderHost.Textures.LodLoadMin;
            RenderHost.Textures.LodLoadMin = (uint)maxSize;
        }

        Textures = RenderHost.Textures.LoadLibrary(root);
        if (limited)
        {
            RenderHost.Textures.LodLoadMin = previousLodLoadMin;
        }
        return Textures != TextureSet.None;
    }
}
