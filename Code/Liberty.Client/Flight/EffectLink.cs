using System;

namespace Liberty.Client.Flight;

public class EffectLink
{
    public EffectLink? Next;
    public EffectLink? Previous;
    public Effect? Effect;
}
