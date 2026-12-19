using System;
using System.Numerics;
using Liberty.Platform;

namespace Liberty.Graphics;

public sealed class PipelineLight : IDisposable
{
    internal static readonly PipelineLight None = new(null);

    private readonly RenderPipeline? _pipeline;
    private Light _values = Unset;
    private bool _enabled;

    internal PipelineLight(RenderPipeline? pipeline) => _pipeline = pipeline;

    private static Light Unset => new() { Type = LightType.Directional, Diffuse = new Vector4(1, 1, 1, 0), Direction = Vector3.UnitZ };

    internal int Index { get; set; } = -1;

    public bool IsLive => Index >= 0;

    public Light Values
    {
        get => _values;
        set
        {
            if (_pipeline?.TrackLight(this) == true)
            {
                _values = value.Type == LightType.Spot && value.Theta >= value.Phi ? value with { Theta = 0, Falloff = 0 } : value;
                _pipeline.LightsChanged();
            }
        }
    }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_pipeline?.TrackLight(this) == true && _enabled != value)
            {
                _enabled = value;
                _pipeline.LightsChanged();
            }
        }
    }

    internal void SwitchOff() => _enabled = false;

    internal void Forget()
    {
        Index = -1;
        _enabled = false;
        _values = Unset;
    }

    public void Dispose() => _pipeline?.DestroyLight(this);
}
