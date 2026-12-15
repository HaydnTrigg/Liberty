namespace Liberty.Game.Common;

public interface IGameId<TSelf> where TSelf : struct, IGameId<TSelf>
{
    uint Value { get; }

    static abstract TSelf Create(uint value);
}
