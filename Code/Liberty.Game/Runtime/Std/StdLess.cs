using System;
using System.Collections.Generic;

namespace Liberty.Game.Runtime;

public static class StdLess<T>
{
    public static readonly IComparer<T> Default = Choose();

    private static IComparer<T> Choose()
    {
        Type type = typeof(T);
        if (type == typeof(string))
        {
            return (IComparer<T>)(object)StringComparer.Ordinal;
        }
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(StdPair<,>))
        {
            Type[] arguments = type.GetGenericArguments();
            return (IComparer<T>)typeof(StdPair).GetMethod(nameof(StdPair.Comparer))!
                .MakeGenericMethod(arguments).Invoke(null, null)!;
        }
        if (typeof(IComparable<T>).IsAssignableFrom(type) || typeof(IComparable).IsAssignableFrom(type) || type.IsEnum)
        {
            return Comparer<T>.Default;
        }
        if (!type.IsValueType)
        {
            return (IComparer<T>)Activator.CreateInstance(typeof(ObjectSerial.Order<>).MakeGenericType(type))!;
        }
        return Comparer<T>.Default;
    }
}

public static class StdEqual<T>
{
    public static readonly IEqualityComparer<T> Default =
        typeof(T).IsValueType || typeof(T) == typeof(string) ? EqualityComparer<T>.Default :
        (IEqualityComparer<T>)(object)ReferenceEqualityComparer.Instance;
}

public static class StdLess
{
    public static IComparer<T> Create<T>(Func<T, T, bool> less) => new PredicateOrder<T>(less);

    public static Func<T, T, bool> Predicate<T>(IComparer<T> order) =>
        order is PredicateOrder<T> predicate ? predicate.Less : (left, right) => order.Compare(left, right) < 0;

    private sealed class PredicateOrder<T>(Func<T, T, bool> less) : IComparer<T>
    {
        public readonly Func<T, T, bool> Less = less;

        public int Compare(T? left, T? right) => Less(left!, right!) ? -1 : Less(right!, left!) ? 1 : 0;
    }
}
