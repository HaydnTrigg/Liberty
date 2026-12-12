namespace Liberty.Client.Flight;

public class EffectKindList
{
    public void Append(EffectLink? link)
    {
        if (link != null)
        {
            link.Previous = Tail;
            link.Next = null;
            if (Tail != null)
            {
                Tail.Next = link;
            }
            else
            {
                Head = link;
            }
            Tail = link;
        }
    }

    public void Remove(EffectLink? link)
    {
        if (link != null)
        {
            if (link.Next == null)
            {
                Tail = link.Previous;
                if (Tail != null)
                {
                    Tail.Next = null;
                }
                else
                {
                    Head = null;
                }
            }
            else if (link.Previous == null)
            {
                Head = link.Next;
                if (Head != null)
                {
                    Head.Previous = null;
                }
            }
            else
            {
                link.Next.Previous = link.Previous;
                link.Previous.Next = link.Next;
            }
            link.Next = null;
            link.Previous = null;
        }
    }

    public EffectLink? Tail;
    public EffectLink? Head;
}
