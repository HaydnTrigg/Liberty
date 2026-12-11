
namespace Liberty.Game.Common;

public static partial class Timing
{
    public partial class Delta
    {
        public double dt;
        public long startTicks;
        public long stopTicks;
        public long startTime;
        public long stopTime;
        public bool started;
        public bool stopped;
    }
}
