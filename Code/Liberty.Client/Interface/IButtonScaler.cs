using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Engine.Scene;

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

    void Add(WindowControl? window, float from, float target) => Scales.Add(new Scale(window, from, target));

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

        float progress = 1.0f - (MathF.Cos(Elapsed / Duration * MathConstants.Pi) + 1.0f) * 0.5f;
        foreach (Scale scale in Scales)
        {
            float value = scale.From + (scale.Target - scale.From) * progress;
            if (scale.Window != null)
            {
                EngineInstance? instance = scale.Window.Object.Instance;
                Transform instanceTransform = Transform.Identity;
                instanceTransform.Translation = (instance?.Transform ?? Transform.Identity).Translation;
                instanceTransform.Orientation.Scale(value);
                instance?.Transform = instanceTransform;
                instance?.UpdateJoints();
            }
        }

        if (!Scaling)
        {
            ScaleDone();
        }
    }

    bool IsActive() => Scaling;
}
