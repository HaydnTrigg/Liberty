using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Liberty.Game.Runtime;

[DebuggerDisplay("size = {size()}")]
public abstract class StdTree<TKey, TElement> : IEnumerable<TElement>
{
    private readonly Node nil;
    private Node root;
    private readonly bool multi;
    private int number;
    private int modifications;

    private protected StdTree(IComparer<TKey>? order, bool multi)
    {
        Order = order ?? StdLess<TKey>.Default;
        this.multi = multi;
        nil = new Node(this, default!) { red = false };
        nil.left = nil.right = nil.parent = nil;
        root = nil;
    }

    public IComparer<TKey> Order { get; }

    private protected abstract TKey KeyOf(in TElement element);

    public int size() => number;

    public bool empty() => number == 0;

    public Iterator begin() => new(root == nil ? nil : Minimum(root));

    public Iterator end() => new(nil);

    public ReverseIterator rbegin() => new(root == nil ? nil : Maximum(root));

    public ReverseIterator rend() => new(nil);

    public Iterator lower_bound(TKey key) => new(LowerBound(key));

    public Iterator upper_bound(TKey key) => new(UpperBound(key));

    public StdPair<Iterator, Iterator> equal_range(TKey key) => new(lower_bound(key), upper_bound(key));

    public Iterator find(TKey key)
    {
        Node node = LowerBound(key);
        return node == nil || Less(key, KeyOf(node.value)) ? end() : new Iterator(node);
    }

    public int count(TKey key) => Std.distance(lower_bound(key), upper_bound(key));

    public bool contains(TKey key) => find(key) != end();

