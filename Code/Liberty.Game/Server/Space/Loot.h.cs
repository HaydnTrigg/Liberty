
namespace Liberty.Game.Server;

public partial class Loot : GameObject
{
    public Loot()
    {
        checkTimer = 0.0f;
        lifeLeft = 0.0f;
        decay = 0.0f;
    }

    public float checkTimer;
    public float lifeLeft;
    public float decay;
}
