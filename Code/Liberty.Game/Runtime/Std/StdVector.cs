using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Liberty.Game.Runtime;

[DebuggerDisplay("size = {size()}")]
public class StdVector<T> : IEnumerable<T>
{
    private const int EditLogSize = 16;

    private T[] items = [];
    private int count;
    private readonly Func<T>? factory;
    private int modifications;
#if DEBUG
    private int reallocations;
    private long edits;
    private readonly long[] editSerials = new long[EditLogSize];
    private readonly int[] editIndexes = new int[EditLogSize];
#endif

    public StdVector(Func<T>? factory = null)
    {
        this.factory = factory;
    }

    public StdVector(int count, Func<T>? factory = null)
    {
        this.factory = factory;
        resize(count);
    }

    public StdVector(int count, T value, Func<T>? factory = null)
    {
        this.factory = factory;
        resize(count, value);
    }

    public StdVector(ReadOnlySpan<T> values, Func<T>? factory = null)
    {
        this.factory = factory;
        assign(values);
    }

    public Func<T>? Factory => factory;

    public ref T this[int index]
    {
        get
        {
            if ((uint)index >= (uint)count)
            {
                throw new IndexOutOfRangeException($"vector index {index} out of range (size {count})");
            }
            return ref items[index];
        }
    }

    public ref T at(int index) => ref this[index];

    public ref T front() => ref this[0];

    public ref T back() => ref this[count - 1];

    public Span<T> data() => items.AsSpan(0, count);

    public int size() => count;

    public bool empty() => count == 0;

    public int capacity() => items.Length;

    public void reserve(int capacity)
    {
        if (capacity > items.Length)
        {
            Reallocate(capacity);
        }
    }

    public void shrink_to_fit()
    {
        if (count != items.Length)
        {
            Reallocate(count);
        }
    }

    public void resize(int newSize)
    {
        if (newSize < count)
        {
            Truncate(newSize);
            return;
        }
        int old = Extend(newSize);
        for (int index = old; index < newSize; index++)
        {
            items[index] = MakeDefault();
        }
    }

    public void resize(int newSize, T value)
    {
        if (newSize < count)
        {
            Truncate(newSize);
            return;
        }
        int old = Extend(newSize);
        items.AsSpan(old, newSize - old).Fill(value);
    }

    public void assign(int newSize, T value)
    {
        clear();
        resize(newSize, value);
    }

    public void assign(ReadOnlySpan<T> values)
    {
        T[] copy = values.ToArray();
        clear();
        Extend(copy.Length);
        copy.CopyTo(items, 0);
    }

    public void clear()
    {
        if (count != 0)
        {
            Truncate(0);
        }
    }

    public void push_back(T value)
    {
        int old = Extend(count + 1);
        items[old] = value;
    }

    public ref T emplace_back()
    {
        push_back(MakeDefault());
        return ref items[count - 1];
    }

    public ref T emplace_back(T value)
    {
        push_back(value);
        return ref items[count - 1];
    }

    public void pop_back()
    {
        if (count == 0)
        {
            throw new InvalidOperationException("pop_back on an empty vector");
        }
        Truncate(count - 1);
    }

    public Iterator insert(Iterator position, T value) => insert(position, 1, value);

    public Iterator insert(Iterator position, int number, T value)
    {
        int index = CheckPosition(position);
        OpenGap(index, number);
        items.AsSpan(index, number).Fill(value);
        return new Iterator(this, index);
    }

    public Iterator insert(Iterator position, ReadOnlySpan<T> values)
    {
        int index = CheckPosition(position);
        T[] copy = values.ToArray();
        OpenGap(index, copy.Length);
        copy.CopyTo(items, index);
        return new Iterator(this, index);
    }

    public Iterator insert(Iterator position, Iterator first, Iterator last) =>
        insert(position, first.vector.items.AsSpan(first.index, last.index - first.index));

    public Iterator erase(Iterator position)
    {
        int index = CheckPosition(position);
        if (index >= count)
        {
            throw new InvalidOperationException("erase of a vector's end");
        }
        return erase(position, new Iterator(this, index + 1));
    }

