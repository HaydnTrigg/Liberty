using System;
using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Platform;

namespace Liberty.Engine.Components;

public static class EngineHost
{
    private static bool s_started;

    private static SceneEngine? s_engine;
    private static AnimationComponent? s_animation;
    private static Hardpoints? s_hardpoint;

    public static SceneEngine Engine
    {
        get => s_engine ?? throw new InvalidOperationException("The engine has not been made.");
        set => s_engine = value;
    }

    public static AnimationComponent Animation => s_animation ?? throw new InvalidOperationException("The engine has no animation component.");

    public static bool HasAnimation => s_animation != null;

    public static Hardpoints Hardpoint => s_hardpoint ?? throw new InvalidOperationException("The engine has no hardpoint component.");

    public static bool HasHardpoint => s_hardpoint != null;

    public static void Start(bool server)
    {
        if (s_started)
        {
            return;
        }
        s_started = true;
        Log.Trace(server ? "Engine: started for the server" : "Engine: started for the client");
    }

    public static void FindComponents()
    {
        s_animation = Engine.GetComponent<AnimationComponent>();
        s_hardpoint = Engine.GetComponent<Hardpoints>();
    }

    public static void Release()
    {
        s_engine = null;
        s_animation = null;
        s_hardpoint = null;
    }

    public static void Stop()
    {
        s_started = false;
    }
}
