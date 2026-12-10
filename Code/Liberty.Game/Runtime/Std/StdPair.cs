using System;
using System.Collections.Generic;

namespace Liberty.Game.Runtime;

public struct StdPair<TFirst, TSecond> : IEquatable<StdPair<TFirst, TSecond>>
{
    public TFirst first;

    public TSecond second;

    public StdPair(TFirst first, TSecond second)
    {
        this.first = first;
        this.second = second;
    }

    public readonly bool Equals(StdPair<TFirst, TSecond> other) =>
        EqualityComparer<TFirst>.Default.Equals(first, other.first) &&
        EqualityComparer<TSecond>.Default.Equals(second, other.second);

    public override readonly bool Equals(object? obj) => obj is StdPair<TFirst, TSecond> other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(first, second);

    public static bool operator ==(StdPair<TFirst, TSecond> left, StdPair<TFirst, TSecond> right) => left.Equals(right);

    public static bool operator !=(StdPair<TFirst, TSecond> left, StdPair<TFirst, TSecond> right) => !left.Equals(right);

    public override readonly string ToString() => $"({first}, {second})";
}

public static class StdPair
{
    public static StdPair<TFirst, TSecond> make_pair<TFirst, TSecond>(TFirst first, TSecond second) => new(first, second);

    public static IComparer<StdPair<TFirst, TSecond>> Comparer<TFirst, TSecond>() => PairComparer<TFirst, TSecond>.Instance;

    private sealed class PairComparer<TFirst, TSecond> : IComparer<StdPair<TFirst, TSecond>>
    {
        public static readonly PairComparer<TFirst, TSecond> Instance = new();

        public int Compare(StdPair<TFirst, TSecond> left, StdPair<TFirst, TSecond> right)
        {
            if (StdLess<TFirst>.Default.Compare(left.first, right.first) < 0)
            {
                return -1;
            }
            if (StdLess<TFirst>.Default.Compare(right.first, left.first) < 0)
            {
                return 1;
            }
            return StdLess<TSecond>.Default.Compare(left.second, right.second);
        }
    }
}
