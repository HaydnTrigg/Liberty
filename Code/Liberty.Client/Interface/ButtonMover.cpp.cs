
namespace Liberty.Client;
using static Liberty.Client.ButtonMover_cpp;

public partial class ButtonMover_State
{
    public ButtonMover_State()
    {
        moving = false;
    }
}

public partial interface ButtonMover
{
    void Add(WinControl? window, in Vector from, in Vector to)
    {
        moves.push_back(new Move(window, from, to));
    }

    void Begin(float duration)
    {
        this.duration = duration;
        moving = true;
        elapsed = 0.0f;
        moves.clear();
    }

    void Update()
    {
        if (!moving)
        {
            return;
        }

        elapsed = (float)(elapsed + Timing_GetDelta());
        if (elapsed >= duration)
        {
            elapsed = duration;
            moving = false;
        }

        float t = elapsed / duration;
        foreach (Move move in moves)
        {
            Vector offset = move.from + (move.to - move.from) * t;
            if (!ApplyMove(move.window, offset))
            {
                move.window!.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
            }
        }

        if (!moving)
        {
            MoveDone();
        }
    }

    bool IsActive()
    {
        return moving;
    }

    void Finish()
    {
        if (!moving)
        {
            return;
        }

        moving = false;
        foreach (Move move in moves)
        {
            Vector offset = move.to;
            if (!ApplyMove(move.window, offset))
            {
                move.window!.handle_message(WIN_SET_OFFSET, MsgArg.Of(offset), 0);
            }
        }
        MoveDone();
    }
}

public partial class ButtonScaler_State
{
    public ButtonScaler_State()
    {
        scaling = false;
    }
}

public partial interface ButtonScaler
{
    void Add(WinControl? window, float from, float to)
    {
        scales.push_back(new Scale(window, from, to));
    }

    void Begin(float duration)
    {
        this.duration = duration;
        scaling = true;
        elapsed = 0.0f;
        scales.clear();
    }

    void Update()
    {
        if (!scaling)
        {
            return;
        }

        elapsed = (float)(elapsed + Timing_GetDelta());
        if (elapsed >= duration)
        {
            elapsed = duration;
            scaling = false;
        }

        float t = 1.0f - (global::System.MathF.Cos(elapsed / duration * MathConstants.Pi) + 1.0f) * 0.5f;
        foreach (Scale scale in scales)
        {
            float value = scale.from + (scale.to - scale.from) * t;
            if (scale.window != null && !ApplyScale(scale.window, value))
            {
                int instance = scale.window.@object.instance;
                Transform transform = Transform.Identity;
                transform.Translation = DALib.Engine.GetTransform(instance).Translation;
                transform.Orientation.Scale(value);
                DALib.Engine.SetTransform(instance, transform);
                DALib.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
            }
        }

        if (!scaling)
        {
            ScaleDone();
        }
    }

    bool IsActive()
    {
        return scaling;
    }
}

internal static partial class ButtonMover_cpp
{
}
