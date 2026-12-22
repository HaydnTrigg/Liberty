// Derived from Microsoft's STL (<algorithm>, <__msvc_heap_algorithms.hpp>).
// Copyright (c) Microsoft Corporation.
// SPDX-License-Identifier: Apache-2.0 WITH LLVM-exception.
// Licensed under the Apache License, Version 2.0, with the LLVM exception
// (https://github.com/microsoft/STL/blob/main/LICENSE.txt). The Rust version is part of Liberty.

const INSERTION_SORT_MAXIMUM: i32 = 32;

const NINTHER_THRESHOLD: i32 = 40;

const INTROSORT_SIZE_THRESHOLD: i32 = 16;

pub struct ListSort;

impl ListSort {
    pub fn sort_as_visual_cpp<T>(items: &mut [T], mut less: impl FnMut(&T, &T) -> bool) {
        let length = items.len() as i32;
        sort_unchecked(items, 0, length, length, &mut less);
    }

    pub fn sort_as_dotnet<T>(items: &mut [T], mut compare: impl FnMut(&T, &T) -> i32) {
        if items.len() > 1 {
            let depth_limit = 2 * ((items.len() as u32).ilog2() as i32 + 1);
            intro_sort(items, depth_limit, &mut compare);
        }
    }
}

fn insertion_sort_unchecked<T>(
    items: &mut [T],
    first: i32,
    last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    if first == last {
        return;
    }
    let mut current = first + 1;
    while current != last {
        let value = current as usize;
        if less(&items[value], &items[first as usize]) {
            items[first as usize..=value].rotate_right(1);
        } else {
            let mut hole = current;
            let mut previous = hole - 1;
            while less(&items[value], &items[previous as usize]) {
                hole = previous;
                previous -= 1;
            }
            items[hole as usize..=value].rotate_right(1);
        }
        current += 1;
    }
}

fn median_of_three_unchecked<T>(
    items: &mut [T],
    first: i32,
    middle: i32,
    last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    if less(&items[middle as usize], &items[first as usize]) {
        items.swap(middle as usize, first as usize);
    }
    if less(&items[last as usize], &items[middle as usize]) {
        items.swap(last as usize, middle as usize);
        if less(&items[middle as usize], &items[first as usize]) {
            items.swap(middle as usize, first as usize);
        }
    }
}

fn guess_median_unchecked<T>(
    items: &mut [T],
    first: i32,
    middle: i32,
    last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    let count = last - first;
    if NINTHER_THRESHOLD < count {
        let step = (count + 1) >> 3;
        let two_step = step << 1;
        median_of_three_unchecked(items, first, first + step, first + two_step, less);
        median_of_three_unchecked(items, middle - step, middle, middle + step, less);
        median_of_three_unchecked(items, last - two_step, last - step, last, less);
        median_of_three_unchecked(items, first + step, middle, last - step, less);
    } else {
        median_of_three_unchecked(items, first, middle, last, less);
    }
}

