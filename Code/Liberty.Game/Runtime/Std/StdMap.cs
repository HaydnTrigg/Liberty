using System;
using System.Collections.Generic;

namespace Liberty.Game.Runtime;

public class StdMap<TKey, TValue> : StdTree<TKey, StdPair<TKey, TValue>>
{
    private readonly Func<TValue>? factory;

    public StdMap(IComparer<TKey>? order = null, Func<TValue>? factory = null) : base(order, multi: false)
    {
        this.factory = factory;
    }

    public StdMap(Func<TValue> factory) : this(null, factory)
    {
    }

    public ref TValue this[TKey key]
    {
        get
        {
            Iterator it = lower_bound(key);
            if (it == end() || Order.Compare(key, it.Value.first) < 0)
            {
                it = InsertElement(new StdPair<TKey, TValue>(key, factory is null ? default! : factory())).first;
            }
            return ref it.Value.second;
        }
    }

    public StdPair<Iterator, bool> insert(StdPair<TKey, TValue> pair) => InsertElement(pair);

    public Iterator insert(Iterator hint, StdPair<TKey, TValue> pair) => InsertElement(hint, pair);

    public StdPair<Iterator, bool> emplace(TKey key, TValue value) => InsertElement(new(key, value));

    public StdPair<Iterator, bool> try_emplace(TKey key, TValue value) => InsertElement(new(key, value));

    public StdPair<Iterator, bool> try_emplace(TKey key)
    {
        Iterator it = find(key);
        return it != end() ? new(it, false) : InsertElement(new(key, factory is null ? default! : factory()));
    }

    public StdMap<TKey, TValue> CloneDeep()
    {
        StdMap<TKey, TValue> copy = new(Order, factory);
        foreach (StdPair<TKey, TValue> pair in this)
        {
            copy.insert(copy.end(), new StdPair<TKey, TValue>(pair.first, Std.CloneElement(pair.second)));
        }
        return copy;
    }

    public void CopyFrom(StdMap<TKey, TValue> other)
    {
        if (!ReferenceEquals(this, other))
        {
            clear();
            other.CopyInto(this);
        }
    }

    private protected override TKey KeyOf(in StdPair<TKey, TValue> element) => element.first;
}

public class StdMultiMap<TKey, TValue> : StdTree<TKey, StdPair<TKey, TValue>>
{
    public StdMultiMap(IComparer<TKey>? order = null) : base(order, multi: true)
    {
    }

    public Iterator insert(StdPair<TKey, TValue> pair) => InsertElement(pair).first;

    public Iterator insert(Iterator hint, StdPair<TKey, TValue> pair) => InsertElement(hint, pair);

    private protected override TKey KeyOf(in StdPair<TKey, TValue> element) => element.first;
}

public class StdSet<T> : StdTree<T, T>
{
    public StdSet(IComparer<T>? order = null) : base(order, multi: false)
    {
    }

    public StdPair<Iterator, bool> insert(T value) => InsertElement(value);

    public Iterator insert(Iterator hint, T value) => InsertElement(hint, value);

    public void CopyFrom(StdSet<T> other)
    {
        if (!ReferenceEquals(this, other))
        {
            clear();
            other.CopyInto(this);
        }
    }

    private protected override T KeyOf(in T element) => element;
}

public class StdMultiSet<T> : StdTree<T, T>
{
    public StdMultiSet(IComparer<T>? order = null) : base(order, multi: true)
    {
    }

    public Iterator insert(T value) => InsertElement(value).first;

    public Iterator insert(Iterator hint, T value) => InsertElement(hint, value);

    private protected override T KeyOf(in T element) => element;
}
