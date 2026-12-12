using System;
using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

internal sealed class ChannelNode(ChannelObject channel) : MotionNode(MotionNodeType.Channel)
{
    public ChannelObject Channel { get; } = channel;

    public override int Update(float seconds) => Channel.Update(seconds);

    public override void Evaluate(Span<float> destination, MotionStack stack) => Channel.GetLastResult(destination);

    public override Vector GetTranslation(float interval) => Channel.GetTranslation(interval);
}
