using Liberty.Engine.Scene;
using Liberty.Engine.Scene.Animation;
using Liberty.Platform;

namespace Liberty.Engine.Components;

public static class EngineHost
{
    private static bool s_started;

    public static SceneEngine Engine { get; set; } = null!;

    public static AnimationComponent Animation { get; private set; } = null!;

    public static Hardpoints Hardpoint { get; private set; } = null!;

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
        Animation = Engine.GetComponent<AnimationComponent>()!;
        Hardpoint = Engine.GetComponent<Hardpoints>()!;
    }

    public static void Release()
    {
        Engine = null!;
        Animation = null!;
        Hardpoint = null!;
    }

    public static void Stop()
    {
        s_started = false;
    }
}
