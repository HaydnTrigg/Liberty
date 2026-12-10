using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Graphics.Textures;

[StructLayout(LayoutKind.Sequential)]
public struct TextureFrame
{
    public uint Texture;
    public float U0;
    public float V0;
    public float U1;
    public float V1;

    public static TextureFrame None => new() { Texture = TextureLibrary.NoTexture, U1 = 1, V1 = 1 };
}

internal struct FrameRecord
{
    public uint TextureIndex;
    public float U0;
    public float V0;
    public float U1;
    public float V1;

    public static FrameRecord Default => new() { U1 = 1, V1 = 1 };
}

internal sealed class TextureObject(uint id, string name)
{
    public uint Id { get; } = id;

    public string Name { get; set; } = name;

    public int ReferenceCount { get; set; }

    public uint PipelineTexture { get; set; } = TextureLibrary.NoTexture;

    public float FramesPerSecond { get; set; }

    public List<FrameRecord> Frames { get; } = [];

    public List<TextureObject?> FrameTextures { get; } = [];

    public void AddReference()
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

    public void SetFrameIndex(int frame, uint textureIndex)
    {
        Grow(frame);
        FrameRecord record = Frames[frame];
        record.TextureIndex = textureIndex;
        Frames[frame] = record;
    }

    public void SetFrameRect(int frame, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1)
    {
        Grow(frame);
        Frames[frame] = new FrameRecord { TextureIndex = Frames[frame].TextureIndex, U0 = u0, V0 = v0, U1 = u1, V1 = v1 };
    }

    public void SetFrameTexture(int index, TextureObject texture)
    {
        while (FrameTextures.Count <= index)
        {
            FrameTextures.Add(null);
        }
        FrameTextures[index] = texture;
    }

    public bool TryGetFrame(int frame, out TextureFrame result)
    {
        result = TextureFrame.None;
        if (frame < 0 || frame >= Frames.Count)
        {
            return false;
        }
        FrameRecord record = Frames[frame];
        uint texture = record.TextureIndex < (uint)FrameTextures.Count ? FrameTextures[(int)record.TextureIndex]?.PipelineTexture ?? TextureLibrary.NoTexture :
            TextureLibrary.NoTexture;
        result = new TextureFrame { Texture = texture, U0 = record.U0, V0 = record.V0, U1 = record.U1, V1 = record.V1 };
        return true;
    }

    private void Grow(int frame)
    {
        while (Frames.Count <= frame)
        {
            Frames.Add(FrameRecord.Default);
        }
    }
}
