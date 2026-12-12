namespace Liberty.Game.Common;

public class Node<T>
{
    public Node()
    {
        Next = default;
    }

    public T? Next;
}