fn partition_by_pivot_unchecked<T>(
    items: &mut [T],
    first: i32,
    mut pivot_first: i32,
    last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) -> (i32, i32) {
    let at = |index: i32| index as usize;
    let mut pivot_end = pivot_first + 1;

    while first < pivot_first
        && !less(&items[at(pivot_first - 1)], &items[at(pivot_first)])
        && !less(&items[at(pivot_first)], &items[at(pivot_first - 1)])
    {
        pivot_first -= 1;
    }

    while pivot_end < last
        && !less(&items[at(pivot_end)], &items[at(pivot_first)])
        && !less(&items[at(pivot_first)], &items[at(pivot_end)])
    {
        pivot_end += 1;
    }

    let mut greater_end = pivot_end;
    let mut less_start = pivot_first;

    loop {
        while greater_end < last {
            if less(&items[at(pivot_first)], &items[at(greater_end)]) {
            } else if less(&items[at(greater_end)], &items[at(pivot_first)]) {
                break;
            } else if pivot_end != greater_end {
                items.swap(at(pivot_end), at(greater_end));
                pivot_end += 1;
            } else {
                pivot_end += 1;
            }
            greater_end += 1;
        }

        while first < less_start {
            let before_less_start = less_start - 1;
            if less(&items[at(before_less_start)], &items[at(pivot_first)]) {
            } else if less(&items[at(pivot_first)], &items[at(before_less_start)]) {
                break;
            } else {
                pivot_first -= 1;
                if pivot_first != before_less_start {
                    items.swap(at(pivot_first), at(before_less_start));
                }
            }
            less_start -= 1;
        }

        if less_start == first && greater_end == last {
            return (pivot_first, pivot_end);
        }

        if less_start == first {
            if pivot_end != greater_end {
                items.swap(at(pivot_first), at(pivot_end));
            }
            pivot_end += 1;
            items.swap(at(pivot_first), at(greater_end));
            pivot_first += 1;
            greater_end += 1;
        } else if greater_end == last {
            less_start -= 1;
            pivot_first -= 1;
            if less_start != pivot_first {
                items.swap(at(less_start), at(pivot_first));
            }
            pivot_end -= 1;
            items.swap(at(pivot_first), at(pivot_end));
        } else {
            less_start -= 1;
            items.swap(at(greater_end), at(less_start));
            greater_end += 1;
        }
    }
}

fn partition_by_median_guess_unchecked<T>(
    items: &mut [T],
    first: i32,
    last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) -> (i32, i32) {
    let middle = first + ((last - first) >> 1);
    guess_median_unchecked(items, first, middle, last - 1, less);
    partition_by_pivot_unchecked(items, first, middle, last, less)
}

fn sort_unchecked<T>(
    items: &mut [T],
    mut first: i32,
    mut last: i32,
    mut division_budget: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    loop {
        if last - first <= INSERTION_SORT_MAXIMUM {
            insertion_sort_unchecked(items, first, last, less);
            return;
        }

        if division_budget <= 0 {
            make_heap_unchecked(items, first, last, less);
            sort_heap_unchecked(items, first, last, less);
            return;
        }

        let (equal_first, equal_end) =
            partition_by_median_guess_unchecked(items, first, last, less);

        division_budget = (division_budget >> 1) + (division_budget >> 2);

        if equal_first - first < last - equal_end {
            sort_unchecked(items, first, equal_first, division_budget, less);
            first = equal_end;
        } else {
            sort_unchecked(items, equal_end, last, division_budget, less);
            last = equal_first;
        }
    }
}

fn push_heap_by_index<T>(
    items: &mut [T],
    first: i32,
    mut hole: i32,
    top: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    let mut index = (hole - 1) >> 1;
    while top < hole
        && less(
            &items[(first + index) as usize],
            &items[(first + hole) as usize],
        )
    {
        items.swap((first + hole) as usize, (first + index) as usize);
        hole = index;
        index = (hole - 1) >> 1;
    }
}

fn pop_heap_hole_by_index<T>(
    items: &mut [T],
    first: i32,
    mut hole: i32,
    bottom: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    let top = hole;
    let mut index = hole;

    let max_sequence_non_leaf = (bottom - 1) >> 1;
    while index < max_sequence_non_leaf {
        index = 2 * index + 2;
        if less(
            &items[(first + index) as usize],
            &items[(first + (index - 1)) as usize],
        ) {
            index -= 1;
        }
        items.swap((first + hole) as usize, (first + index) as usize);
        hole = index;
    }

    if index == max_sequence_non_leaf && bottom % 2 == 0 {
        items.swap((first + hole) as usize, (first + (bottom - 1)) as usize);
        hole = bottom - 1;
    }

    push_heap_by_index(items, first, hole, top, less);
}

fn pop_heap_unchecked<T>(
    items: &mut [T],
    first: i32,
    mut last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    if 2 <= last - first {
        last -= 1;
        items.swap(first as usize, last as usize);
        pop_heap_hole_by_index(items, first, 0, last - first, less);
    }
}

fn make_heap_unchecked<T>(
    items: &mut [T],
    first: i32,
    last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    let bottom = last - first;
    let mut hole = bottom >> 1;
    while hole > 0 {
        hole -= 1;
        pop_heap_hole_by_index(items, first, hole, bottom, less);
    }
}