    public Iterator erase(Iterator first, Iterator last)
    {
        int start = CheckPosition(first);
        int end = CheckPosition(last);
        if (end < start)
        {
            throw new InvalidOperationException("erase of a reversed range");
        }
        if (end > start)
        {
            Array.Copy(items, end, items, start, count - end);
            int newCount = count - (end - start);
            Array.Clear(items, newCount, count - newCount);
            count = newCount;
            Edited(start);
        }
        return new Iterator(this, start);
    }

    public void swap(StdVector<T> other)
    {
        (items, other.items) = (other.items, items);
        (count, other.count) = (other.count, count);
        Reallocated();
        other.Reallocated();
    }

    public Iterator begin() => new(this, 0);

    public Iterator end() => new(this, count);

    public ReverseIterator rbegin() => new(new Iterator(this, count));

    public ReverseIterator rend() => new(new Iterator(this, 0));

    public StdVector<T> Clone()
    {
        StdVector<T> copy = new(factory);
        copy.assign(data());
        return copy;
    }

    public StdVector<T> CloneDeep()
    {
        StdVector<T> copy = new(factory);
        copy.reserve(count);
        for (int index = 0; index < count; index++)
        {
            copy.push_back(Std.CloneElement(items[index]));
        }
        return copy;
    }

    public void CopyFromDeep(StdVector<T> other)
    {
        if (!ReferenceEquals(this, other))
        {
            clear();
            for (int index = 0; index < other.count; index++)
            {
                push_back(Std.CloneElement(other.items[index]));
            }
        }
    }

