using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Interface;

namespace Liberty.Client.Screens;

public class MessageWindow : RichTextWindow
{
    public override bool HitTest(in Vector mouse)
    {
        return false;
    }

    internal void SetText(Chat.ChatText? value)
    {
        ShownChanges = 0;
        _text = value;
    }

    internal Chat.ChatText? _text;
    public int ShownChanges = 0;

    public override void Update()
    {
        SortedDictionary<ClientId, ReputationGroupId>? changed = Reputation.GetChangedAffiliationClientMap();
        if (changed != null)
        {
            foreach ((ClientId client, ReputationGroupId faction) in changed)
            {
                if (client != Player.ClientId)
                {
                    continue;
                }
                ReputationGroupId previousFaction = ReputationGroupId.None;
                Reputation.Vibe.GetAffiliation(Player.GetReputation(), ref previousFaction, false);
                string name = "";
                if (faction != ReputationGroupId.None)
                {
                    if (ResourceStrings.Load(Reputation.GetName(faction), ref name, 128) == 0)
                    {
                        name = "";
                    }
                    Chat.AddLogLine(Chat.Prefixes().NewAffiliation, name);
                }
                if (previousFaction != ReputationGroupId.None)
                {
                    if (ResourceStrings.Load(Reputation.GetName(previousFaction), ref name, 128) == 0)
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
