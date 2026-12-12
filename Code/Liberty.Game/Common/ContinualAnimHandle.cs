namespace Liberty.Game.Common;

public struct ContinualAnimHandle
{
    public ContinualAnimHandle()
    {
        Handle = -1;
    }

    public void Destruct()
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
