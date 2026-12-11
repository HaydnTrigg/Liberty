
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
        moves.Add(new Move(window, from, to));
    }

    void Begin(float duration)
    {
        this.duration = duration;
        moving = true;
        elapsed = 0.0f;
        moves.Clear();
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
            move.window!.set_model_offset(offset);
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
            move.window!.set_model_offset(offset);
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
        scales.Add(new Scale(window, from, to));
    }

    void Begin(float duration)
    {
        this.duration = duration;
        scaling = true;
        elapsed = 0.0f;
        scales.Clear();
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
            if (scale.window != null)
            {
                int instance = scale.window.@object.instance;
                Transform transform = Transform.Identity;
                transform.Translation = EngineHost.Engine.GetTransform(instance).Translation;
                transform.Orientation.Scale(value);
                EngineHost.Engine.SetTransform(instance, transform);
                EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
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
