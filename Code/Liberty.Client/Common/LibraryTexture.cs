namespace Liberty.Client.Common;

public class LibraryTexture
{
    public LibraryTexture()
    {
        Texture = 0;
        HasAlpha = -1;
    }

    protected virtual void Destruct()
    {
        Release();
    }

    public void Delete() => Destruct();

    public void Release()
    {
        if (Texture != 0)
        {
            RenderHost.Textures!.ReleaseTexture(Texture);
            Texture = 0;
        }
    }

    public uint GetPipelineHandle(uint frame)
    {
        return GetPipelineTexture(frame);
    }

    public uint Texture;

    public int HasAlpha;

    internal static global::Liberty.Graphics.GraphicsResult GetTextureId(string? name, ref uint id)
    {
        uint nameCrc = global::Liberty.Engine.Components.DacomCrc.Compute(name);
        global::Liberty.Graphics.GraphicsResult result = RenderHost.Textures!.GetTextureIdByCrc(nameCrc, true, out uint found);
        if (result == global::Liberty.Graphics.GraphicsResult.Ok)
        {
            id = found;
        }
        return result;
    }

    public static bool QueryAlpha(LibraryTexture? texture)
    {
        if (texture!.HasAlpha < 0)
        {
            PixelFormatId format = new PixelFormatId();
            RenderHost.Textures!.GetTextureFormat(texture.Texture, out format.Format);
            texture.HasAlpha = format.IsCompressed() || format.HasAlpha() ? 1 : 0;
        }
        return texture.HasAlpha != 0;
    }

    public void Load(string? name)
    {
        Release();

        if (GetTextureId(name, ref Texture) != global::Liberty.Graphics.GraphicsResult.Ok)
        {
            GameLog.Error($"texture ({name}) is not defined");
        }
    }

    public uint GetPipelineTexture(uint frame)
    {
        if (Texture == 0)
        {
            return 0;
        }

        global::Liberty.Graphics.Textures.TextureFrame image;
        RenderHost.Textures!.GetFrame(Texture, frame, out image);
        return image.Texture;
    }

    public void Set(uint id)
    {
        Release();
        Texture = id;
        if (Texture != 0)
        {
            RenderHost.Textures!.AddReference(Texture, false, out _);
        }
    }
}
