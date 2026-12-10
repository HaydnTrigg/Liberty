using System;

namespace Liberty.Graphics.Textures;

internal sealed class TextureReference
{
    private float ownFramesPerSecond;
    private bool hasOwnRate;
    private float rateSign = 1;
    private double totalTime;

    public TextureReference(TextureObject texture)
    {
        Texture = texture;
        if (Math.Abs(FramesPerSecond) > 0.00001)
        {
            totalTime = (double)(texture.Frames.Count / FramesPerSecond) - 0.000001;
        }
    }

    public TextureObject Texture { get; }

    public int ReferenceCount { get; set; }

    public uint FrameNumber { get; private set; }

    public double FrameTime { get; private set; }

    public TexturePlayMode PlayMode { get; set; } = TexturePlayMode.Looped;

    public float FramesPerSecond => hasOwnRate ? ownFramesPerSecond : Texture.FramesPerSecond;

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
                time = FrameTime % totalTime;
                break;

            case TexturePlayMode.PingPong:
                FrameTime += rateSign * seconds;
                if (rateSign < 0 && FrameTime < 0)
                {
                    time = 0 - FrameTime % totalTime;
                    rateSign = -rateSign;
                }
                else if (rateSign > 0 && FrameTime > totalTime)
                {
                    time = totalTime - FrameTime % totalTime;
                    rateSign = -rateSign;
                }
                else
                {
                    time = FrameTime;
                }
                break;

            case TexturePlayMode.OneTime:
                FrameTime += seconds;
                time = Math.Max(Math.Min(FrameTime, totalTime), 0);
                break;
        }
        SetFrameTime((float)time);
    }

    public bool TryGetFrame(uint frame, out TextureFrame result)
    {
        int count = Texture.Frames.Count;
        if (count == 0)
        {
            result = TextureFrame.None;
            return false;
        }
        if (frame == TextureLibrary.FrameCurrent)
        {
            frame = count > 1 ? FrameNumber : 0;
        }
        frame = Math.Min(frame, (uint)count - 1);
        Texture.TryGetFrame((int)frame, out result);
        return true;
    }

    public void SetFrameTime(float time)
    {
        FrameTime = time;
        FrameNumber = unchecked((uint)(int)Math.Floor(FrameTime * FramesPerSecond % Texture.Frames.Count));
        SetFrameNumber(FrameNumber);
    }

    public bool SetFrameNumber(uint frame)
    {
        if (frame < (uint)Texture.Frames.Count)
        {
            FrameNumber = frame;
            return true;
        }
        return false;
    }

    public void SetFramesPerSecond(float framesPerSecond)
    {
        ownFramesPerSecond = framesPerSecond;
        hasOwnRate = true;
        if (Math.Abs(FramesPerSecond) > 0.00001)
        {
            totalTime = (double)(Texture.Frames.Count / FramesPerSecond) - 0.000001;
        }
    }
}