fn sort_heap_unchecked<T>(
    items: &mut [T],
    first: i32,
    mut last: i32,
    less: &mut impl FnMut(&T, &T) -> bool,
) {
    while last - first >= 2 {
        pop_heap_unchecked(items, first, last, less);
        last -= 1;
    }
}

fn intro_sort<T>(items: &mut [T], mut depth_limit: i32, compare: &mut impl FnMut(&T, &T) -> i32) {
    let mut partition_size = items.len() as i32;
    while partition_size > 1 {
        if partition_size <= INTROSORT_SIZE_THRESHOLD {
            if partition_size == 2 {
                swap_if_greater(items, compare, 0, 1);
                return;
            }
            if partition_size == 3 {
                swap_if_greater(items, compare, 0, 1);
                swap_if_greater(items, compare, 0, 2);
                swap_if_greater(items, compare, 1, 2);
                return;
            }
            insertion_sort(&mut items[..partition_size as usize], compare);
            return;
        }
        if depth_limit == 0 {
            heap_sort(&mut items[..partition_size as usize], compare);
            return;
        }
        depth_limit -= 1;
        let pivot = pick_pivot_and_partition(&mut items[..partition_size as usize], compare);
        intro_sort(
            &mut items[(pivot + 1) as usize..partition_size as usize],
            depth_limit,
            compare,
        );
        partition_size = pivot;
    }
}

fn swap_if_greater<T>(
    items: &mut [T],
    compare: &mut impl FnMut(&T, &T) -> i32,
    left: usize,
    right: usize,
) {
    if compare(&items[left], &items[right]) > 0 {
        items.swap(left, right);
    }
}

fn pick_pivot_and_partition<T>(items: &mut [T], compare: &mut impl FnMut(&T, &T) -> i32) -> i32 {
    let high = items.len() as i32 - 1;
    let middle = high >> 1;
    swap_if_greater(items, compare, 0, middle as usize);
    swap_if_greater(items, compare, 0, high as usize);
    swap_if_greater(items, compare, middle as usize, high as usize);
    items.swap(middle as usize, (high - 1) as usize);
    let pivot = (high - 1) as usize;
    let mut left = 0i32;
    let mut right = high - 1;
    while left < right {
        left += 1;
        while compare(&items[left as usize], &items[pivot]) < 0 {
            left += 1;
        }
        right -= 1;
        while compare(&items[pivot], &items[right as usize]) < 0 {
            right -= 1;
        }
        if left >= right {
            break;
        }
        items.swap(left as usize, right as usize);
    }
    if left != high - 1 {
        items.swap(left as usize, (high - 1) as usize);
    }
    left
}

fn heap_sort<T>(items: &mut [T], compare: &mut impl FnMut(&T, &T) -> i32) {
    let count = items.len() as i32;
    let mut index = count >> 1;
    while index >= 1 {
        down_heap(items, index, count, compare);
        index -= 1;
    }
    let mut index = count;
    while index > 1 {
        items.swap(0, (index - 1) as usize);
        down_heap(items, 1, index - 1, compare);
        index -= 1;
    }
}

fn down_heap<T>(
    items: &mut [T],
    mut index: i32,
    count: i32,
    compare: &mut impl FnMut(&T, &T) -> i32,
) {
    while index <= count >> 1 {
        let mut child = 2 * index;
        if child < count && compare(&items[(child - 1) as usize], &items[child as usize]) < 0 {
            child += 1;
        }
        if compare(&items[(index - 1) as usize], &items[(child - 1) as usize]) >= 0 {
            break;
        }
        items.swap((index - 1) as usize, (child - 1) as usize);
        index = child;
    }
}

fn insertion_sort<T>(items: &mut [T], compare: &mut impl FnMut(&T, &T) -> i32) {
    for index in 0..items.len().saturating_sub(1) {
        let value = index + 1;
        let mut hole = index as isize;
        while hole >= 0 && compare(&items[value], &items[hole as usize]) < 0 {
            hole -= 1;
        }
        items[(hole + 1) as usize..=value].rotate_right(1);
    }
}
