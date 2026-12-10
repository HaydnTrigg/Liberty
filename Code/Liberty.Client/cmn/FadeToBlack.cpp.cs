
namespace Liberty.Client;
using static Liberty.Client.FadeToBlack_cpp;

public static partial class Globals
{
    public static bool FadeToBlack_IsDone()
    {
        return fadeAlpha >= FADE_COVERED;
    }

    public static float FadeToBlack_GetAlpha()
    {
        return fadeAlpha;
    }

    public static float FadeToBlack_GetTarget()
    {
        return fadeTarget;
    }

    public static bool FadeToBlack_Fade(float target, float rate)
    {
        fadeTarget = target;
        fading = true;
        fadeRate = rate;
        fadeFirstFrame = true;
        return true;
    }

    public static void FadeToBlack_SetAlpha(float alpha)
    {
        fadeTarget = alpha;
        fadeAlpha = alpha;
        Reset();
    }

    public static bool FadeToBlack_FadeIn(bool from_black)
    {
        if (from_black)
        {
            FadeToBlack_SetAlpha(1.0f);
        }
        else
        {
            Reset();
        }

        Start(0.0f);
        return true;
    }

    public static bool FadeToBlack_FadeOut()
    {
        FadeToBlack_SetAlpha(0.0f);
        Start(1.0f);
        return true;
    }

    public static bool FadeToBlack_FadeInFrom(in Vector color, float time, bool from_full)
    {
        if (from_full)
        {
            FadeToBlack_SetAlpha(1.0f);
        }

        fadeColor = color;
        if (time > 0.0f)
        {
            fadeTime = time;
        }

        Start(0.0f);
        return true;
    }

    public static bool FadeToBlack_FadeOutTo(in Vector color, float time)
    {
        FadeToBlack_SetAlpha(0.0f);
        fadeColor = color;
        if (time > 0.0f)
        {
            fadeTime = time;
        }

        Start(1.0f);
        return true;
    }

    public static void FadeToBlack_Update(float dt)
    {
        if (fadeFirstFrame)
        {
            fadeFirstFrame = false;
            dt = 0.0f;
        }
        else if (dt > FADE_MAX_STEP)
        {
            dt = FADE_MAX_STEP;
        }

        if (!fading)
        {
            return;
        }

        if (fadeAlpha < fadeTarget)
        {
            fadeAlpha += fadeRate * dt;
            if (fadeAlpha >= fadeTarget)
            {
                fadeAlpha = fadeTarget;
                fading = false;
            }
        }
        else if (fadeAlpha > fadeTarget)
        {
            fadeAlpha -= fadeRate * dt;
            if (fadeAlpha <= fadeTarget)
            {
                fadeAlpha = fadeTarget;
                fading = false;
            }
        }
        else
        {
            fading = false;
        }
    }

    public static void FadeToBlack_Draw(global::Liberty.Engine.Cameras.IRenderCamera? camera)
    {
        float alpha = fadeAlpha;
        if (alpha <= 0.0f)
        {
            return;
        }

        glOrthoScreen();
        glViewportCamera(null, "Lancer/cmn/FadeToBlack.cpp", 198);
        if (alpha >= FADE_COVERED)
        {
            glDisable(GL_BLEND);
        }
        else
        {
            glEnable(GL_BLEND);
            glBlendFunc(GL_SRC_ALPHA, GL_ONE_MINUS_SRC_ALPHA);
        }

        glDisable(GL_CULL_FACE);
        glDisable(GL_DEPTH_TEST);
        glDepthMask(0u);

        int x0, y0, x1, y1;
        if (camera != null)
        {
            global::Liberty.Engine.Cameras.ViewPane pane = camera.Pane;
            x0 = pane.X0;
            y0 = pane.Y0;
            x1 = pane.X1;
            y1 = pane.Y1;
        }
        else
        {
            x0 = 0;
            y0 = 0;
            x1 = screenWidth;
            y1 = screenHeight;
        }

        float left = x0 - 0.5f;
        float right = x1 + 0.5f;
        float top = y0 - 0.5f;
        float bottom = y1 + 0.5f;

        glColor4f(fadeColor.X, fadeColor.Y, fadeColor.Z, alpha);
        glBegin(GL_QUADS);
        glVertex3f(left, top, 0.0f);
        glVertex3f(right, top, 0.0f);
        glVertex3f(right, bottom, 0.0f);
        glVertex3f(left, bottom, 0.0f);
        glEnd();

        glEnable(GL_DEPTH_TEST);
        glDepthMask(1u);
    }
}

internal static partial class FadeToBlack_cpp
{
    internal const float FADE_DEFAULT_TIME = 1.0f;
    internal const float FADE_COVERED = 0.999f;
    internal const float FADE_MAX_STEP = 0.1f;
    internal static readonly Vector fadeBlack = new(0.0f, 0.0f, 0.0f);
    internal static float fadeRate = 1.0f / fadeTime;
    internal static Vector fadeColor;
    internal static float fadeAlpha = 1.0f;
    internal static bool fading = true;
    internal static float fadeTarget = 0.0f;
    internal static bool fadeFirstFrame = false;

    internal static void Reset()
    {
        fadeTime = FADE_DEFAULT_TIME;
        fading = false;
        fadeColor = fadeBlack;
        fadeRate = 1.0f / fadeTime;
    }

    internal static void Start(float target)
    {
        fadeTarget = target;
        fading = true;
        fadeFirstFrame = true;
        fadeRate = 1.0f / fadeTime;
    }
}
