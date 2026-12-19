namespace Liberty.Game.Common;

public interface IWatchable
{
    WatchableState WatchableState { get; }

    static void Destruct(IWatchable self)
    {
        self.WatchableState.RaiseGone();
    }
}
