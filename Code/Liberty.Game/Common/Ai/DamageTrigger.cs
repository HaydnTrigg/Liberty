namespace Liberty.Game.Common.Ai;

public struct DamageTrigger
{
    public DamageTrigger()
    {
        Active = false;
        Threshold = 100.0f;
        Duration = 1.0f;
        Elapsed = 0.0f;
    }

    public void Set(float newThreshold, float newDuration)
    {
        Threshold = newThreshold;
        Duration = newDuration;
    }

    public bool Active;
    public float Threshold;
    public float Duration;
    public float Elapsed;

    public void Update(float deltaTime, float damage)
    {
        if (damage > 0.0f && damage > Threshold)
        {
            Active = true;
        }
        if (Active)
        {
            Elapsed += deltaTime;
            if (Elapsed <= Duration)
            {
                return;
            }
            Elapsed = 0.0f;
            Active = false;
        }
    }
}
