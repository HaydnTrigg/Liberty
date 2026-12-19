using Liberty.Engine.Scene.Animation;

namespace Liberty.Game.Common;

public struct ContinualAnimHandle
{
    public void Destruct()
    {
        if (Handle != null)
        {
            Handle?.Stop();
            Handle?.Dispose();
            Handle = null;
        }
    }

    public ScriptInstance? Handle;
}
