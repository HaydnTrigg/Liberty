using System;

namespace Liberty.Game.Common;

public class MetaNode<T>
{
    public MetaNode<T>? Next;
    public MetaNode<T>? Previous;
    public T? Data;

    public T RequiredData => Data ?? throw new InvalidOperationException("The list node holds no item.");

    public MetaNode<T> RequiredPrevious => Previous ?? throw new InvalidOperationException("The node is the first of its list.");

    public MetaNode<T> RequiredNext => Next ?? throw new InvalidOperationException("The node is the last of its list.");
}
