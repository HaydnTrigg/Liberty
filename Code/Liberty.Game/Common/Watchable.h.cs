
namespace Liberty.Game.Common;

public partial interface Watchable
{
    Watchable_State Watchable_state { get; }

    ref BaseWatcher? watchers => ref Watchable_state.watchers;

    static void Construct(Watchable self)
    {
        self.watchers = null;
    }

    static void Destruct(Watchable self)
    {
        unwatch(self);
    }
}

public partial class Watchable_State
{
    public BaseWatcher? watchers;
}
