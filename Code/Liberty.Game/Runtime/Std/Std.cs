using System;

namespace Liberty.Game.Runtime;

public static partial class Std
{
    public static T CloneElement<T>(T value) => value is IClone element ? (T)element.CloneObject() : value;

    public static void sort<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last) => sort(Range(first, last), Less<T>());

    public static void sort<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, T, bool> less) =>
        sort(Range(first, last), less);

    public static void sort<T>(Span<T> items) => sort(items, Less<T>());

    public static void stable_sort<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last) =>
        stable_sort(Range(first, last), Less<T>());

    public static void stable_sort<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, T, bool> less) =>
        stable_sort(Range(first, last), less);

    public static void stable_sort<T>(Span<T> items) => stable_sort(items, Less<T>());

    public static void stable_sort<T>(Span<T> items, Func<T, T, bool> less) => MergeSort(items.ToArray(), less).CopyTo(items);

    public static void qsort<T>(Span<T> items, Comparison<T> compare) => CQuickSort(items, compare);

    public static StdVector<T>.Iterator lower_bound<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, T value) =>
        first + lower_bound(Range(first, last), value, Less<T>());

    public static StdVector<T>.Iterator lower_bound<T, TValue>(StdVector<T>.Iterator first, StdVector<T>.Iterator last,
        TValue value, Func<T, TValue, bool> less) => first + lower_bound(Range(first, last), value, less);

    public static StdVector<T>.Iterator upper_bound<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, T value) =>
        first + upper_bound(Range(first, last), value, Less<T>());

    public static StdVector<T>.Iterator upper_bound<T, TValue>(StdVector<T>.Iterator first, StdVector<T>.Iterator last,
        TValue value, Func<TValue, T, bool> less) => first + upper_bound(Range(first, last), value, less);

    public static bool binary_search<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, T value) =>
        binary_search(Range(first, last), value, Less<T>());

    public static StdVector<T>.Iterator remove<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, T value) =>
        first + remove(Range(first, last), value);

    public static StdVector<T>.Iterator remove_if<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last,
        Func<T, bool> predicate) => first + remove_if(Range(first, last), predicate);

    public static StdVector<T>.Iterator unique<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last) =>
        first + unique(Range(first, last), Equal<T>());

    public static void reverse<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last) => Range(first, last).Reverse();

    public static void fill<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, T value) => Range(first, last).Fill(value);

    public static int lower_bound<T, TValue>(ReadOnlySpan<T> items, TValue value, Func<T, TValue, bool> less)
    {
        int first = 0;
        int count = items.Length;
        while (0 < count)
        {
            int count2 = count >> 1;
            int mid = first + count2;
            if (less(items[mid], value))
            {
                first = mid + 1;
                count -= count2 + 1;
            }
            else
            {
                count = count2;
            }
        }
        return first;
    }

    public static int upper_bound<T, TValue>(ReadOnlySpan<T> items, TValue value, Func<TValue, T, bool> less)
    {
        int first = 0;
        int count = items.Length;
        while (0 < count)
        {
            int count2 = count >> 1;
            int mid = first + count2;
            if (less(value, items[mid]))
            {
                count = count2;
            }
            else
            {
                first = mid + 1;
                count -= count2 + 1;
            }
        }
        return first;
    }

    public static bool binary_search<T>(ReadOnlySpan<T> items, T value, Func<T, T, bool> less)
    {
        int index = lower_bound(items, value, less);
        return index != items.Length && !less(value, items[index]);
    }

    public static int find<T>(ReadOnlySpan<T> items, T value)
    {
        for (int index = 0; index < items.Length; index++)
        {
            if (StdEqual<T>.Default.Equals(items[index], value))
            {
                return index;
            }
        }
        return items.Length;
    }

    public static int find_if<T>(ReadOnlySpan<T> items, Func<T, bool> predicate)
    {
        for (int index = 0; index < items.Length; index++)
        {
            if (predicate(items[index]))
            {
                return index;
            }
        }
        return items.Length;
    }

    public static int remove<T>(Span<T> items, T value) => remove_if(items, item => StdEqual<T>.Default.Equals(item, value));

    public static int remove_if<T>(Span<T> items, Func<T, bool> predicate)
    {
        int first = find_if((ReadOnlySpan<T>)items, predicate);
        if (first != items.Length)
        {
            for (int index = first + 1; index < items.Length; index++)
            {
                if (!predicate(items[index]))
                {
                    items[first++] = items[index];
                }
            }
        }
        return first;
    }

    public static int unique<T>(Span<T> items, Func<T, T, bool> equal)
    {
        if (items.Length == 0)
        {
            return 0;
        }
        int kept = 0;
        for (int index = 1; index < items.Length; index++)
        {
            if (!equal(items[kept], items[index]))
            {
                items[++kept] = items[index];
            }
        }
        return kept + 1;
    }

    public static TIt find<TIt, T>(TIt first, TIt last, T value) where TIt : struct, IStdIterator<TIt, T>
    {
        for (; first != last; ++first)
        {
            if (StdEqual<T>.Default.Equals(first.Value, value))
            {
                break;
            }
        }
        return first;
    }

    public static int count<TIt, T>(TIt first, TIt last, T value) where TIt : struct, IStdIterator<TIt, T>
    {
        int result = 0;
        for (; first != last; ++first)
        {
            if (StdEqual<T>.Default.Equals(first.Value, value))
            {
                result++;
            }
        }
        return result;
    }

    public static StdVector<T>.Iterator find_if<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, bool> predicate) =>
        FindIf<StdVector<T>.Iterator, T>(first, last, predicate);

    public static StdList<T>.Iterator find_if<T>(StdList<T>.Iterator first, StdList<T>.Iterator last, Func<T, bool> predicate) =>
        FindIf<StdList<T>.Iterator, T>(first, last, predicate);

    public static StdTree<TKey, T>.Iterator find_if<TKey, T>(StdTree<TKey, T>.Iterator first, StdTree<TKey, T>.Iterator last,
        Func<T, bool> predicate) => FindIf<StdTree<TKey, T>.Iterator, T>(first, last, predicate);

    public static int count_if<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, bool> predicate) =>
        CountIf<StdVector<T>.Iterator, T>(first, last, predicate);

    public static int count_if<T>(StdList<T>.Iterator first, StdList<T>.Iterator last, Func<T, bool> predicate) =>
        CountIf<StdList<T>.Iterator, T>(first, last, predicate);

    public static int count_if<TKey, T>(StdTree<TKey, T>.Iterator first, StdTree<TKey, T>.Iterator last, Func<T, bool> predicate) =>
        CountIf<StdTree<TKey, T>.Iterator, T>(first, last, predicate);

    public static bool any_of<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, bool> predicate) =>
        find_if(first, last, predicate) != last;

    public static bool any_of<T>(StdList<T>.Iterator first, StdList<T>.Iterator last, Func<T, bool> predicate) =>
        find_if(first, last, predicate) != last;

    public static bool any_of<TKey, T>(StdTree<TKey, T>.Iterator first, StdTree<TKey, T>.Iterator last, Func<T, bool> predicate) =>
        find_if(first, last, predicate) != last;

    public static bool none_of<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, bool> predicate) =>
        !any_of(first, last, predicate);

    public static bool none_of<T>(StdList<T>.Iterator first, StdList<T>.Iterator last, Func<T, bool> predicate) =>
        !any_of(first, last, predicate);

    public static bool none_of<TKey, T>(StdTree<TKey, T>.Iterator first, StdTree<TKey, T>.Iterator last, Func<T, bool> predicate) =>
        !any_of(first, last, predicate);

    public static bool all_of<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last, Func<T, bool> predicate) =>
        !any_of(first, last, item => !predicate(item));

    public static bool all_of<T>(StdList<T>.Iterator first, StdList<T>.Iterator last, Func<T, bool> predicate) =>
        !any_of(first, last, item => !predicate(item));

    public static bool all_of<TKey, T>(StdTree<TKey, T>.Iterator first, StdTree<TKey, T>.Iterator last, Func<T, bool> predicate) =>
        !any_of(first, last, item => !predicate(item));

    public static StdVector<T>.Iterator min_element<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last,
        Func<T, T, bool>? less = null) => MinElement<StdVector<T>.Iterator, T>(first, last, less ?? Less<T>());

    public static StdList<T>.Iterator min_element<T>(StdList<T>.Iterator first, StdList<T>.Iterator last,
        Func<T, T, bool>? less = null) => MinElement<StdList<T>.Iterator, T>(first, last, less ?? Less<T>());

    public static StdVector<T>.Iterator max_element<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last,
        Func<T, T, bool>? less = null) => MaxElement<StdVector<T>.Iterator, T>(first, last, less ?? Less<T>());

    public static StdList<T>.Iterator max_element<T>(StdList<T>.Iterator first, StdList<T>.Iterator last,
        Func<T, T, bool>? less = null) => MaxElement<StdList<T>.Iterator, T>(first, last, less ?? Less<T>());

    public static int distance<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last) => last - first;

    public static int distance<T>(StdList<T>.Iterator first, StdList<T>.Iterator last) => Distance<StdList<T>.Iterator, T>(first, last);

    public static int distance<TKey, T>(StdTree<TKey, T>.Iterator first, StdTree<TKey, T>.Iterator last) =>
        Distance<StdTree<TKey, T>.Iterator, T>(first, last);

    public static StdVector<T>.Iterator next<T>(StdVector<T>.Iterator it, int count = 1) => it + count;

    public static StdList<T>.Iterator next<T>(StdList<T>.Iterator it, int count = 1) => Advance<StdList<T>.Iterator, T>(it, count);

    public static StdTree<TKey, T>.Iterator next<TKey, T>(StdTree<TKey, T>.Iterator it, int count = 1) =>
        Advance<StdTree<TKey, T>.Iterator, T>(it, count);

    public static StdVector<T>.Iterator prev<T>(StdVector<T>.Iterator it, int count = 1) => it - count;

    public static StdList<T>.Iterator prev<T>(StdList<T>.Iterator it, int count = 1) => Advance<StdList<T>.Iterator, T>(it, -count);

    public static StdTree<TKey, T>.Iterator prev<TKey, T>(StdTree<TKey, T>.Iterator it, int count = 1) =>
        Advance<StdTree<TKey, T>.Iterator, T>(it, -count);

    public static void advance<T>(ref StdVector<T>.Iterator it, int count) => it += count;

    public static void advance<T>(ref StdList<T>.Iterator it, int count) => it = Advance<StdList<T>.Iterator, T>(it, count);

    public static void advance<TKey, T>(ref StdTree<TKey, T>.Iterator it, int count) => it = Advance<StdTree<TKey, T>.Iterator, T>(it, count);

    public static void swap<T>(ref T left, ref T right) => (left, right) = (right, left);

    public static Func<T, T, bool> Less<T>() => StdLess.Predicate(StdLess<T>.Default);

    public static Func<T, T, bool> Equal<T>() => StdEqual<T>.Default.Equals;

    internal static T[] MergeSort<T>(T[] items, Func<T, T, bool> less)
    {
        T[] buffer = new T[items.Length];
        T[] source = items;
        T[] target = buffer;
        for (int width = 1; width < items.Length; width *= 2)
        {
            for (int start = 0; start < items.Length; start += 2 * width)
            {
                int mid = Math.Min(start + width, items.Length);
                int end = Math.Min(start + 2 * width, items.Length);
                int left = start;
                int right = mid;
                for (int index = start; index < end; index++)
                {
                    if (left < mid && (right >= end || !less(source[right], source[left])))
                    {
                        target[index] = source[left++];
                    }
                    else
                    {
                        target[index] = source[right++];
                    }
                }
            }
            (source, target) = (target, source);
        }
        return source;
    }

    private static Span<T> Range<T>(StdVector<T>.Iterator first, StdVector<T>.Iterator last)
    {
        if (!ReferenceEquals(first.vector, last.vector))
        {
            throw new InvalidOperationException("a range over two vectors");
        }
        first.Check();
        last.Check();
        return first.vector.data()[first.index..last.index];
    }

    private static TIt FindIf<TIt, T>(TIt first, TIt last, Func<T, bool> predicate) where TIt : struct, IStdIterator<TIt, T>
    {
        for (; first != last; ++first)
        {
            if (predicate(first.Value))
            {
                break;
            }
        }
        return first;
    }

    private static int CountIf<TIt, T>(TIt first, TIt last, Func<T, bool> predicate) where TIt : struct, IStdIterator<TIt, T>
    {
        int result = 0;
        for (; first != last; ++first)
        {
            if (predicate(first.Value))
            {
                result++;
            }
        }
        return result;
    }

    private static TIt MinElement<TIt, T>(TIt first, TIt last, Func<T, T, bool> less) where TIt : struct, IStdIterator<TIt, T>
    {
        TIt found = first;
        if (first != last)
        {
            while (++first != last)
            {
                if (less(first.Value, found.Value))
                {
                    found = first;
                }
            }
        }
        return found;
    }

    private static TIt MaxElement<TIt, T>(TIt first, TIt last, Func<T, T, bool> less) where TIt : struct, IStdIterator<TIt, T>
    {
        TIt found = first;
        if (first != last)
        {
            while (++first != last)
            {
                if (less(found.Value, first.Value))
                {
                    found = first;
                }
            }
        }
        return found;
    }

    private static int Distance<TIt, T>(TIt first, TIt last) where TIt : struct, IStdIterator<TIt, T>
    {
        int result = 0;
        for (; first != last; ++first)
        {
            result++;
        }
        return result;
    }

    private static TIt Advance<TIt, T>(TIt it, int count) where TIt : struct, IStdIterator<TIt, T>
    {
        for (; count > 0; count--)
        {
            ++it;
        }
        for (; count < 0; count++)
        {
            --it;
        }
        return it;
    }

    private static void CQuickSort<T>(Span<T> items, Comparison<T> compare)
    {
        const int Cutoff = 8;
        if (items.Length < 2)
        {
            return;
        }
        Span<int> lowStack = stackalloc int[64];
        Span<int> highStack = stackalloc int[64];
        int stackPointer = 0;
        int lo = 0;
        int hi = items.Length - 1;
        while (true)
        {
            int size = hi - lo + 1;
            if (size <= Cutoff)
            {
                ShortSort(items, lo, hi, compare);
            }
            else
            {
                int mid = lo + size / 2;
                if (compare(items[lo], items[mid]) > 0)
                {
                    Swap(items, lo, mid);
                }
                if (compare(items[lo], items[hi]) > 0)
                {
                    Swap(items, lo, hi);
                }
                if (compare(items[mid], items[hi]) > 0)
                {
                    Swap(items, mid, hi);
                }

                int loGuy = lo;
                int hiGuy = hi;
                while (true)
                {
                    if (mid > loGuy)
                    {
                        do
                        {
                            loGuy++;
                        }
                        while (loGuy < mid && compare(items[loGuy], items[mid]) <= 0);
                    }
                    if (mid <= loGuy)
                    {
                        do
                        {
                            loGuy++;
                        }
                        while (loGuy <= hi && compare(items[loGuy], items[mid]) <= 0);
                    }
                    do
                    {
                        hiGuy--;
                    }
                    while (hiGuy > mid && compare(items[hiGuy], items[mid]) > 0);
                    if (hiGuy < loGuy)
                    {
                        break;
                    }
                    Swap(items, loGuy, hiGuy);
                    if (mid == hiGuy)
                    {
                        mid = loGuy;
                    }
                }

                hiGuy++;
                if (mid < hiGuy)
                {
                    do
                    {
                        hiGuy--;
                    }
                    while (hiGuy > mid && compare(items[hiGuy], items[mid]) == 0);
                }
                if (mid >= hiGuy)
                {
                    do
                    {
                        hiGuy--;
                    }
                    while (hiGuy > lo && compare(items[hiGuy], items[mid]) == 0);
                }

                if (hiGuy - lo >= hi - loGuy)
                {
                    if (lo < hiGuy)
                    {
                        lowStack[stackPointer] = lo;
                        highStack[stackPointer] = hiGuy;
                        stackPointer++;
                    }
                    if (loGuy < hi)
                    {
                        lo = loGuy;
                        continue;
                    }
                }
                else
                {
                    if (loGuy < hi)
                    {
                        lowStack[stackPointer] = loGuy;
                        highStack[stackPointer] = hi;
                        stackPointer++;
                    }
                    if (lo < hiGuy)
                    {
                        hi = hiGuy;
                        continue;
                    }
                }
            }

            if (--stackPointer < 0)
            {
                return;
            }
            lo = lowStack[stackPointer];
            hi = highStack[stackPointer];
        }
    }

    private static void ShortSort<T>(Span<T> items, int lo, int hi, Comparison<T> compare)
    {
        while (hi > lo)
        {
            int max = lo;
            for (int index = lo + 1; index <= hi; index++)
            {
                if (compare(items[index], items[max]) > 0)
                {
                    max = index;
                }
            }
            Swap(items, max, hi);
            hi--;
        }
    }
}
