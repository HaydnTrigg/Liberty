namespace Liberty.Client.Common;

public class PlayOptions
{
    public PlayOptions()
    {
        OffsetMilliseconds = 0;
        Loop = false;
        Is3d = false;
        Streamed = false;
        Inside = false;
        Position = new Vector(0.0f, 0.0f, 0.0f);
        VolumeDecibels = 0.0f;
    }

    public int OffsetMilliseconds;
    public bool Loop;
    public bool Is3d;
    public bool Streamed;
    public bool Inside;
    public Vector Position;

    public float VolumeDecibels;
}
