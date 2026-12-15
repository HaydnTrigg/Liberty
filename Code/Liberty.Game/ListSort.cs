using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Liberty.Game;

// Derived from Microsoft's STL (<algorithm>, <__msvc_heap_algorithms.hpp>).
// Copyright (c) Microsoft Corporation.
// SPDX-License-Identifier: Apache-2.0 WITH LLVM-exception.
// Licensed under the Apache License, Version 2.0, with the LLVM exception
// (https://github.com/microsoft/STL/blob/main/LICENSE.txt). The C# version is part of Liberty.
public static class ListSort
{
    private const int InsertionSortMaximum = 32;

    private const int NintherThreshold = 40;

    public static void SortAsVisualCpp<T>(this List<T> list, Func<T, T, bool> less) => SortAsVisualCpp(CollectionsMarshal.AsSpan(list), less);

    public static void SortAsVisualCpp<T>(Span<T> items, Func<T, T, bool> less) => SortUnchecked(items, 0, items.Length, items.Length, less);

    private static void InsertionSortUnchecked<T>(Span<T> items, int first, int last, Func<T, T, bool> less)
    {
        if (first != last)
        {
            for (int current = first; ++current != last;)
            {
                int hole = current;
                T value = items[current];

                if (less(value, items[first]))
                {
                    items.Slice(first, current - first).CopyTo(items.Slice(first + 1));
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

    private static void MedianOfThreeUnchecked<T>(Span<T> items, int first, int middle, int last, Func<T, T, bool> less)
    {
        if (less(items[middle], items[first]))
        {
            Swap(items, middle, first);
        }

        if (less(items[last], items[middle]))
        {
            Swap(items, last, middle);

            if (less(items[middle], items[first]))
            {
                Swap(items, middle, first);
            }
        }
    }

    private static void GuessMedianUnchecked<T>(Span<T> items, int first, int middle, int last, Func<T, T, bool> less)
    {
        int count = last - first;
        if (NintherThreshold < count)
        {
            int step = (count + 1) >> 3;
            int twoStep = step << 1;
            MedianOfThreeUnchecked(items, first, first + step, first + twoStep, less);
            MedianOfThreeUnchecked(items, middle - step, middle, middle + step, less);
            MedianOfThreeUnchecked(items, last - twoStep, last - step, last, less);
            MedianOfThreeUnchecked(items, first + step, middle, last - step, less);
        }
        else
        {
            MedianOfThreeUnchecked(items, first, middle, last, less);
        }
    }

    private static (int First, int Last) PartitionByPivotUnchecked<T>(Span<T> items, int first, int pivotFirst, int last,
        Func<T, T, bool> less)
    {
        int pivotEnd = pivotFirst + 1;

        while (first < pivotFirst && !less(items[pivotFirst - 1], items[pivotFirst]) && !less(items[pivotFirst], items[pivotFirst - 1]))
        {
            --pivotFirst;
        }

        while (pivotEnd < last && !less(items[pivotEnd], items[pivotFirst]) && !less(items[pivotFirst], items[pivotEnd]))
        {
            ++pivotEnd;
        }

        int greaterEnd = pivotEnd;
        int lessStart = pivotFirst;

        for (;;)
        {
            for (; greaterEnd < last; ++greaterEnd)
            {
                if (less(items[pivotFirst], items[greaterEnd]))
                {
                    continue;
                }
                else if (less(items[greaterEnd], items[pivotFirst]))
                {
                    break;
                }
                else if (pivotEnd != greaterEnd)
                {
                    Swap(items, pivotEnd, greaterEnd);
                    ++pivotEnd;
                }
                else
                {
                    ++pivotEnd;
                }
            }

            for (; first < lessStart; --lessStart)
            {
                int beforeLessStart = lessStart - 1;
                if (less(items[beforeLessStart], items[pivotFirst]))
                {
                    continue;
                }
                else if (less(items[pivotFirst], items[beforeLessStart]))
                {
                    break;
                }
                else if (--pivotFirst != beforeLessStart)
                {
                    Swap(items, pivotFirst, beforeLessStart);
                }
            }

            if (lessStart == first && greaterEnd == last)
            {
                return (pivotFirst, pivotEnd);
            }

            if (lessStart == first)
            {
                if (pivotEnd != greaterEnd)
                {
                    Swap(items, pivotFirst, pivotEnd);
                }

                ++pivotEnd;
                Swap(items, pivotFirst, greaterEnd);
                ++pivotFirst;
                ++greaterEnd;
            }
            else if (greaterEnd == last)
            {
                if (--lessStart != --pivotFirst)
                {
                    Swap(items, lessStart, pivotFirst);
                }

                Swap(items, pivotFirst, --pivotEnd);
            }
            else
            {
                Swap(items, greaterEnd, --lessStart);
                ++greaterEnd;
            }
        }
    }

    private static (int First, int Last) PartitionByMedianGuessUnchecked<T>(Span<T> items, int first, int last,
        Func<T, T, bool> less)
    {
        int middle = first + ((last - first) >> 1);
        GuessMedianUnchecked(items, first, middle, last - 1, less);

        return PartitionByPivotUnchecked(items, first, middle, last, less);
    }

    private static void SortUnchecked<T>(Span<T> items, int first, int last, int divisionBudget, Func<T, T, bool> less)
    {
        for (;;)
        {
            if (last - first <= InsertionSortMaximum)
            {
                InsertionSortUnchecked(items, first, last, less);
                return;
            }

            if (divisionBudget <= 0)
            {
                MakeHeapUnchecked(items, first, last, less);
                SortHeapUnchecked(items, first, last, less);
                return;
            }

            (int equalFirst, int equalEnd) = PartitionByMedianGuessUnchecked(items, first, last, less);

            divisionBudget = (divisionBudget >> 1) + (divisionBudget >> 2);

            if (equalFirst - first < last - equalEnd)
            {
                SortUnchecked(items, first, equalFirst, divisionBudget, less);
                first = equalEnd;
            }
            else
            {
                SortUnchecked(items, equalEnd, last, divisionBudget, less);
                last = equalFirst;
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
