using System.Collections.Generic;

namespace Liberty.Graphics.Textures;

public sealed class TextureObject
{
    public static readonly TextureObject None = new("");

    internal TextureObject(string name) => Name = name;

    internal bool Loaded { get; set; }

    internal string Name { get; set; }

    internal int ReferenceCount { get; set; }

    internal PipelineTexture PipelineTexture { get; set; } = PipelineTexture.None;

    internal float FramesPerSecond { get; set; }

    internal List<FrameRecord> Frames { get; } = [];

    internal List<TextureObject?> FrameTextures { get; } = [];

    internal void AddReference()
    {
        ReferenceCount++;
        if (Frames.Count > 1)
        {
            foreach (TextureObject? texture in FrameTextures)
            {
                texture?.AddReference();
            }
        }
    }

    internal void SetFrameIndex(int frame, uint textureIndex)
    {
        Grow(frame);
        FrameRecord record = Frames[frame];
        record.TextureIndex = textureIndex;
        Frames[frame] = record;
    }

    internal void SetFrameRectangle(int frame, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1)
    {
        Grow(frame);
        Frames[frame] = new FrameRecord { TextureIndex = Frames[frame].TextureIndex, U0 = u0, V0 = v0, U1 = u1, V1 = v1 };
    }

    internal void SetFrameTexture(int index, TextureObject texture)
    {
        while (FrameTextures.Count <= index)
        {
            FrameTextures.Add(null);
        }
        FrameTextures[index] = texture;
    }

    public uint FrameCount => Loaded ? (uint)Frames.Count : 0;

    public PixelFormat Format => FrameCount > 0 && FrameTextures.Count > 0 ? FrameTextures[0]?.PipelineTexture.Format ?? PixelFormat.Unknown : PixelFormat.Unknown;

    public TextureFrame Frame(uint frame)
    {
        if (frame >= FrameCount)
        {
            return TextureFrame.None;
        }
        FrameRecord record = Frames[(int)frame];
        PipelineTexture texture = record.TextureIndex < (uint)FrameTextures.Count ? FrameTextures[(int)record.TextureIndex]?.PipelineTexture ?? PipelineTexture.None :
            PipelineTexture.None;
        return new TextureFrame { Texture = texture, U0 = record.U0, V0 = record.V0, U1 = record.U1, V1 = record.V1 };
    }

    private void Grow(int frame)
    {
        while (Frames.Count <= frame)
        {
            Frames.Add(FrameRecord.Default);
        }
    }
}
