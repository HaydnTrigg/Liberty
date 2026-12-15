namespace Liberty.Client.Common;

public static class ScreenFade
{
    internal const float DefaultDuration = 1.0f;

    internal const float CoveredAlpha = 0.999f;

    internal const float MaxStep = 0.1f;

    public static float Duration = ScreenFade.DefaultDuration;

    internal static readonly Vector s_black = new(0.0f, 0.0f, 0.0f);
    internal static float s_rate = 1.0f / Duration;
    internal static Vector s_color = s_black;
    internal static float s_alpha = 1.0f;
    internal static bool s_fading = true;
    internal static float s_target = 0.0f;

    internal static bool s_firstFrame = false;

    internal static void Reset()
    {
        Duration = DefaultDuration;
        s_fading = false;
        s_color = s_black;
        s_rate = 1.0f / Duration;
    }

    internal static void Start(float target)
    {
        s_target = target;
        s_fading = true;
        s_firstFrame = true;
        s_rate = 1.0f / Duration;
    }

    public static bool IsCovered()
    {
        return s_alpha >= CoveredAlpha;
    }

    public static float GetAlpha()
    {
        return s_alpha;
    }

    public static float GetTarget()
    {
        return s_target;
    }

    public static void Fade(float target, float rate)
    {
        s_target = target;
        s_fading = true;
        s_rate = rate;
        s_firstFrame = true;
    }

    public static void SetAlpha(float alpha)
    {
        s_target = alpha;
        s_alpha = alpha;
        Reset();
    }

    public static void FadeIn(bool fromBlack)
    {
        if (fromBlack)
        {
            SetAlpha(1.0f);
        }
        else
        {
            Reset();
        }

        Start(0.0f);
    }

    public static void FadeOut()
    {
        SetAlpha(0.0f);
        Start(1.0f);
    }

    public static void FadeInFrom(in Vector color, float time, bool fromFull)
    {
        if (fromFull)
        {
            SetAlpha(1.0f);
        }

        s_color = color;
        if (time > 0.0f)
        {
            Duration = time;
        }

        Start(0.0f);
    }

    public static void FadeOutTo(in Vector color, float time)
    {
        SetAlpha(0.0f);
        s_color = color;
        if (time > 0.0f)
        {
            Duration = time;
        }

        Start(1.0f);
    }

    public static void Update(float seconds)
    {
        if (s_firstFrame)
        {
            s_firstFrame = false;
            seconds = 0.0f;
        }
        else if (seconds > MaxStep)
        {
            seconds = MaxStep;
        }

        if (!s_fading)
        {
            return;
        }

        if (s_alpha < s_target)
        {
            s_alpha += s_rate * seconds;
            if (s_alpha >= s_target)
            {
                s_alpha = s_target;
                s_fading = false;
            }
        }
        else if (s_alpha > s_target)
        {
            s_alpha -= s_rate * seconds;
            if (s_alpha <= s_target)
            {
                s_alpha = s_target;
                s_fading = false;
            }
        }
        else
        {
            s_fading = false;
        }
    }

    public static void Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        float alpha = s_alpha;
        if (alpha <= 0.0f)
        {
            return;
        }

        OpenGl.OrthoScreen();
        OpenGl.SetViewportToCamera(null);
        if (alpha >= CoveredAlpha)
        {
            OpenGl.Disable(GlCapability.Blend);
        }
        else
        {
            OpenGl.Enable(GlCapability.Blend);
            OpenGl.BlendFunction(global::Liberty.Graphics.BlendFactor.SourceAlpha, global::Liberty.Graphics.BlendFactor.InverseSourceAlpha);
        }

        OpenGl.Disable(GlCapability.CullFace);
        OpenGl.Disable(GlCapability.DepthTest);
        OpenGl.DepthMask(false);

        int paneLeft, paneTop, paneRight, paneBottom;
        if (camera != null)
        {
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            paneLeft = pane.Left;
            paneTop = pane.Top;
            paneRight = pane.Right;
            paneBottom = pane.Bottom;
        }
        else
        {
            paneLeft = 0;
            paneTop = 0;
            paneRight = DisplayManager.ScreenWidth;
            paneBottom = DisplayManager.ScreenHeight;
        }

        float left = paneLeft - 0.5f;
        float right = paneRight + 0.5f;
        float top = paneTop - 0.5f;
        float bottom = paneBottom + 0.5f;

        OpenGl.Color4f(s_color.X, s_color.Y, s_color.Z, alpha);
        OpenGl.Begin(PrimitiveMode.Quads);
        OpenGl.Vertex3f(left, top, 0.0f);
        OpenGl.Vertex3f(right, top, 0.0f);
        OpenGl.Vertex3f(right, bottom, 0.0f);
        OpenGl.Vertex3f(left, bottom, 0.0f);
        OpenGl.End();

        OpenGl.Enable(GlCapability.DepthTest);
        OpenGl.DepthMask(true);
    }
}
