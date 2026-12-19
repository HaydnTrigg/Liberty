using System.Collections.Generic;

namespace Liberty.Client.Interface;

public class EventRegistry
{
    public readonly Dictionary<UserCommand, List<Event.IHandler>> Handlers = [];

    public Event.IHandler? CurrentHandler;

    public readonly List<Event.IHandler> HandlerStack = [];

    public readonly List<Event.IHandler> CancelStack = [];
}
