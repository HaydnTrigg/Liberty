using System;

namespace Liberty.Client.Flight;

public class EffectLink
{
    public EffectLink()
    {
        Effect = null;
        Previous = null;
        Next = null;
    }

    public EffectLink? Next;
    public EffectLink? Previous;
    public Effect? Effect;
}
