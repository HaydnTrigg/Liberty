using System.Threading;

namespace Liberty.Audio;

public static class AudioStatistics
{
    private static int s_engineRunning;
    private static int s_archetypes;
    private static int s_archetypeFailures;
    private static int s_decodeFailures;
    private static int s_voiceFailures;
    private static int s_streamsOpened;
    private static int s_streamFailures;

    public static bool EngineRunning => Volatile.Read(ref s_engineRunning) != 0;

    public static int Archetypes => Volatile.Read(ref s_archetypes);

    public static int ArchetypeFailures => Volatile.Read(ref s_archetypeFailures);

    public static int DecodeFailures => Volatile.Read(ref s_decodeFailures);

    public static int VoiceFailures => Volatile.Read(ref s_voiceFailures);

    public static int StreamsOpened => Volatile.Read(ref s_streamsOpened);

    public static int StreamFailures => Volatile.Read(ref s_streamFailures);

    internal static void EngineStarted() => Volatile.Write(ref s_engineRunning, 1);

    internal static void EngineStopped() => Volatile.Write(ref s_engineRunning, 0);

    internal static void ArchetypeCreated() => Interlocked.Increment(ref s_archetypes);

    internal static void ArchetypeFailed() => Interlocked.Increment(ref s_archetypeFailures);

    internal static void DecodeFailed() => Interlocked.Increment(ref s_decodeFailures);

    internal static void VoiceFailed() => Interlocked.Increment(ref s_voiceFailures);

    internal static void StreamOpened() => Interlocked.Increment(ref s_streamsOpened);

    internal static void StreamFailed() => Interlocked.Increment(ref s_streamFailures);
}
