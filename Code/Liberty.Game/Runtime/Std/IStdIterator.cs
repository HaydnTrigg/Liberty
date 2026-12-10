namespace Liberty.Game.Runtime;

public interface IStdIterator<TSelf, T> where TSelf : struct, IStdIterator<TSelf, T>
{
    ref T Value { get; }

    static abstract TSelf operator ++(TSelf it);

    static abstract TSelf operator --(TSelf it);

    static abstract bool operator ==(TSelf left, TSelf right);

    static abstract bool operator !=(TSelf left, TSelf right);
}
