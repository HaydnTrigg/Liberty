using Liberty.Graphics;
using Liberty.Graphics.Textures;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

internal sealed class FxTextureInfo(TextureLibrary textures)
{
    public uint NameCrc;

    public TextureReference Texture = TextureReference.None;

    public TextureFrame Frame;

    public uint FrameCount;

    public void Release()
    {
        Texture.Dispose();
        Texture = TextureReference.None;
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
        if (Texture != TextureReference.None || NameCrc == 0)
        {
            return;
        }
        TextureReference reference = textures.CreateReference(NameCrc);
        if (reference == TextureReference.None)
        {
            Log.Warning("couldnt get effect texture ???");
            return;
        }
        FrameCount = reference.FrameCount;
        Texture = reference;
        Frame.Texture = PipelineTexture.None;
        reference.PlayMode = TexturePlayMode.OneTime;
        Frame = reference.CurrentFrame;
    }

    public void Update(float seconds)
    {
        if (Texture == TextureReference.None)
        {
            return;
        }
        Texture.Update(seconds);
        Frame = Texture.CurrentFrame;
    }

    public void GetFrame(uint frameNumber, ref TextureFrame frame)
    {
        if (Texture != TextureReference.None)
        {
            frame = Texture.Frame(frameNumber);
        }
    }

    public void UpdateFrame(uint nameCrc, bool useCommonFrame, FxAnimatedSingleRamp commonFrame, float parameter, float age, float seconds)
    {
        SetName(nameCrc);
        if (Texture == TextureReference.None)
        {
            Create();
        }
        if (useCommonFrame)
        {
            float position = commonFrame.Sample(parameter, age);
            if (FrameCount != 1 && Texture != TextureReference.None)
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
