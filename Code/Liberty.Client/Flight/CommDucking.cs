using Liberty.Client.Common;

namespace Liberty.Client.Flight;

public class CommDucking
{
    public void Reset()
    {
        TargetLevel = 0.0f;
        Level = 0.0f;
        FadeTimeLeft = -1.0f;
        VoiceCount = 0;
    }

    public void Hold()
    {
        if (VoiceCount == 0)
        {
            TargetLevel = Sound.DuckingCommDownBy;
            FadeTimeLeft = Sound.DuckingCommDownTime;
        }
        VoiceCount++;
    }

    public void Release()
    {
        VoiceCount--;
        if (VoiceCount == 0)
        {
            TargetLevel = 0.0f;
            FadeTimeLeft = Sound.DuckingCommUpTime;
        }
    }

    public float Fade(float delta)
    {
        Sound.FadeStep(Level, TargetLevel, delta, ref FadeTimeLeft, ref Level);
        return Level;
    }

    public float TargetLevel = 0.0f;
    public float Level = 0.0f;
    public float FadeTimeLeft = -1.0f;
    public int VoiceCount = 0;
}
