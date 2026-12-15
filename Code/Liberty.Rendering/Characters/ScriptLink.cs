using System.Diagnostics.CodeAnalysis;
using Liberty.Engine.Scene.Animation;

namespace Liberty.Rendering.Characters;

public sealed class ScriptLink
{
    [MemberNotNullWhen(true, nameof(Aim))]
    internal bool IsAim => Aim != null;

    internal int Instance { get; set; } = -1;

    internal IKScriptLink? Aim { get; init; }

    internal void Release(AnimationComponent animation)
    {
        if (Aim != null)
        {
            Aim.Release();
        }
        else
        {
            animation.ReleaseScriptInstance(Instance);
            Instance = -1;
        }
    }
}
