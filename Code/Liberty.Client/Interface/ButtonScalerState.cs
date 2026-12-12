using System.Collections.Generic;

namespace Liberty.Client.Interface;

public class ButtonScalerState
{
    public List<IButtonScaler.Scale> Scales = [];

    public float Elapsed;

    public bool Scaling;

    public float Duration;

    public ButtonScalerState()
    {
        Scaling = false;
    }
}
