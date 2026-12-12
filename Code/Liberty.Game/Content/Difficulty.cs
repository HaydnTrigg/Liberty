namespace Liberty.Game.Content;

public static class Difficulty
{
    public const float Minimum = 0.0f;
    public const float Maximum = 100.0f;

    public static float Clamp(float difficulty)
    {
        if (difficulty < Minimum)
        {
            return Minimum;
        }
        if (difficulty > Maximum)
        {
            return Maximum;
        }
        return difficulty;
    }
}
