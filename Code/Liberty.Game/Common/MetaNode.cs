namespace Liberty.Game.Common;

public class MetaNode<T>
{
    public MetaNode<T>? Next;
    public MetaNode<T>? Previous;
    public T? Data;
}
