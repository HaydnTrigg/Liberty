
namespace Liberty.Client;

public partial class GameLightList
{
    public int count;
    public GameLight? head;
    public GameLight? tail;
}

public partial class GameLightAnimation
{
    public GameLightAnimation()
    {
        arch = null;
        frames = null;
        count = 0;
        time = -1.0f;
        frame = -1;
        range = 0.0f;
    }

    public Light.AnimFrame[]? frames;
    public int count;
    public Light.AnimationArch? arch;
    public int frame;
    public float time;
    public float range;
}

public partial class GameLight : EngineLight
{

    public static GameLightList lights = new();

    public void place(in Transform t)
    {
        if (instance != -1)
        {
            offset = t;
        }
        else
        {
            set_transform(t);
        }
    }

    public new GameLight? next;
    public new GameLight? prev;
    public int refs;
    public GameLightAnimation anim = new();
    public int instance;
    public Transform offset = Transform.Identity;
    public Vector velocity;
}
