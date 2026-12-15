using System.Collections.Generic;

namespace Liberty.Client.Interface;

public static class Event
{
    public interface IHandler
    {
        bool Handle(UserCommand @event);

        static void Destruct(IHandler self)
        {
            KeyMap.RemoveHandler(self);
            self.RemoveAll();
            self.RemoveCancel();
        }

        void Add(UserCommand @event)
        {
            Dictionary<UserCommand, List<Event.IHandler>> handlers = KeyMap.Registry().Handlers;
            if (!handlers.TryGetValue(@event, out List<Event.IHandler>? registered))
            {
                handlers[@event] = registered = [];
            }
            registered.Add(this);
        }

        void Remove(UserCommand @event)
        {
            Dictionary<UserCommand, List<Event.IHandler>> handlers = KeyMap.Registry().Handlers;
            if (handlers.TryGetValue(@event, out List<Event.IHandler>? registered) &&
                registered.RemoveAll(handler => handler == this) != 0 && registered.Count == 0)
            {
                handlers.Remove(@event);
            }
        }

        void RemoveAll()
        {
            Dictionary<UserCommand, List<Event.IHandler>> handlers = KeyMap.Registry().Handlers;
            foreach ((UserCommand @event, List<Event.IHandler> registered) in handlers)
            {
                if (registered.RemoveAll(handler => handler == this) != 0 && registered.Count == 0)
                {
                    handlers.Remove(@event);
                }
            }
        }

        void RemoveCancel()
        {
            KeyMap.Registry().CancelStack.RemoveAll(handler => handler == this);
        }

        void AddCancel()
        {
            RemoveCancel();
            KeyMap.Registry().CancelStack.Add(this);
        }
    }
}
