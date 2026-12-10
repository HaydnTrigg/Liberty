using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Liberty.Game.Runtime;

[DebuggerDisplay("size = {size()}")]
public class StdList<T> : IEnumerable<T>
{
    private readonly Node head;
    private readonly Func<T>? factory;
    private int count;
    private int modifications;

    public StdList(Func<T>? factory = null)
    {
        this.factory = factory;
        head = new Node(this, default!);
        head.next = head;
        head.previous = head;
    }

    public StdList(ReadOnlySpan<T> values, Func<T>? factory = null) : this(factory)
    {
        foreach (T value in values)
        {
            push_back(value);
        }
    }

    public int size() => count;

    public bool empty() => count == 0;

    public ref T front() => ref begin().Value;

    public ref T back() => ref new Iterator(head.previous).Value;

    public Iterator begin() => new(head.next);

    public Iterator end() => new(head);

    public ReverseIterator rbegin() => new(head.previous);

    public ReverseIterator rend() => new(head);

    public void push_back(T value) => insert(end(), value);

    public void push_front(T value) => insert(begin(), value);

    public ref T emplace_back(T value) => ref insert(end(), value).Value;

    public ref T emplace_back() => ref emplace_back(MakeDefault());

    public ref T emplace_front(T value) => ref insert(begin(), value).Value;

    public void pop_back() => erase(new Iterator(head.previous));

    public void pop_front() => erase(begin());

    public Iterator insert(Iterator position, T value)
    {
        Node before = Own(position);
        Node node = new(this, value);
        Link(node, before);
        count++;
        modifications++;
        return new Iterator(node);
    }

    public Iterator insert(Iterator position, int number, T value)
    {
        Iterator first = position;
        for (int index = 0; index < number; index++)
        {
            Iterator inserted = insert(position, value);
            if (index == 0)
            {
                first = inserted;
            }
        }
        return first;
    }

    public Iterator erase(Iterator position)
    {
        Node node = Own(position);
        if (node == head)
        {
            throw new InvalidOperationException("erase of a list's end");
        }
        Node next = node.next;
        Unlink(node);
        node.owner = null;
        count--;
        modifications++;
        return new Iterator(next);
    }

    public Iterator erase(Iterator first, Iterator last)
    {
        while (first != last)
        {
            first = erase(first);
        }
        return last;
    }

    public void clear() => erase(begin(), end());

    public void resize(int newSize)
    {
        while (count > newSize)
        {
            pop_back();
        }
        while (count < newSize)
        {
            push_back(MakeDefault());
        }
    }

    public int remove(T value) => remove_if(item => StdEqual<T>.Default.Equals(item, value));

    public int remove_if(Func<T, bool> predicate)
    {
        int removed = 0;
        for (Iterator it = begin(); it != end();)
        {
            if (predicate(it.Value))
            {
                it = erase(it);
                removed++;
            }
            else
            {
                ++it;
            }
        }
        return removed;
    }

    public int unique() => unique((left, right) => StdEqual<T>.Default.Equals(left, right));

    public int unique(Func<T, T, bool> equal)
    {
        int removed = 0;
        if (count < 2)
        {
            return 0;
        }
        Iterator kept = begin();
        for (Iterator it = Std.next(kept); it != end();)
        {
            if (equal(kept.Value, it.Value))
            {
                it = erase(it);
                removed++;
            }
            else
            {
                kept = it;
                ++it;
            }
        }
        return removed;
    }

    public void sort() => sort(StdLess.Predicate(StdLess<T>.Default));

    public void sort(Func<T, T, bool> less)
    {
        if (count < 2)
        {
            return;
        }
        Node[] nodes = new Node[count];
        int index = 0;
        for (Node node = head.next; node != head; node = node.next)
        {
            nodes[index++] = node;
        }
        Node[] sorted = Std.MergeSort(nodes, (left, right) => less(left.value, right.value));
        head.next = head;
        head.previous = head;
        foreach (Node node in sorted)
        {
            Link(node, head);
        }
        modifications++;
    }

    public void reverse()
    {
        Node node = head;
        do
        {
            (node.next, node.previous) = (node.previous, node.next);
            node = node.previous;
        }
        while (node != head);
        modifications++;
    }

    public void splice(Iterator position, StdList<T> other) => splice(position, other, other.begin(), other.end());

    public void splice(Iterator position, StdList<T> other, Iterator element) =>
        splice(position, other, element, Std.next(element));

    public void splice(Iterator position, StdList<T> other, Iterator first, Iterator last)
    {
        Node before = Own(position);
        other.Own(first);
        other.Own(last);
        while (first != last)
        {
            Node node = first.node;
            first = new Iterator(node.next);
            if (node == before)
            {
                continue;
            }
            other.Unlink(node);
            other.count--;
            Link(node, before);
            node.owner = this;
            count++;
        }
        modifications++;
        other.modifications++;
    }

