namespace Liberty.Game.Common;

public static class Timing
{
    public class Delta
    {
        public double DeltaTime;
        public long StartTicks;
        public long StopTicks;

        public long StartTime;

        public long StopTime;
        public bool Started;
        public bool Stopped;

        private const int ClockDisagreementLimit = 50;

        public Delta()
        {
            DeltaTime = 0.0;
            StartTicks = 0;
            StopTicks = 0;
            StartTime = 0;
            StopTime = 0;
            Started = false;
            Stopped = false;
        }

        public void EnsureStarted()
        {
            if (!Started)
            {
                Start();
            }
        }

        public void Start()
        {
            StartTicks = ReadTicks();
            StartTime = global::System.Environment.TickCount64;
            Started = true;
            Stopped = false;
        }

        public void Stop()
        {
            EnsureStarted();
            StopTicks = ReadTicks();
            StopTime = global::System.Environment.TickCount64;
            Stopped = true;
        }

        public void Swap()
        {
            if (Stopped)
            {
                StartTicks = StopTicks;
                StartTime = StopTime;
                Started = true;
                Stopped = false;
            }
        }

        public void ComputeDeltaTime()
        {
            if (!Started || !Stopped)
            {
                DeltaTime = 0.0;
                return;
            }

            DeltaTime = Seconds(StopTicks - StartTicks);
            long elapsed = StopTime - StartTime;
            if (global::System.Math.Abs(Liberty.Platform.FloatConversion.DoubleToInt(DeltaTime * 1000.0) - elapsed) > ClockDisagreementLimit)
            {
                DeltaTime = elapsed * 0.001;
            }
        }

        public double ReadDeltaTime()
        {
            EnsureStarted();
            Stop();
            ComputeDeltaTime();
            Swap();
            return DeltaTime;
        }
    }

    public static int GetMachineSpeed()
    {
        if (s_machineSpeedMegahertz < 0)
        {
            s_machineSpeedMegahertz = Liberty.Platform.FloatConversion.DoubleToInt(Liberty.Platform.FloatConversion.DoubleToInt(TestClockSpeed() / HertzPerMegahertz * 10.0) * 0.1);
        }
        return s_machineSpeedMegahertz;
    }

    public static void UpdateGlobalTime(double delta)
    {
        s_globalTime += delta;
    }

    public static double GetGlobalTime()
    {
        return s_globalTime;
    }

    public static void Initialize()
    {
        if (s_ticksPerSecond == 0.0)
        {
            s_ticksPerSecond = QueryFrequency();
            s_secondsPerTick = 1.0 / s_ticksPerSecond;
        }
    }

    public static long ReadTicks()
    {
        Initialize();
        return QueryCounter();
    }

    public static double Seconds(long ticks)
    {
        return ticks * s_secondsPerTick;
    }

    public static double Read()
    {
        return ReadTicks() * s_secondsPerTick;
    }

    internal static double s_ticksPerSecond = 0.0;

    internal static double s_secondsPerTick = 0.0;

    internal static double s_globalTime = 0.0;

    internal static int s_machineSpeedMegahertz = -1;

    internal const double HertzPerMegahertz = 1000000.0;

    private const double FallbackMegahertz = 750.0;

    internal static long QueryCounter()
    {
        long count = global::System.Diagnostics.Stopwatch.GetTimestamp();
        return count;
    }

    internal static double QueryFrequency()
    {
        long rate = global::System.Diagnostics.Stopwatch.Frequency;
        return (double)rate;
    }

    internal static double TestClockSpeed()
    {
        using (global::Microsoft.Win32.RegistryKey? key =
            global::Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
        {
            if (key?.GetValue("~MHz") is int mhz && mhz > 0)
            {
                return mhz * Timing.HertzPerMegahertz;
            }
        }
        GameLog.Warning("TestClockSpeed - failed!");
        return Timing.HertzPerMegahertz * FallbackMegahertz;
    }
}
