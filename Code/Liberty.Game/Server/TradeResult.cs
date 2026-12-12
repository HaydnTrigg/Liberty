namespace Liberty.Game.Server;

public enum TradeResult : uint
{
    Stopped = 0,
    Done = 1,
    Refused = 2,
    Missing = 3,
    Ended = 4,
    NoRoom = 5,
    Busy = 6,
}