    public Iterator erase(Iterator position)
    {
        Node node = Own(position);
        if (node == nil)
        {
            throw new InvalidOperationException("erase of a tree's end");
        }
        Node next = Successor(node);
        Delete(node);
        node.owner = null;
        number--;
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

    public int erase(TKey key)
    {
        Iterator first = lower_bound(key);
        Iterator last = upper_bound(key);
        int removed = Std.distance(first, last);
        erase(first, last);
        return removed;
    }

    public void clear()
    {
        for (Iterator it = begin(); it != end();)
        {
            Node node = it.node;
            ++it;
            node.owner = null;
        }
        root = nil;
        number = 0;
        modifications++;
    }

    public Enumerator GetEnumerator() => new(this);

    IEnumerator<TElement> IEnumerable<TElement>.GetEnumerator()
    {
        for (Iterator it = begin(); it != end(); ++it)
        {
            yield return it.node.value;
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => ((IEnumerable<TElement>)this).GetEnumerator();

    private protected StdPair<Iterator, bool> InsertElement(TElement element)
    {
        TKey key = KeyOf(element);
        if (multi)
        {
            return new(InsertBefore(UpperBound(key), element), true);
        }
        Node position = LowerBound(key);
        if (position != nil && !Less(key, KeyOf(position.value)))
        {
            return new(new Iterator(position), false);
        }
        return new(InsertBefore(position, element), true);
    }

    private protected Iterator InsertElement(Iterator hint, TElement element)
    {
        if (!multi)
        {
            return InsertElement(element).first;
        }
        Node node = Own(hint);
        TKey key = KeyOf(element);
        Node position;
        if (node == nil)
        {
            position = root == nil || !Less(key, KeyOf(Maximum(root).value)) ? nil : UpperBound(key);
        }
        else if (node == Minimum(root))
        {
            position = !Less(KeyOf(node.value), key) ? node : LowerBound(key);
        }
        else if (!Less(KeyOf(node.value), key))
        {
            position = !Less(key, KeyOf(Predecessor(node).value)) ? node : UpperBound(key);
        }
        else
        {
            position = LowerBound(key);
        }
        return InsertBefore(position, element);
    }

    private protected void CopyInto(StdTree<TKey, TElement> copy)
    {
        for (Iterator it = begin(); it != end(); ++it)
        {
            copy.InsertBefore(copy.nil, it.node.value);
        }
    }

    private bool Less(TKey left, TKey right) => Order.Compare(left, right) < 0;

    private Node LowerBound(TKey key)
    {
        Node result = nil;
        for (Node node = root; node != nil;)
        {
            if (Less(KeyOf(node.value), key))
            {
                node = node.right;
            }
            else
            {
                result = node;
                node = node.left;
            }
        }
        return result;
    }

    private Node UpperBound(TKey key)
    {
        Node result = nil;
        for (Node node = root; node != nil;)
        {
            if (Less(key, KeyOf(node.value)))
            {
                result = node;
                node = node.left;
            }
            else
            {
                node = node.right;
            }
        }
        return result;
    }

    private Iterator InsertBefore(Node position, TElement element)
    {
        Node node = new(this, element) { left = nil, right = nil, red = true };
        if (root == nil)
        {
            node.parent = nil;
            root = node;
        }
        else if (position == nil)
        {
            Node last = Maximum(root);
            last.right = node;
            node.parent = last;
        }
        else if (position.left == nil)
        {
            position.left = node;
            node.parent = position;
        }
        else
        {
            Node before = Maximum(position.left);
            before.right = node;
            node.parent = before;
        }
        InsertFixup(node);
        number++;
        modifications++;
        return new Iterator(node);
    }

    private Node Own(Iterator position)
    {
        Node node = position.node ?? throw new InvalidOperationException("a default tree iterator");
        if (node.owner != this)
        {
            throw new InvalidOperationException(node.owner is null ?
                "use of an erased tree element's iterator" : "an iterator of another container");
        }
        return node;
    }

    private Node Minimum(Node node)
    {
        while (node.left != nil)
        {
            node = node.left;
        }
        return node;
    }

    private Node Maximum(Node node)
    {
        while (node.right != nil)
        {
            node = node.right;
        }
        return node;
    }

    private Node Successor(Node node)
    {
        if (node == nil)
        {
            throw new InvalidOperationException("increment of a tree's end");
        }
        if (node.right != nil)
        {
            return Minimum(node.right);
        }
        Node parent = node.parent;
        while (parent != nil && node == parent.right)
        {
            node = parent;
            parent = parent.parent;
        }
        return parent;
    }

    private Node Predecessor(Node node)
    {
        if (node == nil)
        {
            return root == nil ? throw new InvalidOperationException("decrement of an empty tree's end") : Maximum(root);
        }
        if (node.left != nil)
        {
            return Maximum(node.left);
        }
        Node parent = node.parent;
        while (parent != nil && node == parent.left)
        {
            node = parent;
            parent = parent.parent;
        }
        return parent == nil ? throw new InvalidOperationException("decrement of a tree's begin") : parent;
    }

    private void RotateLeft(Node node)
    {
        Node child = node.right;
        node.right = child.left;
        if (child.left != nil)
        {
            child.left.parent = node;
        }
        child.parent = node.parent;
        if (node.parent == nil)
        {
            root = child;
        }
        else if (node == node.parent.left)
        {
            node.parent.left = child;
        }
        else
        {
            node.parent.right = child;
        }
        child.left = node;
        node.parent = child;
    }

    private void RotateRight(Node node)
    {
        Node child = node.left;
        node.left = child.right;
        if (child.right != nil)
        {
            child.right.parent = node;
        }
        child.parent = node.parent;
        if (node.parent == nil)
        {
            root = child;
        }
        else if (node == node.parent.right)
        {
            node.parent.right = child;
        }
        else
        {
            node.parent.left = child;
        }
        child.right = node;
        node.parent = child;
    }

    private void InsertFixup(Node node)
    {
        while (node.parent.red)
        {
            Node parent = node.parent;
            Node grandparent = parent.parent;
            if (parent == grandparent.left)
            {
                Node uncle = grandparent.right;
                if (uncle.red)
                {
                    parent.red = false;
                    uncle.red = false;
                    grandparent.red = true;
                    node = grandparent;
                }
                else
                {
                    if (node == parent.right)
                    {
                        node = parent;
                        RotateLeft(node);
                    }
                    node.parent.red = false;
                    node.parent.parent.red = true;
                    RotateRight(node.parent.parent);
                }
            }
            else
            {
                Node uncle = grandparent.left;
                if (uncle.red)
                {
                    parent.red = false;
                    uncle.red = false;
                    grandparent.red = true;
                    node = grandparent;
                }
                else
                {
                    if (node == parent.left)
                    {
                        node = parent;
                        RotateRight(node);
                    }
                    node.parent.red = false;
                    node.parent.parent.red = true;
                    RotateLeft(node.parent.parent);
                }
            }
        }
        root.red = false;
    }

    private void Transplant(Node node, Node replacement)
    {
        if (node.parent == nil)
        {
            root = replacement;
        }
        else if (node == node.parent.left)
        {
            node.parent.left = replacement;
        }
        else
        {
            node.parent.right = replacement;
        }
        replacement.parent = node.parent;
    }

    private void Delete(Node node)
    {
        Node moved = node;
        bool movedRed = moved.red;
        Node fix;
        if (node.left == nil)
        {
            fix = node.right;
            Transplant(node, node.right);
        }
        else if (node.right == nil)
        {
            fix = node.left;
            Transplant(node, node.left);
        }
        else
        {
            moved = Minimum(node.right);
            movedRed = moved.red;
            fix = moved.right;
            if (moved.parent == node)
            {
                fix.parent = moved;
            }
            else
            {
                Transplant(moved, moved.right);
                moved.right = node.right;
                moved.right.parent = moved;
            }
            Transplant(node, moved);
            moved.left = node.left;
            moved.left.parent = moved;
            moved.red = node.red;
        }
        if (!movedRed)
        {
            DeleteFixup(fix);
        }
        nil.parent = nil;
        nil.left = nil;
        nil.right = nil;
    }

    private void DeleteFixup(Node node)
    {
        while (node != root && !node.red)
        {
            if (node == node.parent.left)
            {
                Node sibling = node.parent.right;
                if (sibling.red)
                {
                    sibling.red = false;
                    node.parent.red = true;
                    RotateLeft(node.parent);
                    sibling = node.parent.right;
                }
                if (!sibling.left.red && !sibling.right.red)
                {
                    sibling.red = true;
                    node = node.parent;
                }
                else
                {
                    if (!sibling.right.red)
                    {
                        sibling.left.red = false;
                        sibling.red = true;
                        RotateRight(sibling);
                        sibling = node.parent.right;
                    }
                    sibling.red = node.parent.red;
                    node.parent.red = false;
                    sibling.right.red = false;
                    RotateLeft(node.parent);
                    node = root;
                }
            }
            else
            {
                Node sibling = node.parent.left;
                if (sibling.red)
                {
                    sibling.red = false;
                    node.parent.red = true;
                    RotateRight(node.parent);
                    sibling = node.parent.left;
                }
                if (!sibling.right.red && !sibling.left.red)
                {
                    sibling.red = true;
                    node = node.parent;
                }
                else
                {
                    if (!sibling.left.red)
                    {
                        sibling.right.red = false;
                        sibling.red = true;
                        RotateLeft(sibling);
                        sibling = node.parent.left;
                    }
                    sibling.red = node.parent.red;
                    node.parent.red = false;
                    sibling.left.red = false;
                    RotateRight(node.parent);
                    node = root;
                }
            }
        }
        node.red = false;
    }

    internal sealed class Node(StdTree<TKey, TElement> owner, TElement value)
    {
        public StdTree<TKey, TElement>? owner = owner;
        public TElement value = value;
        public Node left = null!;
        public Node right = null!;
        public Node parent = null!;
        public bool red;
    }

    public readonly struct Iterator : IStdIterator<Iterator, TElement>, IEquatable<Iterator>
    {
        internal readonly Node node;

        internal Iterator(Node node)
        {
            this.node = node;
        }

        public ref TElement Value
        {
            get
            {
                StdTree<TKey, TElement> tree = Tree();
                if (node == tree.nil)
                {
                    throw new InvalidOperationException("dereference of a tree's end");
                }
                return ref node.value;
            }
        }

        private StdTree<TKey, TElement> Tree() =>
            node?.owner ?? throw new InvalidOperationException("use of an erased tree element's iterator");

        public static Iterator operator ++(Iterator it) => new(it.Tree().Successor(it.node));

        public static Iterator operator --(Iterator it) => new(it.Tree().Predecessor(it.node));

        public static bool operator ==(Iterator left, Iterator right) => left.node == right.node;

        public static bool operator !=(Iterator left, Iterator right) => left.node != right.node;

        public bool Equals(Iterator other) => node == other.node;

        public override bool Equals(object? obj) => obj is Iterator other && Equals(other);

        public override int GetHashCode() => node?.GetHashCode() ?? 0;
    }

    public readonly struct ReverseIterator : IStdIterator<ReverseIterator, TElement>, IEquatable<ReverseIterator>
    {
        private readonly Node node;

        internal ReverseIterator(Node node)
        {
            this.node = node;
        }

        public ref TElement Value => ref new Iterator(node).Value;

        public Iterator @base()
        {
            Iterator it = new(node);
            return ++it;
        }

        public static ReverseIterator operator ++(ReverseIterator it)
        {
            Iterator current = new(it.node);
            return new(current == it.node.owner!.begin() ? it.node.owner.nil : (--current).node);
        }

        public static ReverseIterator operator --(ReverseIterator it)
        {
            StdTree<TKey, TElement> tree = it.node.owner!;
            Iterator current = new(it.node);
            return new(it.node == tree.nil ? tree.Minimum(tree.root) : (++current).node);
        }

        public static bool operator ==(ReverseIterator left, ReverseIterator right) => left.node == right.node;

        public static bool operator !=(ReverseIterator left, ReverseIterator right) => left.node != right.node;

        public bool Equals(ReverseIterator other) => node == other.node;

        public override bool Equals(object? obj) => obj is ReverseIterator other && Equals(other);

        public override int GetHashCode() => node?.GetHashCode() ?? 0;
    }

    public ref struct Enumerator
    {
        private readonly StdTree<TKey, TElement> tree;
        private readonly int modifications;
        private Node node;
        private bool started;

        internal Enumerator(StdTree<TKey, TElement> tree)
        {
            this.tree = tree;
            modifications = tree.modifications;
            node = tree.nil;
            started = false;
        }

        public readonly ref TElement Current => ref node.value;

        public bool MoveNext()
        {
#if DEBUG
            if (tree.modifications != modifications)
            {
                throw new InvalidOperationException("a container changed during a range-for over it");
            }
#endif
            node = started ? tree.Successor(node) : tree.begin().node;
            started = true;
            return node != tree.nil;
        }
    }
}
