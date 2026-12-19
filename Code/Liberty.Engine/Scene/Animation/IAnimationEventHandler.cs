using Liberty.Engine.Mathematics;

namespace Liberty.Engine.Scene.Animation;

public interface IAnimationEventHandler
{
    void OnLoop(ChannelObject channel, ref Transform transform);
}
