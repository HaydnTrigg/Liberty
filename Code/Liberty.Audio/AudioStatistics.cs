namespace Liberty.Audio;

public static class AudioStatistics
{
    public static bool EngineRunning { get; internal set; }

    public static int Archetypes { get; internal set; }

    public static int ArchetypeFailures { get; internal set; }

    public static int DecodeFailures { get; internal set; }

    public static int VoiceFailures { get; internal set; }

    public static int StreamsOpened { get; internal set; }

    public static int StreamFailures { get; internal set; }
}
