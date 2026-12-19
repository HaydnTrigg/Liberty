using System;
using System.Numerics;

namespace Liberty.Rendering.Materials;

public sealed class MaterialAnimationInstance(MaterialAnimation library, MaterialAnimationData animation) : IDisposable
{
    private float _time;
    private int _frame;

    internal void Update(float seconds)
    {
        if (seconds <= 0.0f || animation.Deltas.Length == 0)
        {
            return;
        }
        _time += seconds;
        while (_time > animation.Deltas[_frame].Duration)
        {
            _time -= animation.Deltas[_frame].Duration;
            if (++_frame >= animation.Deltas.Length)
            {
                _frame = 0;
            }
        }
    }

    public bool TryGetTransform(out Matrix4x4 transform)
    {
        transform = Matrix4x4.Identity;
        if (animation.Deltas.Length == 0)
        {
            return false;
        }
        MaterialAnimationKey key = _frame != 0 ? animation.Keys[_frame - 1] : default;
        MaterialAnimationDelta delta = animation.Deltas[_frame];
        transform.M11 = delta.UScale * _time + key.UScale + 1.0f;
        transform.M22 = delta.VScale * _time + key.VScale + 1.0f;
        transform.M31 = delta.UOffset * _time + key.UOffset;
        transform.M32 = delta.VOffset * _time + key.VOffset;
        return true;
    }

    public void Dispose() => library.Remove(this);
}
