using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class WatchedObject : Watcher<ClientSimple>
{
    public WatchedObject(ClientSimple? @object = null) : base(@object)
    {
    }

    public bool Equal(WatchedObject other)
    {
        return Get() == other.Get();
    }
}
