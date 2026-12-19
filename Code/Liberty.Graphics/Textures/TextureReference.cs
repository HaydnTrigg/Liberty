using System;

namespace Liberty.Graphics.Textures;

public sealed class TextureReference : IDisposable
{
    public static readonly TextureReference None = new(null, TextureObject.None);

    private TextureLibrary? _library;
    private double _totalTime;

    internal TextureReference(TextureLibrary? library, TextureObject texture)
    {
        _library = library;
        Texture = texture;
        if (Math.Abs(FramesPerSecond) > 0.00001)
        {
            _totalTime = (double)(texture.Frames.Count / FramesPerSecond) - 0.000001;
        }
    }

    internal TextureObject Texture { get; }

    public uint FrameCount => (uint)Texture.Frames.Count;

    internal uint FrameNumber { get; private set; }

    internal double FrameTime { get; private set; }

    public TexturePlayMode PlayMode { get; set; } = TexturePlayMode.Looped;

    internal float FramesPerSecond => Texture.FramesPerSecond;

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

    public TextureFrame CurrentFrame => Frame(FrameNumber);

    public TextureFrame Frame(uint frame) => Texture.Frame(Math.Min(frame, (uint)Texture.Frames.Count - 1));

    internal void SetFrameTime(float time)
    {
        FrameTime = time;
        FrameNumber = unchecked((uint)(int)Math.Floor(FrameTime * FramesPerSecond % Texture.Frames.Count));
        SetFrameNumber(FrameNumber);
    }

    public void Dispose()
    {
        _library?.Release(this);
        _library = null;
    }

    internal void SetFrameNumber(uint frame)
    {
        if (frame < (uint)Texture.Frames.Count)
        {
            FrameNumber = frame;
        }
    }
}
