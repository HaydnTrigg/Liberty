using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public interface IButtonMover
{
    ButtonMoverState ButtonMoverState { get; }

    ref List<IButtonMover.Move> Moves => ref ButtonMoverState.Moves;

    ref float Elapsed => ref ButtonMoverState.Elapsed;

    ref bool Moving => ref ButtonMoverState.Moving;

    ref float Duration => ref ButtonMoverState.Duration;

    public class Move
    {
        public Move(WindowControl? window, in Vector from, in Vector target)
        {
            this.From = from;
            this.Target = target;
            this.Window = window;
        }

        public Vector From;

        public Vector Target;

        public WindowControl? Window;
    }

    void MoveDone()
    {
    }

    void Add(WindowControl? window, in Vector from, in Vector target)
    {
        Moves.Add(new Move(window, from, target));
    }

    void Begin(float duration)
    {
        this.Duration = duration;
        Moving = true;
        Elapsed = 0.0f;
        Moves.Clear();
    }

    void UpdateMoves()
    {
        if (!Moving)
        {
            return;
        }

        Elapsed = (float)(Elapsed + FrameTiming.GetDelta());
        if (Elapsed >= Duration)
        {
            Elapsed = Duration;
            Moving = false;
        }

        float progress = Elapsed / Duration;
        foreach (Move move in Moves)
        {
            Vector offset = move.From + (move.Target - move.From) * progress;
            move.Window!.SetModelOffset(offset);
        }

        if (!Moving)
        {
            MoveDone();
        }
    }

    bool IsActive()
    {
        return Moving;
    }

    void Finish()
    {
        if (!Moving)
        {
            return;
        }

        Moving = false;
        foreach (Move move in Moves)
        {
            Vector offset = move.Target;
            move.Window!.SetModelOffset(offset);
        }
        MoveDone();
    }
}
