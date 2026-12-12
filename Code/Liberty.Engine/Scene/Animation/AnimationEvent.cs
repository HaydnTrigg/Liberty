namespace Liberty.Engine.Scene.Animation;

public readonly record struct AnimationEvent(float Time, ChannelArchetype Channel, int DataOffset)
{
    public uint EventType => Channel.ReadEventType(DataOffset);
}