    public void CopyFrom(StdVector<T> other)
    {
        if (!ReferenceEquals(this, other))
        {
            assign(other.data());
        }
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<T> IEnumerable<T>.GetEnumerator()
    {
        for (int index = 0; index < count; index++)
        {
            yield return items[index];
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

    private T MakeDefault() => factory is null ? default! : factory();

    private int Extend(int newSize)
    {
        Grow(newSize);
        int old = count;
        count = newSize;
        Edited(old);
        return old;
    }

    private void Grow(int newSize)
    {
        if (newSize > items.Length)
        {
            int old = items.Length;
            int geometric = old > int.MaxValue - old / 2 ? int.MaxValue : old + old / 2;
            Reallocate(Math.Max(geometric, newSize));
        }
    }

    private void Reallocate(int capacity)
    {
        T[] newItems = new T[capacity];
        Array.Copy(items, newItems, count);
        items = newItems;
        Reallocated();
    }

    private void Truncate(int newSize)
    {
        Array.Clear(items, newSize, count - newSize);
        int old = count;
        count = newSize;
        Edited(newSize);
    }

    private void OpenGap(int index, int number)
    {
        if (number <= 0)
        {
            return;
        }
        Grow(count + number);
        Array.Copy(items, index, items, index + number, count - index);
        count += number;
        Edited(index);
    }

    private int CheckPosition(Iterator position)
    {
        if (!ReferenceEquals(position.vector, this))
        {
            throw new InvalidOperationException("an iterator of another vector");
        }
        position.Check();
        if ((uint)position.index > (uint)count)
        {
            throw new IndexOutOfRangeException($"vector iterator {position.index} out of range (size {count})");
        }
        return position.index;
    }

    private void Reallocated()
    {
        modifications++;
#if DEBUG
        reallocations++;
#endif
    }

    private void Edited(int index)
    {
        modifications++;
#if DEBUG
        long serial = ++edits;
        editSerials[serial % EditLogSize] = serial;
        editIndexes[serial % EditLogSize] = index;
#endif
    }

#if DEBUG
    private bool IsValid(int index, int reallocation, long edit)
    {
        if (reallocation != reallocations)
        {
            return false;
        }
        for (long serial = Math.Max(edit + 1, edits - EditLogSize + 1); serial <= edits; serial++)
        {
            if (editSerials[serial % EditLogSize] == serial && editIndexes[serial % EditLogSize] <= index)
            {
                return false;
            }
        }
        return true;
    }
#endif

    [DebuggerDisplay("[{index}]")]
    public readonly struct Iterator : IStdIterator<Iterator, T>, IEquatable<Iterator>, IComparable<Iterator>
    {
        internal readonly StdVector<T> vector;
        internal readonly int index;
#if DEBUG
        private readonly int reallocation;
        private readonly long edit;
#endif

        internal Iterator(StdVector<T> vector, int index)
        {
            this.vector = vector;
            this.index = index;
#if DEBUG
            reallocation = vector.reallocations;
            edit = vector.edits;
#endif
        }

        private Iterator(Iterator from, int index)
        {
            vector = from.vector;
            this.index = index;
#if DEBUG
            reallocation = from.reallocation;
            edit = from.edit;
#endif
        }

        public ref T Value
        {
            get
            {
                Check();
                return ref vector[index];
            }
        }

        public ref T this[int offset] => ref (this + offset).Value;

        public int Index => index;

        [Conditional("DEBUG")]
        internal void Check()
        {
#if DEBUG
            if (vector is not null && !vector.IsValid(index, reallocation, edit))
            {
                throw new InvalidOperationException("use of a vector iterator that C++ had invalidated");
            }
#endif
        }

        public static Iterator operator ++(Iterator it) => it + 1;

        public static Iterator operator --(Iterator it) => it - 1;

        public static Iterator operator +(Iterator it, int offset)
        {
            it.Check();
            return it.vector is null ? new Iterator(it, it.index + offset) : new Iterator(it.vector, it.index + offset);
        }

        public static Iterator operator -(Iterator it, int offset) => it + -offset;

        public static int operator -(Iterator left, Iterator right) => left.index - right.index;

        public static bool operator ==(Iterator left, Iterator right) => left.Equals(right);

        public static bool operator !=(Iterator left, Iterator right) => !left.Equals(right);

        public static bool operator <(Iterator left, Iterator right) => left.index < right.index;

        public static bool operator >(Iterator left, Iterator right) => left.index > right.index;

        public static bool operator <=(Iterator left, Iterator right) => left.index <= right.index;

        public static bool operator >=(Iterator left, Iterator right) => left.index >= right.index;

        public bool Equals(Iterator other) => ReferenceEquals(vector, other.vector) && index == other.index;

        public int CompareTo(Iterator other) => index.CompareTo(other.index);

        public override bool Equals(object? obj) => obj is Iterator other && Equals(other);

        public override int GetHashCode() => index;
    }

    public readonly struct ReverseIterator : IStdIterator<ReverseIterator, T>, IEquatable<ReverseIterator>
    {
        private readonly Iterator current;

        internal ReverseIterator(Iterator current)
        {
            this.current = current;
        }

        public ref T Value => ref (current - 1).Value;

        public Iterator @base() => current;

        public static ReverseIterator operator ++(ReverseIterator it) => new(it.current - 1);

        public static ReverseIterator operator --(ReverseIterator it) => new(it.current + 1);

        public static bool operator ==(ReverseIterator left, ReverseIterator right) => left.Equals(right);

        public static bool operator !=(ReverseIterator left, ReverseIterator right) => !left.Equals(right);

        public bool Equals(ReverseIterator other) => current == other.current;

        public override bool Equals(object? obj) => obj is ReverseIterator other && Equals(other);

        public override int GetHashCode() => current.GetHashCode();
    }

    public ref struct Enumerator
    {
        private readonly StdVector<T> vector;
        private readonly int modifications;
        private int index;

        internal Enumerator(StdVector<T> vector)
        {
            this.vector = vector;
            modifications = vector.modifications;
            index = -1;
        }

        public readonly ref T Current => ref vector.items[index];

        public bool MoveNext()
        {
#if DEBUG
            if (vector.modifications != modifications)
            {
                throw new InvalidOperationException("a vector changed during a range-for over it");
            }
#endif
            return ++index < vector.count;
        }
    }
}
