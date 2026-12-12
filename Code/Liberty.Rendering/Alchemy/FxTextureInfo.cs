using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxTextureInfo(TextureLibrary textures)
{
    public uint NameCrc;

    public uint Texture = TextureLibrary.InvalidId;

    public TextureFrame Frame;

    public uint FrameCount;

    public void Release()
    {
        if (Texture != TextureLibrary.InvalidId)
        {
            textures.ReleaseReference(Texture);
            Texture = TextureLibrary.InvalidId;
        }
        NameCrc = 0;
    }

    public void SetName(uint crc)
    {
        if (NameCrc != crc)
        {
            Release();
            NameCrc = crc;
        }
    }

    public void Create()
    {
        if (Texture != TextureLibrary.InvalidId || NameCrc == 0)
        {
            return;
        }
        if (textures.GetTextureIdByCrc(NameCrc, true, out uint id) < 0)
        {
            Log.Warning("couldnt get effect texture ???");
            return;
        }
        textures.AddReference(id, true, out uint reference);
        textures.GetFrameCount(id, out FrameCount);
        textures.ReleaseTexture(id);
        Texture = reference;
        Frame.Texture = 0;
        textures.SetReferencePlayMode(reference, TexturePlayMode.OneTime);
        GetFrame(TextureLibrary.FrameCurrent, ref Frame);
    }

    public void Update(float seconds)
    {
        if (Texture == TextureLibrary.InvalidId)
        {
            return;
        }
        textures.UpdateReference(Texture, seconds);
        GetFrame(TextureLibrary.FrameCurrent, ref Frame);
    }

    public void GetFrame(uint frameNumber, ref TextureFrame frame)
    {
        if (Texture != TextureLibrary.InvalidId && textures.GetReferenceFrame(Texture, frameNumber, out TextureFrame found) == GraphicsResult.Ok)
        {
            frame = found;
        }
    }

    public void UpdateFrame(uint nameCrc, bool useCommonFrame, FxAnimatedSingleRamp commonFrame, float parameter, float age, float seconds)
    {
        SetName(nameCrc);
        if (Texture == TextureLibrary.InvalidId)
        {
            Create();
        }
        if (useCommonFrame)
        {
            float position = commonFrame.Sample(parameter, age);
            if (FrameCount != 1 && Texture != TextureLibrary.InvalidId)
            {
                GetFrame((uint)FxMath.FrameNumber(FrameCount, position), ref Frame);
            }
        }
        else if (FrameCount != 1)
        {
            Update(seconds);
        }
    }
}
