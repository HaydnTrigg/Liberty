global using static Liberty.Client.GameCamera_h;

namespace Liberty.Client;

public partial class GameCamera : EngineCamera
{
    public virtual bool is_finished()
    {
        return false;
    }

    public virtual int filter_key_command(ShipKeyCommand? command)
    {
        return 0;
    }

    public virtual int handle_key_event(global::System.ReadOnlySpan<int> @event)
    {
        return 0;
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
    public uint unknownCC;
    public Vector lastPosition;
    public Vector velocity;
    private byte bitfield0;
    public bool clearColor { get => ((bitfield0 >> 0) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 0)) | ((value ? 1 : 0) << 0)); }
    public bool clearDepth { get => ((bitfield0 >> 1) & 0x1) != 0; set => bitfield0 = (byte)((bitfield0 & ~(0x1 << 1)) | ((value ? 1 : 0) << 1)); }
    public byte clearRed;
    public byte clearGreen;
    public byte clearBlue;
    public uint unknownEC;
    public uint unknownF0;
    public bool unknownF4;
    public bool unknownF5;
    public bool unknownF6;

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
