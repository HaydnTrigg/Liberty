
using System;

namespace Liberty.Game.Runtime;

public static partial class Std
{
    private const int IsortMax = 32;

    public static void sort<T>(Span<T> items, Func<T, T, bool> less) => SortUnchecked(items, 0, items.Length, items.Length, less);

    public static void make_heap<T>(Span<T> items, Func<T, T, bool> less) => MakeHeapUnchecked(items, 0, items.Length, less);

    public static void push_heap<T>(Span<T> items, Func<T, T, bool> less)
    {
        int count = items.Length;
        if (2 <= count)
        {
            T value = items[--count];
            PushHeapByIndex(items, 0, count, 0, value, less);
        }
    }

    public static void pop_heap<T>(Span<T> items, Func<T, T, bool> less) => PopHeapUnchecked(items, 0, items.Length, less);

    public static void sort_heap<T>(Span<T> items, Func<T, T, bool> less) => SortHeapUnchecked(items, 0, items.Length, less);

    private static void InsertionSortUnchecked<T>(Span<T> items, int first, int last, Func<T, T, bool> less)
    {
        if (first != last)
        {
            for (int mid = first; ++mid != last;)
            {
                int hole = mid;
                T value = items[mid];

                if (less(value, items[first]))
                {
                    items.Slice(first, mid - first).CopyTo(items.Slice(first + 1));
                    items[first] = value;
                }
                else
                {
                    for (int previous = hole; less(value, items[--previous]); hole = previous)
                    {
                        items[hole] = items[previous];
                    }

                    items[hole] = value;
                }
            }
        }
    }

    private static void Med3Unchecked<T>(Span<T> items, int first, int mid, int last, Func<T, T, bool> less)
    {
        if (less(items[mid], items[first]))
        {
            Swap(items, mid, first);
        }

        if (less(items[last], items[mid]))
        {
            Swap(items, last, mid);

            if (less(items[mid], items[first]))
            {
                Swap(items, mid, first);
            }
        }
    }

    private static void GuessMedianUnchecked<T>(Span<T> items, int first, int mid, int last, Func<T, T, bool> less)
    {
        int count = last - first;
        if (40 < count)
        {
            int step = (count + 1) >> 3;
            int twoStep = step << 1;
            Med3Unchecked(items, first, first + step, first + twoStep, less);
            Med3Unchecked(items, mid - step, mid, mid + step, less);
            Med3Unchecked(items, last - twoStep, last - step, last, less);
            Med3Unchecked(items, first + step, mid, last - step, less);
        }
        else
        {
            Med3Unchecked(items, first, mid, last, less);
        }
    }

    private static (int First, int Last) PartitionByPivotUnchecked<T>(Span<T> items, int first, int pfirst, int last,
        Func<T, T, bool> less)
    {
        int plast = pfirst + 1;

        while (first < pfirst && !less(items[pfirst - 1], items[pfirst]) && !less(items[pfirst], items[pfirst - 1]))
        {
            --pfirst;
        }

        while (plast < last && !less(items[plast], items[pfirst]) && !less(items[pfirst], items[plast]))
        {
            ++plast;
        }

        int gfirst = plast;
        int glast = pfirst;

        for (;;)
        {
            for (; gfirst < last; ++gfirst)
            {
                if (less(items[pfirst], items[gfirst]))
                {
                    continue;
                }
                else if (less(items[gfirst], items[pfirst]))
                {
                    break;
                }
                else if (plast != gfirst)
                {
                    Swap(items, plast, gfirst);
                    ++plast;
                }
                else
                {
                    ++plast;
                }
            }

            for (; first < glast; --glast)
            {
                int glastPrevious = glast - 1;
                if (less(items[glastPrevious], items[pfirst]))
                {
                    continue;
                }
                else if (less(items[pfirst], items[glastPrevious]))
                {
                    break;
                }
                else if (--pfirst != glastPrevious)
                {
                    Swap(items, pfirst, glastPrevious);
                }
            }

            if (glast == first && gfirst == last)
            {
                return (pfirst, plast);
            }

            if (glast == first)
            {
                if (plast != gfirst)
                {
                    Swap(items, pfirst, plast);
                }

                ++plast;
                Swap(items, pfirst, gfirst);
                ++pfirst;
                ++gfirst;
            }
            else if (gfirst == last)
            {
                if (--glast != --pfirst)
                {
                    Swap(items, glast, pfirst);
                }

                Swap(items, pfirst, --plast);
            }
            else
            {
                Swap(items, gfirst, --glast);
                ++gfirst;
            }
        }
    }

