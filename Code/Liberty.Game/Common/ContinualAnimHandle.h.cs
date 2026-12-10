
namespace Liberty.Game.Common;

public partial struct ContinualAnimHandle
{
    public ContinualAnimHandle()
    {
        handle = -1;
    }

    public void Destruct()
    {
        if (handle != -1)
        {
            DALib.Anim.ScriptStop(handle);
            DALib.Anim.ReleaseScriptInstance(handle);
            handle = -1;
        }
    }

    public int handle;
}
