using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsHandlerList
{
    public List<GcsHandler?> Handlers = new();

    public void Add(int kind)
    {
        Handlers.Add(GcsHandlers.GetHandler(kind));
    }

    public virtual void Receive(int message, object? data)
    {
        if (message != (int)ControllerMessage.Hail)
        {
            foreach (GcsHandler? handler in Handlers)
            {
                handler.Handle(message, data);
            }
            return;
        }

        HailMessage hail = (HailMessage)data;
        GcsPlayerHailEvent @event = new(SystemInfo.Get(hail.System));
        @event.Player = ContentPlayer.FindByShip(hail.Ship);
        @event.Npc = @event.System.FindNpcShip(hail.Target);
        if (@event.Player != null && @event.Npc != null)
        {
            ContentModule.Current._gcsManager.Handle(@event);
        }
    }
}
