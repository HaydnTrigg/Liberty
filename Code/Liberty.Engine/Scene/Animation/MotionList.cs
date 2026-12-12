namespace Liberty.Engine.Scene.Animation;

internal sealed class MotionList
{
    public MotionNode? First { get; private set; }

    public MotionNode? Last { get; private set; }

    public int Count { get; private set; }

    public MotionNode? NextOf(MotionNode? node) => node == null ? First : node.Next;

    public void Link(MotionNode node, MotionNode? next = null)
    {
        MotionNode? previous;
        if (next == null)
        {
            previous = Last;
            Last = node;
        }
        else
        {
            previous = next.Previous;
            next.Previous = node;
        }

        if (previous == null)
        {
            First = node;
        }
        else
        {
            previous.Next = node;
        }

        node.Next = next;
        node.Previous = previous;
        Count++;
    }

    public void Unlink(MotionNode node)
    {
        if (node.Previous == null)
        {
            First = node.Next;
        }
        else
        {
            node.Previous.Next = node.Next;
        }

        if (node.Next == null)
        {
            Last = node.Previous;
        }
        else
        {
            node.Next.Previous = node.Previous;
        }
        Count--;
    }

    public void Free(MotionNode node) => Unlink(node);

    public void Free()
    {
        MotionNode? node = First;
        while (Count != 0)
        {
            MotionNode? next = node!.Next;
            Free(node);
            node = next;
        }
    }

    public void RemoveTransition(MotionNode node, bool removeDestination)
    {
        MotionNode? destination = node.Previous;
        MotionNode? source = destination?.Previous;

        if (source != null)
        {
            if (source.Type == MotionNodeType.Transition)
            {
                RemoveTransition(source, true);
            }
            else
            {
                (source as ChannelNode)?.Channel.Finish();
                Free(source);
            }
        }

        if (destination != null && removeDestination)
        {
            (destination as ChannelNode)?.Channel.Finish();
            Free(destination);
        }

        Free(node);
    }
}
