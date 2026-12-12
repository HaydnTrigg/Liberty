namespace Liberty.Game.Content;

public class CombatStateMessage
{
    public ShipAi.IContentCallback.CombatState Type;
    public uint Sender;
    public uint Receiver;
    public uint System;
}
