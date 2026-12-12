namespace Liberty.Game.Common.Ai;

public struct RandomTimer
{
    public RandomTimer()
    {
        Time = 0.0f;
        Period = 1.0f;
    }

    public void Start(float period)
    {
        Period = period;
        Time = Period * GameRandom.NextSingle();
    }

    public bool Update(float deltaTime)
    {
        Time += deltaTime;
        if (Time > Period)
        {
            Time = Time % Period;
            return true;
        }
        return false;
    }

    public float Time;
    public float Period;
}
