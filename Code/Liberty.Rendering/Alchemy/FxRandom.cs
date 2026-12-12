namespace Liberty.Rendering.Alchemy;

public static class FxRandom
{
    private static uint s_state;
    private static uint s_sequence;

    public static float Next()
    {
        uint mixed = (((s_state & 0xFF) << 8) ^ (s_state & 0xFF00)) | ((s_state ^ s_sequence) & 0xFF);
        uint feedback = ((s_state >> 14) & 1) ^ (s_state & 1);
        s_state = feedback + mixed * 2;
        s_sequence++;
        return (((s_state >> 8) & 0xFF) ^ (s_state & 0xFF)) * 0.0039215689f;
    }

    public static void Reset()
    {
        s_state = 0;
        s_sequence = 0;
    }
}
