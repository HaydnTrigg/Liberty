using System.Collections.Generic;
using Liberty.Game.Content.Comms;
using Liberty.Game.Content.Players;

namespace Liberty.Game.Content.Encounters;

public class EncounterSpawner : IMessageHandler
{
    public virtual void ReceiveMessage(StateMachineMessage? message)
    {
    }

    public bool Active;
    public List<EncounterCondition> Conditions = new();
    public EncounterRuleTable Table = new();

    public MessageHandlerState MessageHandlerState { get; }

    protected virtual void Destruct()
    {
        Table.Delete();
        foreach (EncounterCondition condition in Conditions)
        {
            condition.Delete();
        }
        IMessageHandler.Destruct(this);
    }

    public void Delete() => Destruct();

    public virtual void SendDelayedMessage(StateMachineMessage message, float delay, uint receiver) =>
        IMessageHandler.SendDelayedMessage(this, message, delay, receiver);
    public uint GetId() => IMessageHandler.GetId(this);

    public EncounterSpawner()
    {
        MessageHandlerState = new(ContentModule.Current.RequiredMessageRouter);
        IMessageHandler.Construct(this);
        Active = false;
    }

    public void StartConditions(EncounterCommEvent @event, EncounterGroup group, ContentPlayer? player)
    {
        foreach (EncounterCondition condition in Conditions)
        {
            if (condition.Event == @event)
            {
                Prepare(condition, group, player);

                EncounterRuleMessage message = new(condition);
                SendDelayedMessage(message, condition.Delay, group.GetId());
                message.Delete();
            }
        }
    }

    public void Prepare(EncounterCondition condition, EncounterGroup group, ContentPlayer? player)
    {
        condition.Started = true;

        foreach (GcsLine? gcsLine in condition.Lines)
        {
            EncounterCommLine line = (EncounterCommLine)gcsLine;
            line.Lines.Clear();
            line.Clients.Clear();
            TestRule(true, line, group, player);
            TestRule(false, line, group, player);

            uint voice = line.GetVoice();
            string variant = GcsLineParts.GetLineVariant(line.Line, "-", voice);
            line.Lines.Add(GameApi.GetNicknameId(variant));
            line.TextId = GcsLine.TextBase + 1;
            line.Ready = true;
        }
    }

    public virtual bool TestRule(bool forSpeaker, EncounterCommLine rule, EncounterGroup group, ContentPlayer? player)
    {
        return group.TestRule(forSpeaker, rule, player);
    }
}
