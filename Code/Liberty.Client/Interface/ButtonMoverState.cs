using System.Collections.Generic;

namespace Liberty.Client.Interface;

public class ButtonMoverState
{
    public List<IButtonMover.Move> Moves = [];

    public float Elapsed;

    public bool Moving;

    public float Duration;

    public ButtonMoverState()
    {
        Moving = false;
    }
}
