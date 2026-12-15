using System.Collections.Generic;
using Liberty.Game.Content.Players;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsHandlerList
{
    public List<GcsHandler?> Handlers = new();

    public void Add(GcsHandlerKind kind)
    {
        Handlers.Add(GcsHandlers.GetHandler(kind));
    }

    public virtual void Receive(ControllerMessage message)
    {
        if (message is not HailMessage hail)
        {
            foreach (GcsHandler? handler in Handlers)
            {
                (handler ?? throw new global::System.InvalidOperationException("No comm handler has this kind.")).Handle(message);
            }
            return;
        }

        SystemInfo system = SystemInfo.Require(hail.System);
        ContentPlayer? player = ContentPlayer.FindByShip(hail.Ship);
        NpcShip? npc = system.FindNpcShip(hail.Target);
        if (player != null && npc != null)
        {
            ContentModule.Current._gcsManager.Handle(new GcsPlayerHailEvent(system, player, npc));
        }
    }
}
