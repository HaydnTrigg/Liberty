using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class MessageWindow : RichTextWindow
{
    public override bool HitTest(in Vector mouse) => false;

    internal void SetText(Chat.ChatText? value)
    {
        ShownChanges = 0;
        _text = value;
    }

    internal Chat.ChatText? _text;
    public int ShownChanges;

    public override void Update()
    {
        if (Reputation.GetChangedAffiliationClientMap() is { } changed)
        {
            foreach ((ClientId client, ReputationGroupId faction) in changed)
            {
                if (client != Player.ClientId)
                {
                    continue;
                }
                ReputationGroupId previousFaction = ReputationGroupId.None;
                Reputation.Vibe.GetAffiliation(Player.Reputation, ref previousFaction, false);
                string name = "";
                if (faction != ReputationGroupId.None)
                {
                    name = ResourceStrings.Load(Reputation.GetName(faction), 128);
                    if (name.Length == 0)
                    {
                        name = "";
                    }
                    Chat.AddLogLine(Chat.Prefixes().NewAffiliation, name);
                }
                if (previousFaction != ReputationGroupId.None)
                {
                    name = ResourceStrings.Load(Reputation.GetName(previousFaction), 128);
                    if (name.Length == 0)
                    {
                        name = "";
                    }
                    Chat.AddLogLine(Chat.Prefixes().LostAffiliation, name);
                }
            }
            changed.Clear();
        }
        if (_text != null)
        {
            if (Chat.s_chatLog != null && Chat.ChatTime() - Chat.s_chatLog.OldestRecentTime > Chat.s_chatLog.MaxAgeMilliseconds)
            {
                Chat.s_chatLog.RebuildRecent();
            }
            if (ShownChanges != _text.ChangeCount)
            {
                ShowText();
            }
        }
        base.Update();
    }

    public void ShowText()
    {
        if (_text != null)
        {
            Clear();
            Append(new RdlReferenceNode(_text.List));
            ShownChanges = _text.ChangeCount;
        }
    }
}
