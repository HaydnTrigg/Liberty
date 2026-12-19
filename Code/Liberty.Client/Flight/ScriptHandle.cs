using Liberty.Engine.Scene;

namespace Liberty.Client.Flight;

public class ScriptHandle
{
    public virtual void Delete() => Release();

    public void Create(Liberty.Engine.Scene.Animation.ScriptSet? scripts, EngineInstance? root, string? name) =>
        Handle = scripts?.CreateInstance(root, name);

    public void Release()
    {
        if (Handle != null)
        {
            Handle?.Stop();
            Handle?.Dispose();
            Handle = null;
        }
    }

    public Liberty.Engine.Scene.Animation.ScriptInstance? Handle;
}
