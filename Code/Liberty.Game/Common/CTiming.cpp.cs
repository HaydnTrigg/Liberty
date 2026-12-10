using static Liberty.Game.Common.CTiming_cpp;

namespace Liberty.Game.Common;

public static partial class Timing
{
    public static int GetMachineSpeed()
    {
        if (machine_speed < 0)
        {
            machine_speed = Liberty.Platform.FloatConversion.DoubleToInt(Liberty.Platform.FloatConversion.DoubleToInt(TestClockSpeed() / MHZ * 10.0) * 0.1);
        }
        return machine_speed;
    }

    public static void UpdateGlobalTime(double delta)
    {
        global_time += delta;
    }

    public static double GetGlobalTime()
    {
        return global_time;
    }

    public static void init()
    {
        if (frequency == 0.0)
        {
            frequency = query_frequency();
            seconds_per_tick = 1.0 / frequency;
        }
    }

    public static long read_ticks()
    {
        init();
        return query_counter();
    }

    public static double seconds(long ticks)
    {
        return ticks * seconds_per_tick;
    }

    public static double read()
    {
        return read_ticks() * seconds_per_tick;
    }
}

public static partial class Timing
{
    public partial class Delta
    {
        public Delta()
        {
            dt = 0.0;
            startTicks = 0;
            stopTicks = 0;
            startTime = 0;
            stopTime = 0;
            started = false;
            stopped = false;
        }

        public void init()
        {
            if (!started)
            {
                start();
            }
        }

        public void start()
        {
            startTicks = read_ticks();
            startTime = CRuntime.GetTickCount();
            started = true;
            stopped = false;
        }

        public void stop()
        {
            init();
            stopTicks = read_ticks();
            stopTime = CRuntime.GetTickCount();
            stopped = true;
        }

        public void swap()
        {
            if (stopped)
            {
                startTicks = stopTicks;
                startTime = stopTime;
                started = true;
                stopped = false;
            }
        }

        public double calc_dt()
        {
            if (!started || !stopped)
            {
                dt = 0.0;
                return dt;
            }

            dt = seconds(stopTicks - startTicks);
            uint elapsed = stopTime - startTime;
            if (global::System.Math.Abs(Liberty.Platform.FloatConversion.DoubleToInt(dt * 1000.0) - (int)elapsed) > 50)
            {
                dt = elapsed * 0.001;
            }
            return dt;
        }

        public double read_dt()
        {
            init();
            stop();
            calc_dt();
            swap();
            return dt;
        }
    }
}

internal static partial class CTiming_cpp
{
    internal static double frequency = 0.0;
    internal static double seconds_per_tick = 0.0;
    internal static double global_time = 0.0;
    internal static int machine_speed = -1;

    internal const double MHZ = 1000000.0;

    internal static long query_counter()
    {
        long count = global::System.Diagnostics.Stopwatch.GetTimestamp();
        return count;
    }

    internal static double query_frequency()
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
                return mhz * MHZ;
            }
        }
        COMMON_WARNING("Common/CTiming.cpp", 117, "%s", "TestClockSpeed - failed!");
        return MHZ * 750.0;
    }
}
