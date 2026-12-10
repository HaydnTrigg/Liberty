using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Liberty.Game.Runtime;

public static class ObjectSerial
{
    private static readonly ConditionalWeakTable<object, Serial> Serials = new();
    private static long next;

    public static long Of(object item) => Serials.GetValue(item, static _ => new Serial(Interlocked.Increment(ref next))).Value;

    public sealed class Order<T> : IComparer<T> where T : class
    {
        public static readonly Order<T> Instance = new();

        public int Compare(T? left, T? right)
        {
            if (ReferenceEquals(left, right))
            {
                return 0;
            }
            if (left is null)
            {
                return -1;
            }
            if (right is null)
            {
                return 1;
            }
            return Of(left).CompareTo(Of(right));
        }
    }

    private sealed class Serial(long value)
    {
        public readonly long Value = value;
    }
}