    public void swap(StdList<T> other)
    {
        StdList<T> temporary = new(factory);
        temporary.splice(temporary.end(), this);
        splice(end(), other);
        other.splice(other.end(), temporary);
    }

    public StdList<T> Clone()
    {
        StdList<T> copy = new(factory);
        for (Node node = head.next; node != head; node = node.next)
        {
            copy.push_back(node.value);
        }
        return copy;
    }

    public StdList<T> CloneDeep()
    {
        StdList<T> copy = new(factory);
        for (Node node = head.next; node != head; node = node.next)
        {
            copy.push_back(Std.CloneElement(node.value));
        }
        return copy;
    }

    public void CopyFromDeep(StdList<T> other)
    {
        if (!ReferenceEquals(this, other))
        {
            clear();
            for (Node node = other.head.next; node != other.head; node = node.next)
            {
                push_back(Std.CloneElement(node.value));
            }
        }
    }

    public void CopyFrom(StdList<T> other)
    {
        if (!ReferenceEquals(this, other))
        {
            clear();
            for (Node node = other.head.next; node != other.head; node = node.next)
            {
                push_back(node.value);
            }
        }
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<T> IEnumerable<T>.GetEnumerator()
    {
        for (Node node = head.next; node != head; node = node.next)
        {
            yield return node.value;
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<T>)this).GetEnumerator();

    private T MakeDefault() => factory is null ? default! : factory();

    private Node Own(Iterator position)
    {
        Node node = position.node ?? throw new InvalidOperationException("a default list iterator");
        if (node.owner != this)
        {
            throw new InvalidOperationException(node.owner is null ?
                "use of an erased list element's iterator" : "an iterator of another list");
        }
        return node;
    }

    private static void Link(Node node, Node before)
    {
        node.next = before;
        node.previous = before.previous;
        before.previous.next = node;
        before.previous = node;
    }

    private void Unlink(Node node)
    {
        node.previous.next = node.next;
        node.next.previous = node.previous;
    }

    internal sealed class Node(StdList<T> owner, T value)
    {
        public StdList<T>? owner = owner;
        public T value = value;
        public Node next = null!;
        public Node previous = null!;
    }

    public readonly struct Iterator : IStdIterator<Iterator, T>, IEquatable<Iterator>
    {
        internal readonly Node node;

        internal Iterator(Node node)
        {
            this.node = node;
        }

        public ref T Value
        {
            get
            {
                Check();
                if (node.owner!.head == node)
                {
                    throw new InvalidOperationException("dereference of a list's end");
                }
                return ref node.value;
            }
        }

        private void Check()
        {
            if (node?.owner is null)
            {
                throw new InvalidOperationException("use of an erased list element's iterator");
            }
        }

        public static Iterator operator ++(Iterator it)
        {
            it.Check();
            return new Iterator(it.node.next);
        }

        public static Iterator operator --(Iterator it)
        {
            it.Check();
            return new Iterator(it.node.previous);
        }

        public static bool operator ==(Iterator left, Iterator right) => left.node == right.node;

        public static bool operator !=(Iterator left, Iterator right) => left.node != right.node;

        public bool Equals(Iterator other) => node == other.node;

        public override bool Equals(object? obj) => obj is Iterator other && Equals(other);

        public override int GetHashCode() => node?.GetHashCode() ?? 0;
    }

    public readonly struct ReverseIterator : IStdIterator<ReverseIterator, T>, IEquatable<ReverseIterator>
    {
        private readonly Node node;

        internal ReverseIterator(Node node)
        {
            this.node = node;
        }

        public ref T Value => ref new Iterator(node).Value;

        public Iterator @base()
        {
            Iterator it = new(node);
            return ++it;
        }

        public static ReverseIterator operator ++(ReverseIterator it)
        {
            Iterator current = new(it.node);
            return new((--current).node);
        }

        public static ReverseIterator operator --(ReverseIterator it)
        {
            Iterator current = new(it.node);
            return new((++current).node);
        }

        public static bool operator ==(ReverseIterator left, ReverseIterator right) => left.node == right.node;

        public static bool operator !=(ReverseIterator left, ReverseIterator right) => left.node != right.node;

        public bool Equals(ReverseIterator other) => node == other.node;

        public override bool Equals(object? obj) => obj is ReverseIterator other && Equals(other);

        public override int GetHashCode() => node?.GetHashCode() ?? 0;
    }

    public ref struct Enumerator
    {
        private readonly StdList<T> list;
        private readonly int modifications;
        private Node node;

        internal Enumerator(StdList<T> list)
        {
            this.list = list;
            modifications = list.modifications;
            node = list.head;
        }

        public readonly ref T Current => ref node.value;

        public bool MoveNext()
        {
#if DEBUG
            if (list.modifications != modifications)
            {
                throw new InvalidOperationException("a list changed during a range-for over it");
            }
#endif
            node = node.next;
            return node != list.head;
        }
    }
}
