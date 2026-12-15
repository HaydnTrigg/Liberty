using System;
using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class GameLightAnimation
{
    public GameLightAnimation()
    {
        Animation = null;
        Frames = null;
        FrameCount = 0;
        Time = -1.0f;
        CurrentFrame = -1;
        LightRange = 0.0f;
    }

    public LightAnimations.AnimationFrame[]? Frames;
    public int FrameCount;
    public LightAnimations.Animation? Animation;
    public int CurrentFrame;
    public float Time;
    public float LightRange;

    public void Start(LightAnimations.Animation animation, float lightRange, float rangeScale, float timeScale, float startTime)
    {
        Stop();

        Animation = animation;
        Frames = Animation.GetBuffer();
        FrameCount = Animation.Frames.Count;
        for (int frameIndex = 0; frameIndex < FrameCount; frameIndex++)
        {
            Frames[frameIndex].CopyFrom(Animation.Frames[frameIndex]);
            Frames[frameIndex].Time *= timeScale;
            Frames[frameIndex].Range *= rangeScale;
        }

        Time = startTime;
        LightRange = lightRange;
        CurrentFrame = 0;
        if (Frames[FrameCount - 1].Time <= Time)
        {
            CurrentFrame = -1;
            return;
        }
        for (int frameIndex = 0; frameIndex < FrameCount; frameIndex++)
        {
            if (Frames[frameIndex].Time < Time)
            {
                CurrentFrame = frameIndex;
            }
        }
    }

    public void Update(float seconds, GameLight light)
    {
        if (Frames == null || CurrentFrame < 0)
        {
            return;
        }

        Time += seconds;
        if (Time >= Frames[FrameCount - 1].Time)
        {
            CurrentFrame = -1;
        }
        else
        {
            for (int frameIndex = CurrentFrame; frameIndex < FrameCount; frameIndex++)
            {
                if (Time > Frames[frameIndex].Time)
                {
                    CurrentFrame = frameIndex;
                }
            }
        }

        if (CurrentFrame != -1)
        {
            if (CurrentFrame + 1 >= FrameCount)
            {
                return;
            }
            LightAnimations.AnimationFrame current = Frames[CurrentFrame];
            LightAnimations.AnimationFrame next = Frames[CurrentFrame + 1];
            float fraction = (Time - current.Time) / (next.Time - current.Time);
            Rgb color = current.Color;
            color.R = (byte)FloatToInt(color.R + (next.Color.R - current.Color.R) * fraction);
            color.G = (byte)FloatToInt(color.G + (next.Color.G - current.Color.G) * fraction);
            color.B = (byte)FloatToInt(color.B + (next.Color.B - current.Color.B) * fraction);
            light.SetColor(color);
            light.SetFalloff((current.Range + (next.Range - current.Range) * fraction) * LightRange);
        }
        else if (Frames[FrameCount - 1].Last == -1)
        {
            light.StopAnimation();
        }
        else
        {
            light.SetColor(Frames[FrameCount - 1].Color);
            light.SetFalloff(Frames[FrameCount - 1].Range * LightRange);
        }
    }

    public void Stop()
    {
        if (Animation != null)
        {
            Animation.GiveBack(Require(Frames));
            Frames = null;
            Animation = null;
        }
    }
}
