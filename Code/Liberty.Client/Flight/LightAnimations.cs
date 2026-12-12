using System;
using System.Collections.Generic;

namespace Liberty.Client.Flight;

public static class LightAnimations
{
    public class AnimationFrame
    {
        public float Time;
        public global::Liberty.Client.Common.Rgb Color;
        public float Range;
        public int Last;

        public void CopyFrom(AnimationFrame other)
        {
            Time = other.Time;
            Color = other.Color;
            Range = other.Range;
            Last = other.Last;
        }
    }

    public class Animation
    {
        public LightAnimations.AnimationFrame[]? GetBuffer()
        {
            if (Buffers.TryDequeue(out LightAnimations.AnimationFrame[]? buffer))
            {
                return buffer;
            }
            return Arrays.New<LightAnimations.AnimationFrame>(Frames.Count);
        }

        public void GiveBack(LightAnimations.AnimationFrame[]? buffer)
        {
            Buffers.Enqueue(buffer!);
        }

        public string Name = "";
        public List<LightAnimations.AnimationFrame> Frames = [];
        public Queue<LightAnimations.AnimationFrame[]> Buffers = [];
    }

    public static void LoadAnimations(string? file)
    {
        IniFileReader ini = new IniFileReader();
        if (!ini.Open(file))
        {
            return;
        }

        while (ini.ReadHeader())
        {
            if (!ini.IsHeader("LightAnim"))
            {
                continue;
            }

            Animation animation = new Animation();
            while (ini.ReadValue())
            {
                if (ini.IsValue("name"))
                {
                    animation.Name = ini.GetValueString() ?? "";
                }
                else if (ini.IsValue("frame"))
                {
                    AnimationFrame frame = new AnimationFrame();
                    frame.Time = (float)ini.GetValueNumber(0);
                    frame.Color.R = (byte)DoubleToInt(ini.GetValueNumber(1));
                    frame.Color.G = (byte)DoubleToInt(ini.GetValueNumber(2));
                    frame.Color.B = (byte)DoubleToInt(ini.GetValueNumber(3));
                    frame.Range = (float)ini.GetValueNumber(4);
                    if (frame.Range <= 0.0f)
                    {
                        frame.Range = 0.01f;
                    }
                    frame.Last = 0;
                    animation.Frames.Add(frame);
                }
            }
            if (animation.Frames.Count != 0)
            {
                animation.Frames[^1].Last = -1;
            }
            s_animations.Add(animation);
        }
    }

    public static void FreeAnimations()
    {
        s_animations.Clear();
    }

    public static LightAnimations.Animation? FindAnimation(string? name)
    {
        foreach (Animation animation in s_animations)
        {
            if (string.Equals(animation.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return animation;
            }
        }
        return null;
    }

    public static void CensusAnimations(CensusWriter census)
    {
        bool load = s_animations.Count == 0;
        if (load)
        {
            string path = "";
            GamePaths.GetFileSystemPath(ref path, "fx\\lightanim.ini", null);
            LightAnimations.LoadAnimations(path);
        }

        census.Section("client.light_anim");
        for (int animationIndex = 0; animationIndex < s_animations.Count; animationIndex++)
        {
            LightAnimations.Animation animation = s_animations[animationIndex];
            using CensusScope scope = new CensusScope(census, $"light_anim[{(uint)animationIndex}]");
            census.Text("name", animation.Name);
            census.Integer("frame.count", animation.Frames.Count);
            for (int frameIndex = 0; frameIndex < animation.Frames.Count; frameIndex++)
            {
                LightAnimations.AnimationFrame frame = animation.Frames[frameIndex];
                using CensusScope element = new CensusScope(census, $"frame[{(uint)frameIndex}]");
                census.Real("time", frame.Time);
                census.Integer("color.r", frame.Color.R);
                census.Integer("color.g", frame.Color.G);
                census.Integer("color.b", frame.Color.B);
                census.Real("range", frame.Range);
                census.Integer("last", frame.Last);
            }
        }
        {
            using CensusScope scope = new CensusScope(census, "light_anim");
            census.Integer("count", s_animations.Count);
        }

        if (load)
        {
            LightAnimations.FreeAnimations();
        }
    }

    internal static List<LightAnimations.Animation> s_animations = [];
}
