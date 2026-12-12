using System;

namespace Liberty.Engine.Scene.Animation;

public interface IVirtualChannel
{
    int Update(Span<float> destination, ChannelObject channel, in Target target, float time);
}
