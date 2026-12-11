global using static Liberty.Client.GameCamera_h;

namespace Liberty.Client;

[global::System.Flags]
public enum SceneParts : uint
{
    None = 0,
    Background = 0x0001,
    Ships = 0x0020,
    LargeObjects = 0x0040,
    Projectiles = 0x0080,
    Effects = 0x0100,
    Objects = 0x0400,
    Loot = 0x0800,
    All = 0xFFFF,
}

public partial class GameCamera : EngineCamera
{
    public virtual bool is_finished()
    {
        return false;
    }

    public virtual void filter_key_command()
    {
    }

    public virtual bool handle_key_event(global::System.ReadOnlySpan<int> @event)
    {
        return false;
    }

    public void set_clear_color(byte red, byte green, byte blue)
    {
        clearColor = true;
        clearRed = red;
        clearGreen = green;
        clearBlue = blue;
    }

    public Watcher<IObjRW> target = new();
    public float fov;
    public Vector lastPosition;
    public Vector velocity;
    public bool clearColor;
    public bool clearDepth;
    public byte clearRed;
    public byte clearGreen;
    public byte clearBlue;

    protected virtual void Destruct()
    {
        target.Delete();
    }

    public void Delete() => Destruct();
}

public static partial class Globals
{
    public static INebula? cameraNebula;
    public static float cameraNebulaFadeSq = 0.0f;
    public static int cameraNebulaState = 0;
}

public static partial class GameCamera_h
{
    public const int NEBULA_NONE = 0;
    public const int NEBULA_NEAR = 1;
    public const int NEBULA_INSIDE = 2;
}
