
namespace Liberty.Game.Common;

public static partial class Async
{
    public abstract partial class Action
    {
        public Action(bool auto_delete = false)
        {
            autoDelete = auto_delete;
            @event = null;
        }

        public abstract void run();

        public bool autoDelete;
        public global::System.Threading.AutoResetEvent? @event;
    }
}
