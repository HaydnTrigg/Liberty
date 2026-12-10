global using static Liberty.Game.Common.STATE_MACHINE_EVENT_TYPE;

namespace Liberty.Game.Common;

public enum STATE_MACHINE_EVENT_TYPE
{
    SM_EVENT_ENTER = 1,
    SM_EVENT_EXIT = 2,
    SM_EVENT_MESSAGE = 3,
    SM_EVENT_USER = 4,
}

public partial class SMEventData
{
    public virtual STATE_MACHINE_EVENT_TYPE get_event_type()
    {
        return event_type;
    }

    public STATE_MACHINE_EVENT_TYPE event_type;
}
