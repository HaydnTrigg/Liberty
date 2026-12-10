
namespace Liberty.Game.Common;

public static partial class Timing
{
    public partial class Delta
    {
        public double dt;
        public long startTicks;
        public long stopTicks;
        public uint startTime;
        public uint stopTime;
        public bool started;
        public bool stopped;
    }
}
