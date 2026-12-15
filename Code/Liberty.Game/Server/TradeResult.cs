namespace Liberty.Game.Server;

public enum TradeResult : uint
{
    Stopped,
    Done,
    Refused,
    Missing,
    Ended,
    NoRoom,
    Busy,
}
