using System;
using System.Collections.Generic;

namespace Liberty.Platform;

public static class CRuntimeSort
{
    public static void QuickSort<T>(Span<T> items, Func<T, T, int> compare)
    {
        const int Cutoff = 8;
        Stack<(int Low, int High)> largerPartitionsToSort = new();
        int count = items.Length;

        if (count < 2)
            return;

        int low = 0;
        int high = count - 1;

        for (;;)
        {
            int size = high - low + 1;
            if (size <= Cutoff)
            {
                ShortSort(items, low, high, compare);
            }
            else
            {
                int middle = low + (size / 2);

                if (compare(items[low], items[middle]) > 0)
                    Swap(items, low, middle);

                if (compare(items[low], items[high]) > 0)
                    Swap(items, low, high);

                if (compare(items[middle], items[high]) > 0)
                    Swap(items, middle, high);

                int lowScan = low;
                int highScan = high;

                for (;;)
                {
                    if (middle > lowScan)
                    {
                        do
                        {
                            lowScan += 1;
                        }
                        while (lowScan < middle && compare(items[lowScan], items[middle]) <= 0);
                    }
                    if (middle <= lowScan)
                    {
                        do
                        {
                            lowScan += 1;
                        }
                        while (lowScan <= high && compare(items[lowScan], items[middle]) <= 0);
                    }

                    do
                    {
                        highScan -= 1;
                    }
                    while (highScan > middle && compare(items[highScan], items[middle]) > 0);

                    if (highScan < lowScan)
                        break;

                    Swap(items, lowScan, highScan);

                    if (middle == highScan)
                        middle = lowScan;
                }

                highScan += 1;
                if (middle < highScan)
                {
                    do
                    {
                        highScan -= 1;
                    }
                    while (highScan > middle && compare(items[highScan], items[middle]) == 0);
                }
                if (middle >= highScan)
                {
                    do
                    {
                        highScan -= 1;
                    }
                    while (highScan > low && compare(items[highScan], items[middle]) == 0);
                }

                if (highScan - low >= high - lowScan)
                {
                    if (low < highScan)
                    {
                        largerPartitionsToSort.Push((low, highScan));
                    }

                    if (lowScan < high)
                    {
                        low = lowScan;
                        continue;
                    }
                }
                else
                {
                    if (lowScan < high)
                    {
                        largerPartitionsToSort.Push((lowScan, high));
                    }

                    if (low < highScan)
                    {
                        high = highScan;
                        continue;
                    }
                }
            }

            if (!largerPartitionsToSort.TryPop(out (int Low, int High) partition))
            {
                return;
            }
            (low, high) = partition;
        }
    }

    private static void ShortSort<T>(Span<T> items, int low, int high, Func<T, T, int> compare)
    {
        while (high > low)
        {
            int largest = low;
            for (int index = low + 1; index <= high; index += 1)
            {
                if (compare(items[index], items[largest]) > 0)
                {
                    largest = index;
                }
            }

            Swap(items, largest, high);
            high -= 1;
        }
    }

    private static void Swap<T>(Span<T> items, int first, int second)
    {
        if (first != second)
        {
            T firstItem = items[first];
            items[first] = items[second];
            items[second] = firstItem;
        }
    }
}
