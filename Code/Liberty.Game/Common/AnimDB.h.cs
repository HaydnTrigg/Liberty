
namespace Liberty.Game.Common;

public static partial class AnimDB
{
    public abstract partial class VChannel
    {
        public abstract void Update(float delta);

        public abstract int GetInstance();
    }
}
