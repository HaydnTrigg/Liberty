
namespace Liberty.Game.Common;

public static partial class Reputation
{
    public partial struct Relation
    {
        public uint group;
        public float feelings;
    }

    public abstract partial class RepGroupCB
    {
        public abstract bool process(uint group);
    }
    public const float MIN_REPUTATION = -1.0f;
    public const float MAX_REPUTATION = 1.0f;
    public const float NEUTRAL_REPUTATION = 0.0f;
    public const float HOSTILE_REPUTATION = -0.6f;
    public const float FRIENDLY_REPUTATION = 0.6f;
}
