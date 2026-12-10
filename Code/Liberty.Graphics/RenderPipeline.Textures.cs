using System;
using Liberty.Graphics.Resources;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed unsafe partial class RenderPipeline
{
    public const uint SpecialId = uint.MaxValue;

    private readonly HandleTable<Texture> textures = new();
    private readonly uint[] stageTextures = new uint[StageCount];

    private Texture? TextureOf(uint id) => id == 0 || id == SpecialId ? null : textures.Get(id);

    private void UnbindTexture(uint id)
    {
        for (int stage = 0; stage < StageCount; stage++)
        {
            if (stageTextures[stage] == id)
            {
                stageTextures[stage] = 0;
                StageTextureChanged((uint)stage);
            }
        }
    }

    public GraphicsResult CreateTexture(int width, int height, PixelFormat format, int levels, out uint id)
    {
        id = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        SurfaceFormat surfaceFormat = SurfaceFormats.FromPixelFormat(format);
        if (surfaceFormat == SurfaceFormat.Unknown)
        {
            Log.Notice("RenderPipeline: create_texture: cannot find suitable texture format.");
            return GraphicsResult.Failed;
        }
        Texture? texture = Texture.Create(device, surfaceFormat, width, height, levels, cube: false);
        if (texture == null)
        {
            return GraphicsResult.Failed;
        }
        id = textures.Add(texture);
        return GraphicsResult.Ok;
    }

    public GraphicsResult DestroyTexture(uint id)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        Texture? texture = id == 0 || id == SpecialId ? null : textures.Remove(id);
        if (texture == null)
        {
            Log.Warning("destroy_texture: invalid texture");
            return GraphicsResult.Invalid;
        }
        UnbindTexture(id);
        texture.Dispose();
        return GraphicsResult.Ok;
    }

    public GraphicsResult IsTexture(uint id) => device != null && TextureOf(id) != null ? GraphicsResult.Ok : GraphicsResult.Failed;

    private static bool TrySubsurface(Texture texture, uint subsurface, out int face, out int level)
    {
        face = texture.IsCube ? (int)subsurface : 0;
        level = texture.IsCube ? 0 : (int)subsurface;
        return subsurface < (texture.IsCube ? 6u : (uint)texture.Levels);
    }

    public GraphicsResult LockTexture(uint id, uint subsurface, out LockedLevel locked)
    {
        locked = default;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        Texture? texture = TextureOf(id);
        if (texture == null)
        {
            return GraphicsResult.Invalid;
        }
        if (!TrySubsurface(texture, subsurface, out int face, out int level))
        {
            return GraphicsResult.Failed;
        }
        byte* pixels = texture.Lock(face, level, out int pitch);
        if (pixels == null)
        {
            return GraphicsResult.Failed;
        }
        locked = new LockedLevel
        {
            Width = (uint)texture.LevelWidth(level),
            Height = (uint)texture.LevelHeight(level),
            Pitch = (uint)pitch,
            Pixels = pixels,
            PixelFormat = SurfaceFormats.ToPixelFormat(texture.Format),
        };
        return GraphicsResult.Ok;
    }

    public GraphicsResult UnlockTexture(uint id, uint subsurface)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        Texture? texture = TextureOf(id);
        if (texture == null)
        {
            return GraphicsResult.Invalid;
        }
        if (!TrySubsurface(texture, subsurface, out int face, out int level))
        {
            return GraphicsResult.Failed;
        }
        texture.Unlock(face, level);
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetTextureFormat(uint id, out PixelFormat format)
    {
        format = PixelFormat.Unknown;
        Texture? texture = device != null ? TextureOf(id) : null;
        if (texture == null)
        {
            Log.Warning("get_texture_format: invalid texture");
            return GraphicsResult.Invalid;
        }
        format = SurfaceFormats.ToPixelFormat(texture.Format);
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetTextureSize(uint id, out uint width, out uint height, out uint levels)
    {
        width = height = levels = 0;
        Texture? texture = device != null ? TextureOf(id) : null;
        if (texture == null)
        {
            Log.Warning("get_texture_dim: invalid texture");
            return GraphicsResult.Failed;
        }
        width = (uint)texture.Width;
        height = (uint)texture.Height;
        levels = texture.IsCube ? 6u : (uint)texture.Levels;
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetTextureLevel(uint id, uint subsurface, int width, int height, int stride, PixelFormat format, void* pixels, void* alpha, byte* palette)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        Texture? texture = TextureOf(id);
        if (texture == null)
        {
            Log.Warning(" set_texture_level_data: invalid texture handle passsed");
            return GraphicsResult.Invalid;
        }
        if (format == PixelFormat.Unknown)
        {
            Log.Warning(" set_texture_level_data: invalid src format passed");
            return GraphicsResult.Invalid;
        }

        UnbindTexture(id);
        if (subsurface != 0 && pipelineStates[(int)PipelineState.TextureLod] == 0)
        {
            return GraphicsResult.Ok;
        }
        if (!TrySubsurface(texture, subsurface, out int face, out int level))
        {
            return GraphicsResult.Failed;
        }

        int levelWidth = texture.LevelWidth(level);
        int levelHeight = texture.LevelHeight(level);
        PixelFormat destinationFormat = SurfaceFormats.ToPixelFormat(texture.Format);
        PixelLayout destinationLayout = SurfaceFormats.Layout(SurfaceFormats.FromPixelFormat(destinationFormat));
        bool sourceFourCC = format >= PixelFormat.Dxt1;
        if (SurfaceFormats.IsCompressed(texture.Format) || sourceFourCC || destinationLayout.Bits == 0)
        {
            if (destinationFormat != format || width != levelWidth || height != levelHeight)
            {
                Log.Warning("set_texture_level_data: compressed data of another format or size");
                return GraphicsResult.Failed;
            }
            texture.Upload(face, level, (byte*)pixels, SurfaceFormats.RowBytes(texture.Format, levelWidth));
            TextureLevelWritten(id, texture, face, level, (byte*)pixels, SurfaceFormats.LevelSize(texture.Format, levelWidth, levelHeight));
            return GraphicsResult.Ok;
        }

        int pitch = SurfaceFormats.RowBytes(texture.Format, levelWidth);
        byte[] converted = new byte[pitch * levelHeight];
        fixed (byte* destination = converted)
        {
            PixelConversion.Convert(destination, levelWidth, levelHeight, pitch, destinationLayout, (byte*)pixels, width, height, stride,
                SurfaceFormats.Layout(SurfaceFormats.FromPixelFormat(format)), palette, (byte*)alpha);
            texture.Upload(face, level, destination, pitch);
            TextureLevelWritten(id, texture, face, level, destination, converted.Length);
        }
        return GraphicsResult.Ok;
    }

    public static GraphicsResult GetDdsInfo(ReadOnlySpan<byte> file, out DdsInfo info) => Dds.GetInfo(file, out info);

    public GraphicsResult LoadDds(ReadOnlySpan<byte> file, bool cube, string? name, out uint id)
    {
        id = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (cube && abilities[(int)DeviceAbility.TextureCubeMaps] == 0)
        {
            return GraphicsResult.NotImplemented;
        }
        Texture? texture = Dds.Load(device, file, cube);
        if (texture == null)
        {
            return GraphicsResult.Failed;
        }
        id = textures.Add(texture);
        CensusDdsFile(id, texture, file);
        if (name != null)
        {
            SetTextureName(id, name);
        }
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetTextureName(uint id, string? name)
    {
        Texture? texture = device != null ? TextureOf(id) : null;
        if (texture == null)
        {
            return GraphicsResult.Invalid;
        }
        texture.Name = name;
        CensusTextureName(id, name);
        return GraphicsResult.Ok;
    }

    public GraphicsResult SetTexture(uint stage, uint id)
    {
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (stage >= StageCount)
        {
            return GraphicsResult.Invalid;
        }
        if (pipelineStates[(int)PipelineState.Texture] == 0)
        {
            return GraphicsResult.Ok;
        }
        id = id == SpecialId ? 0 : id;
        if (stageTextures[stage] != id)
        {
            stageTextures[stage] = id;
            StageTextureChanged(stage);
        }
        return GraphicsResult.Ok;
    }

    public GraphicsResult GetTexture(uint stage, out uint id)
    {
        id = 0;
        if (device == null)
        {
            return GraphicsResult.Failed;
        }
        if (stage >= StageCount)
        {
            return GraphicsResult.Invalid;
        }
        id = pipelineStates[(int)PipelineState.Texture] != 0 ? stageTextures[stage] : 0;
        return GraphicsResult.Ok;
    }

    private void ResetStageTexture(uint stage)
    {
        stageTextures[stage] = 0;
        StageTextureChanged(stage);
    }

    private void StopTextures()
    {
        foreach (Texture texture in textures.Values)
        {
            texture.Dispose();
        }
        textures.Clear();
        Array.Clear(stageTextures);
    }
}
