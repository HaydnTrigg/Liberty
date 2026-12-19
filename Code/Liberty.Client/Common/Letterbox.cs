using System;
using System.Diagnostics.CodeAnalysis;
using Liberty.Client.Bases;
using Liberty.Engine.Cameras;

namespace Liberty.Client.Common;

public static class Letterbox
{
    public static void Set(float amount, float speed)
    {
        if (ScreenFade.IsCovered())
        {
            Amount = amount;
        }
        Target = amount;
        s_speed = speed;
        s_moving = true;
        s_paneCamera = null;
    }

    public static void Update(BaseCameraImpl? camera, float seconds)
    {
        if (Advance(camera, seconds))
        {
            ScreenRectangle rect = VisibleRect();
            camera.SetView(ScreenRectangle.ToViewPane(rect), camera.FovX, rect.GetWidth(), rect.GetHeight());
        }
    }

    public static void Update(EngineCamera? camera, float seconds)
    {
        if (Advance(camera, seconds))
        {
            camera.SetPane(ScreenRectangle.ToViewPane(VisibleRect()));
        }
    }

    public static void Refresh() => s_paneCamera = null;

    public static bool IsOn() => Amount > 0.0f;

    internal static float s_speed = 3.0f;
    public static float Target { get; internal set; }
    public static float Amount { get; internal set; }
    internal static bool s_moving;
    internal static IRenderCamera? s_paneCamera;

    internal static bool Step(float seconds)
    {
        if (!s_moving)
        {
            return false;
        }

        if (Amount < Target)
        {
            Amount += s_speed * seconds;
            if (Amount >= Target)
            {
                Amount = Target;
                s_moving = false;
            }
        }
        else if (Amount > Target)
        {
            Amount -= s_speed * seconds;
            if (Amount <= Target)
            {
                Amount = Target;
                s_moving = false;
            }
        }
        else
        {
            s_moving = false;
        }
        return true;
    }

    internal static ScreenRectangle VisibleRect()
    {
        float width = (float)DisplayManager.ScreenWidth;
        float height = (float)DisplayManager.ScreenHeight;
        float aspect = width / height;
        int barHeight = DoubleToInt(Math.Floor((height - width / ((1.85f - aspect) * Amount + aspect)) * 0.5 + 0.5));
        return new ScreenRectangle(0, barHeight, DisplayManager.ScreenWidth, DisplayManager.ScreenHeight - 2 * barHeight);
    }

    internal static bool Advance([NotNullWhen(true)] IRenderCamera? camera, float seconds)
    {
        bool changed = Step(seconds);
        if (camera == null)
        {
            return false;
        }
        bool cameraChanged = s_paneCamera != camera;
        s_paneCamera = camera;
        return changed || cameraChanged;
    }
}
