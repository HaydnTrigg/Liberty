using System.Diagnostics.CodeAnalysis;

namespace Liberty.Client.Flight;

public class GameLightList
{
    public GameLight? Head;
    public GameLight? Tail;

    public GameLightList()
    {
        Head = null;
        Tail = null;
    }

    public void Add(GameLight light)
    {
        light.Previous = Tail;
        if (Tail != null)
        {
            Tail.Next = light;
        }
        else
        {
            Head = light;
        }
        Tail = light;
        light.Next = null;
    }

    public void Remove(GameLight light)
    {
        if (light.Previous == null)
        {
            Head = light.Next;
            if (Head != null)
            {
                Head.Previous = null;
            }
            else
            {
                Tail = null;
            }
        }
        else if (light.Next == null)
        {
            Tail = light.Previous;
            if (Tail != null)
            {
                Tail.Next = null;
            }
        }
        else
        {
            light.Previous.Next = light.Next;
            light.Next.Previous = light.Previous;
        }
        light.Next = null;
        light.Previous = null;
    }

    public bool Traverse([NotNullWhen(true)] ref GameLight? light)
    {
        light = light != null ? light.Next : Head;
        return light != null;
    }
}
