using System;

namespace Liberty.Graphics.Textures;

internal sealed class TextureReference
{
    private double _totalTime;

    public TextureReference(TextureObject texture)
    {
        Texture = texture;
        if (Math.Abs(FramesPerSecond) > 0.00001)
        {
            _totalTime = (double)(texture.Frames.Count / FramesPerSecond) - 0.000001;
        }
    }

    public TextureObject Texture { get; }

    public int ReferenceCount { get; set; }

    public uint FrameNumber { get; private set; }

    public double FrameTime { get; private set; }

    public TexturePlayMode PlayMode { get; set; } = TexturePlayMode.Looped;

    public float FramesPerSecond => Texture.FramesPerSecond;

    public void Update(float milliseconds)
    {
        if (Texture.Frames.Count <= 1)
        {
            return;
        }
        double seconds = milliseconds * 0.001f;
        double time = 0;
        switch (PlayMode)
        {
            case TexturePlayMode.Looped:
                FrameTime += seconds;
                time = FrameTime % _totalTime;
                break;

            case TexturePlayMode.OneTime:
                FrameTime += seconds;
                time = Math.Max(Math.Min(FrameTime, _totalTime), 0);
                break;
        }
        SetFrameTime((float)time);
    }

    public void GetFrame(uint frame, out TextureFrame result)
    {
        int count = Texture.Frames.Count;
        if (count == 0)
        {
            result = TextureFrame.None;
            return;
        }
        if (frame == TextureLibrary.FrameCurrent)
        {
            frame = count > 1 ? FrameNumber : 0;
        }
        frame = Math.Min(frame, (uint)count - 1);
        Texture.GetFrame((int)frame, out result);
    }

    public void SetFrameTime(float time)
    {
        FrameTime = time;
        FrameNumber = unchecked((uint)(int)Math.Floor(FrameTime * FramesPerSecond % Texture.Frames.Count));
        SetFrameNumber(FrameNumber);
    }

    public void SetFrameNumber(uint frame)
    {
        if (frame < (uint)Texture.Frames.Count)
        {
            FrameNumber = frame;
        }
    }
}
