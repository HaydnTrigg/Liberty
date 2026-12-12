namespace Liberty.Client.Common;

public class ModelLibraries
{
    public ModelLibraries(uint id)
    {
        this.Id = id;
    }

    public void Activate()
    {
        if (Materials != NoLibrary)
        {
            RenderHost.Batcher.VerifyLibrary(Materials, 0, 1.0f);
            RenderHost.Batcher.UpdateLibrary(Materials, 0.0f);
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
        if (Textures != NoLibrary)
        {
            RenderHost.Textures!.FreeLibrary(Textures);
            Textures = NoLibrary;
        }
        if (Materials != NoLibrary)
        {
            RenderHost.Batcher.FreeLibrary(Materials);
            Materials = NoLibrary;
        }
        if (Animations != null)
        {
            RenderHost.Animations.FreeLibrary(Animations);
            Animations = null;
        }
        if (Meshes != null)
        {
            RenderHost.Meshes.FreeLibrary(Meshes);
            Meshes = null;
        }
    }

    public uint Id;
    public uint Textures = NoLibrary;
    public uint Materials = NoLibrary;
    public global::System.Collections.Generic.IReadOnlyList<global::Liberty.Rendering.Meshes.VMeshEntry>? Meshes;
    public global::System.Collections.Generic.IReadOnlyList<global::Liberty.Rendering.Materials.MaterialAnimationData>? Animations;
    public int ReferenceCount = 1;

    internal const uint NoLibrary = 4294967295;

    public bool LoadTextures(global::Liberty.Files.FileSystems.FileSystem? fileSystem, int maxSize)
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
            previousLodLoadMin = RenderHost.Textures!.GetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin);
            RenderHost.Textures!.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, (uint)maxSize);
        }

        global::Liberty.Graphics.GraphicsResult result = RenderHost.Textures!.LoadLibrary(fileSystem, out Textures);
        if (limited)
        {
            RenderHost.Textures!.SetState(global::Liberty.Graphics.Textures.TextureLibraryState.LodLoadMin, previousLodLoadMin);
        }
        return result >= global::Liberty.Graphics.GraphicsResult.Ok;
    }
}
