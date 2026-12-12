using System.Collections.Generic;

namespace Liberty.Game.Content.RandomMissions;

public class FactionEmpathy
{
    public FactionEmpathy()
    {
    }

    public List<EmpathyRate> Rates = new();

    public float[] Events = new float[4];
}
