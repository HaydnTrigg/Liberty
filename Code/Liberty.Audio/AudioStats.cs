using System.Threading;

namespace Liberty.Audio;

public static class AudioStats
{
    private static int engineRunning;
    private static int archetypes;
    private static int archetypeFailures;
    private static int decodeFailures;
    private static int voiceFailures;
    private static int streamsOpened;
    private static int streamFailures;
    private static int streamUnderruns;

    public static bool EngineRunning => Volatile.Read(ref engineRunning) != 0;

    public static int Archetypes => Volatile.Read(ref archetypes);
    public static int ArchetypeFailures => Volatile.Read(ref archetypeFailures);
    public static int DecodeFailures => Volatile.Read(ref decodeFailures);
    public static int VoiceFailures => Volatile.Read(ref voiceFailures);
    public static int StreamsOpened => Volatile.Read(ref streamsOpened);
    public static int StreamFailures => Volatile.Read(ref streamFailures);
    public static int StreamUnderruns => Volatile.Read(ref streamUnderruns);

    internal static void EngineStarted() => Volatile.Write(ref engineRunning, 1);
    internal static void EngineStopped() => Volatile.Write(ref engineRunning, 0);
    internal static void ArchetypeCreated() => Interlocked.Increment(ref archetypes);
    internal static void ArchetypeFailed() => Interlocked.Increment(ref archetypeFailures);
    internal static void DecodeFailed() => Interlocked.Increment(ref decodeFailures);
    internal static void VoiceFailed() => Interlocked.Increment(ref voiceFailures);
    internal static void StreamOpened() => Interlocked.Increment(ref streamsOpened);
    internal static void StreamFailed() => Interlocked.Increment(ref streamFailures);
    internal static void StreamUnderrun() => Interlocked.Increment(ref streamUnderruns);
}
