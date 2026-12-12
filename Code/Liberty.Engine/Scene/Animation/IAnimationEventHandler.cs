using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public interface IAnimationEventHandler
{
    void OnEvent(nint userData, ReadOnlySpan<AnimationEvent> events);

    void OnLoop(ChannelObject channel, ref Transform transform, nint userData);
}
