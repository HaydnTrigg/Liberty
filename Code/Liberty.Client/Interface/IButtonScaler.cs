using System.Collections.Generic;
using Liberty.Client.Common;

namespace Liberty.Client.Interface;

public interface IButtonScaler
{
    ButtonScalerState ButtonScalerState { get; }

    ref List<IButtonScaler.Scale> Scales => ref ButtonScalerState.Scales;

    ref float Elapsed => ref ButtonScalerState.Elapsed;

    ref bool Scaling => ref ButtonScalerState.Scaling;

    ref float Duration => ref ButtonScalerState.Duration;

    public class Scale
    {
        public Scale(WindowControl? window, float from, float target)
        {
            this.From = from;
            this.Target = target;
            this.Window = window;
        }

        public float From;

        public float Target;

        public WindowControl? Window;
    }

    void ScaleDone()
    {
    }

    void Add(WindowControl? window, float from, float target)
    {
        Scales.Add(new Scale(window, from, target));
    }

    void Begin(float duration)
    {
        this.Duration = duration;
        Scaling = true;
        Elapsed = 0.0f;
        Scales.Clear();
    }

    void UpdateScales()
    {
        if (!Scaling)
        {
            return;
        }

        Elapsed = (float)(Elapsed + FrameTiming.GetDelta());
        if (Elapsed >= Duration)
        {
            Elapsed = Duration;
            Scaling = false;
        }

        float progress = 1.0f - (global::System.MathF.Cos(Elapsed / Duration * MathConstants.Pi) + 1.0f) * 0.5f;
        foreach (Scale scale in Scales)
        {
            float value = scale.From + (scale.Target - scale.From) * progress;
            if (scale.Window != null)
            {
                int instance = scale.Window.Object.Instance;
                Transform instanceTransform = Transform.Identity;
                instanceTransform.Translation = EngineHost.Engine.GetTransform(instance).Translation;
                instanceTransform.Orientation.Scale(value);
                EngineHost.Engine.SetTransform(instance, instanceTransform);
                EngineHost.Engine.UpdateInstance(instance, global::Liberty.Engine.Scene.EngineFlags.None, 0);
            }
        }

        if (!Scaling)
        {
            ScaleDone();
        }
    }

    bool IsActive()
    {
        return Scaling;
    }
}
