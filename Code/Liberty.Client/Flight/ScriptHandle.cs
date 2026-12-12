namespace Liberty.Client.Flight;

public class ScriptHandle
{
    public ScriptHandle()
    {
        Handle = -1;
    }

    protected virtual void Destruct()
    {
        Release();
    }

    public void Delete() => Destruct();

    public void Create(Liberty.Engine.Scene.Animation.ScriptSet? scripts, int root, string? name)
    {
        Handle = EngineHost.Animation.CreateScriptInstance(scripts, root, name);
    }

    public void Release()
    {
        if (Handle != -1)
        {
            EngineHost.Animation.ScriptStop(Handle);
            EngineHost.Animation.ReleaseScriptInstance(Handle);
            Handle = -1;
        }
    }

    public int Handle;
}
