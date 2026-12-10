
namespace Liberty.Game.Common;

public partial class Node<T>
{
    public Node()
    {
        next = default;
    }

    public T? next;
}

public abstract partial class IAction : Node<IAction>
{
    public abstract bool update(float delta);

    public IAction()
    {
    }

}
