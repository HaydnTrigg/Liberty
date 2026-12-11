
using System.Collections.Generic;

namespace Liberty.Client;

public partial interface ButtonMover
{
    ButtonMover_State ButtonMover_state { get; }

    ref List<ButtonMover.Move> moves => ref ButtonMover_state.moves;

    ref float elapsed => ref ButtonMover_state.elapsed;

    ref bool moving => ref ButtonMover_state.moving;

    ref float duration => ref ButtonMover_state.duration;

    public partial class Move
    {
        public Move(WinControl? window, in Vector from, in Vector to)
        {
            this.from = from;
            this.to = to;
            this.window = window;
        }

        public Vector from;
        public Vector to;
        public WinControl? window;
    }

    void MoveDone()
    {
    }
}

public partial class ButtonMover_State
{
    public List<ButtonMover.Move> moves = [];
    public float elapsed;
    public bool moving;
    public float duration;
}

public partial interface ButtonScaler
{
    ButtonScaler_State ButtonScaler_state { get; }

    ref List<ButtonScaler.Scale> scales => ref ButtonScaler_state.scales;

    ref float elapsed => ref ButtonScaler_state.elapsed;

    ref bool scaling => ref ButtonScaler_state.scaling;

    ref float duration => ref ButtonScaler_state.duration;

    public partial class Scale
    {
        public Scale(WinControl? window, float from, float to)
        {
            this.from = from;
            this.to = to;
            this.window = window;
        }

        public float from;
        public float to;
        public WinControl? window;
    }

    void ScaleDone()
    {
    }
}

public partial class ButtonScaler_State
{
    public List<ButtonScaler.Scale> scales = [];
    public float elapsed;
    public bool scaling;
    public float duration;
}
