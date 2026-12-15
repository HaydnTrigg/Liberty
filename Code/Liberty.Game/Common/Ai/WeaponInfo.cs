namespace Liberty.Game.Common.Ai;

public class WeaponInfo
{
    public WeaponInfo()
    {
        AutoTurret = false;
        Seeker = false;
        Ready = false;
        Interval = 3.0f;
        Burst = 1.5f;
        Cycle = 0.5f;
        Timer = 0.0f;
    }

    public void Update(float deltaTime)
    {
        if (Kind != WeaponKind.Gun)
        {
            Ready = true;
            Timer += deltaTime;
        }
        else
        {
            if (Cycle > 0.0f)
            {
                float next = (Timer + deltaTime) % Cycle;
                float last = Timer % Cycle;
                Ready = next < last;
            }
            else
            {
                Ready = true;
            }
            Timer += deltaTime;
            if (Timer > Interval)
            {
                Timer = -Burst;
            }
        }
    }

    public ushort Id;
    public bool AutoTurret;
    public bool Seeker;
    public bool Ready;
    public WeaponKind Kind;
    public float Interval;
    public float Burst;
    public float Cycle;
    public float Timer;
}