    private static (int First, int Last) PartitionByMedianGuessUnchecked<T>(Span<T> items, int first, int last,
        Func<T, T, bool> less)
    {
        int mid = first + ((last - first) >> 1);
        GuessMedianUnchecked(items, first, mid, last - 1, less);

        return PartitionByPivotUnchecked(items, first, mid, last, less);
    }

    private static void SortUnchecked<T>(Span<T> items, int first, int last, int ideal, Func<T, T, bool> less)
    {
        for (;;)
        {
            if (last - first <= IsortMax)
            {
                InsertionSortUnchecked(items, first, last, less);
                return;
            }

            if (ideal <= 0)
            {
                MakeHeapUnchecked(items, first, last, less);
                SortHeapUnchecked(items, first, last, less);
                return;
            }

            (int midFirst, int midLast) = PartitionByMedianGuessUnchecked(items, first, last, less);

            ideal = (ideal >> 1) + (ideal >> 2);

            if (midFirst - first < last - midLast)
            {
                SortUnchecked(items, first, midFirst, ideal, less);
                first = midLast;
            }
            else
            {
                SortUnchecked(items, midLast, last, ideal, less);
                last = midFirst;
            }
        }
    }

    private static void PushHeapByIndex<T>(Span<T> items, int first, int hole, int top, T value, Func<T, T, bool> less)
    {
        for (int index = (hole - 1) >> 1;
            top < hole && less(items[first + index], value); index = (hole - 1) >> 1)
        {
            items[first + hole] = items[first + index];
            hole = index;
        }

        items[first + hole] = value;
    }

    private static void PopHeapHoleByIndex<T>(Span<T> items, int first, int hole, int bottom, T value, Func<T, T, bool> less)
    {
        int top = hole;
        int index = hole;

        int maxSequenceNonLeaf = (bottom - 1) >> 1;
        while (index < maxSequenceNonLeaf)
        {
            index = 2 * index + 2;
            if (less(items[first + index], items[first + (index - 1)]))
            {
                --index;
            }
            items[first + hole] = items[first + index];
            hole = index;
        }

        if (index == maxSequenceNonLeaf && bottom % 2 == 0)
        {
            items[first + hole] = items[first + (bottom - 1)];
            hole = bottom - 1;
        }

        PushHeapByIndex(items, first, hole, top, value, less);
    }

    private static void PopHeapHoleUnchecked<T>(Span<T> items, int first, int last, int destination, T value,
        Func<T, T, bool> less)
    {
        items[destination] = items[first];
        PopHeapHoleByIndex(items, first, 0, last - first, value, less);
    }

    private static void PopHeapUnchecked<T>(Span<T> items, int first, int last, Func<T, T, bool> less)
    {
        if (2 <= last - first)
        {
            --last;
            T value = items[last];
            PopHeapHoleUnchecked(items, first, last, last, value, less);
        }
    }

    private static void MakeHeapUnchecked<T>(Span<T> items, int first, int last, Func<T, T, bool> less)
    {
        int bottom = last - first;
        for (int hole = bottom >> 1; hole > 0;)
        {
            --hole;
            T value = items[first + hole];
            PopHeapHoleByIndex(items, first, hole, bottom, value, less);
        }
    }

    private static void SortHeapUnchecked<T>(Span<T> items, int first, int last, Func<T, T, bool> less)
    {
        for (; last - first >= 2; --last)
        {
            PopHeapUnchecked(items, first, last, less);
        }
    }

    private static void Swap<T>(Span<T> items, int left, int right) => (items[left], items[right]) = (items[right], items[left]);
}
