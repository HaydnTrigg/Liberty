using System;
using Liberty.Engine.Scene;

namespace Liberty.Engine.Components;

public static class EngineHost
{
    public static SceneEngine Engine
    {
        get => field ?? throw new InvalidOperationException("The engine has not been made.");
        set;
    }
}
