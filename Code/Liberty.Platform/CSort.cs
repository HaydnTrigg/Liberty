using System;

namespace Liberty.Platform;

public static class CSort
{
    public static void QuickSort<T>(Span<T> items, Func<T, T, int> compare)
    {
        const int CUTOFF = 8;
        Span<int> lostk = stackalloc int[8 * IntPtr.Size - 2];
        Span<int> histk = stackalloc int[8 * IntPtr.Size - 2];
        int stkptr = 0;
        int num = items.Length;

        if (num < 2)
            return;

        int lo = 0;
        int hi = num - 1;

        for (;;)
        {
            int size = hi - lo + 1;
            if (size <= CUTOFF)
            {
                ShortSort(items, lo, hi, compare);
            }
            else
            {
                int mid = lo + (size / 2);

                if (compare(items[lo], items[mid]) > 0)
                    Swap(items, lo, mid);

                if (compare(items[lo], items[hi]) > 0)
                    Swap(items, lo, hi);

                if (compare(items[mid], items[hi]) > 0)
                    Swap(items, mid, hi);

                int loguy = lo;
                int higuy = hi;

                for (;;)
                {
                    if (mid > loguy)
                    {
                        do
                        {
                            loguy += 1;
                        }
                        while (loguy < mid && compare(items[loguy], items[mid]) <= 0);
                    }
                    if (mid <= loguy)
                    {
                        do
                        {
                            loguy += 1;
                        }
                        while (loguy <= hi && compare(items[loguy], items[mid]) <= 0);
                    }

                    do
                    {
                        higuy -= 1;
                    }
                    while (higuy > mid && compare(items[higuy], items[mid]) > 0);

                    if (higuy < loguy)
                        break;

                    Swap(items, loguy, higuy);

                    if (mid == higuy)
                        mid = loguy;
                }

                higuy += 1;
                if (mid < higuy)
                {
                    do
                    {
                        higuy -= 1;
                    }
                    while (higuy > mid && compare(items[higuy], items[mid]) == 0);
                }
                if (mid >= higuy)
                {
                    do
                    {
                        higuy -= 1;
                    }
                    while (higuy > lo && compare(items[higuy], items[mid]) == 0);
                }

                if (higuy - lo >= hi - loguy)
                {
                    if (lo < higuy)
                    {
                        lostk[stkptr] = lo;
                        histk[stkptr] = higuy;
                        ++stkptr;
                    }

                    if (loguy < hi)
                    {
                        lo = loguy;
                        continue;
                    }
                }
                else
                {
                    if (loguy < hi)
                    {
                        lostk[stkptr] = loguy;
                        histk[stkptr] = hi;
                        ++stkptr;
                    }

                    if (lo < higuy)
                    {
                        hi = higuy;
                        continue;
                    }
                }
            }

            --stkptr;
            if (stkptr >= 0)
            {
                lo = lostk[stkptr];
                hi = histk[stkptr];
                continue;
            }
            else
            {
                return;
            }
        }
    }

    private static void ShortSort<T>(Span<T> items, int lo, int hi, Func<T, T, int> compare)
    {
        while (hi > lo)
        {
            int max = lo;
            for (int p = lo + 1; p <= hi; p += 1)
            {
                if (compare(items[p], items[max]) > 0)
                {
                    max = p;
                }
            }

            Swap(items, max, hi);
            hi -= 1;
        }
    }

    private static void Swap<T>(Span<T> items, int a, int b)
    {
        if (a != b)
        {
            T tmp = items[a];
            items[a] = items[b];
            items[b] = tmp;
        }
    }
}
