using System.Collections.Generic;

namespace Liberty.Client.Interface;

public class EventRegistry
{
    public Dictionary<UserCommand, List<Event.IHandler>> Handlers = [];

    public Event.IHandler? CurrentHandler;

    public List<Event.IHandler> HandlerStack = [];

    public List<Event.IHandler> CancelStack = [];
}
