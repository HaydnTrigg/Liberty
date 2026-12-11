
namespace Liberty.Client;
using static Liberty.Client.Letterbox_cpp;

public static partial class Globals
{
    public static void Letterbox_Set(float amount, float speed)
    {
        if (FadeToBlack_IsDone())
        {
            letterboxAmount = amount;
        }
        letterboxTarget = amount;
        letterboxSpeed = speed;
        letterboxMoving = true;
        letterboxCamera = null;
    }

    public static void Letterbox_Update(__baseCameraImpl? camera, float dt)
    {
        if (Letterbox_Moved(camera, dt))
        {
            Rect rect = Letterbox_Rect();
            camera.set_view(Rect_to_ViewRect(rect), camera.FovX, rect.width(), rect.height());
        }
    }

    public static void Letterbox_Update(EngineCamera? camera, float dt)
    {
        if (Letterbox_Moved(camera, dt))
        {
            camera.set_pane(Rect_to_ViewRect(Letterbox_Rect()));
        }
    }

    public static void Letterbox_Refresh()
    {
        letterboxCamera = null;
    }

    public static bool Letterbox_IsOn()
    {
        return letterboxAmount > 0.0f;
    }

    public static float Letterbox_GetAmount()
    {
        return letterboxAmount;
    }

    public static float Letterbox_GetTarget()
    {
        return letterboxTarget;
    }
}

internal static partial class Letterbox_cpp
{
    internal static float letterboxSpeed = 3.0f;
    internal static float letterboxTarget;
    internal static float letterboxAmount = 0.0f;
    internal static bool letterboxMoving = false;
    internal static global::Liberty.Engine.Cameras.IRenderCamera? letterboxCamera;

    internal static bool Letterbox_Step(float dt)
    {
        if (!letterboxMoving)
        {
            return false;
        }

        if (letterboxAmount < letterboxTarget)
        {
            letterboxAmount += letterboxSpeed * dt;
            if (letterboxAmount >= letterboxTarget)
            {
                letterboxAmount = letterboxTarget;
                letterboxMoving = false;
            }
        }
        else if (letterboxAmount > letterboxTarget)
        {
            letterboxAmount -= letterboxSpeed * dt;
            if (letterboxAmount <= letterboxTarget)
            {
                letterboxAmount = letterboxTarget;
                letterboxMoving = false;
            }
        }
        else
        {
            letterboxMoving = false;
        }
        return true;
    }

    internal static Rect Letterbox_Rect()
    {
        float width = (float)screenWidth;
        float height = (float)screenHeight;
        float aspect = width / height;
        int barHeight = DoubleToInt(global::System.Math.Floor((height - width / ((1.85f - aspect) * letterboxAmount + aspect)) * 0.5 + 0.5));
        return new Rect(0, barHeight, screenWidth, screenHeight - 2 * barHeight);
    }

    internal static bool Letterbox_Moved(global::Liberty.Engine.Cameras.IRenderCamera? camera, float dt)
    {
        bool changed = Letterbox_Step(dt);
        if (camera == null)
        {
            return false;
        }
        bool other = letterboxCamera != camera;
        letterboxCamera = camera;
        return changed || other;
    }
}
