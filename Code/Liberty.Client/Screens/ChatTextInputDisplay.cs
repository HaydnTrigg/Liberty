using System;
using System.Collections.Generic;
using Liberty.Client.Interface;
using Liberty.Game.Common;

namespace Liberty.Client.Screens;

public class ChatTextInputDisplay : RichTextEditWindow
{
    public override void OnFocus()
    {
        ((Event.IHandler)this).Add(UserCommand.Pause);
    }

    public override void OnUnfocus()
    {
        ((Event.IHandler)this).Remove(UserCommand.Pause);
    }

    internal Chat.GroupMembers? _members;
    private Chat.GroupMembers Members => _members ?? throw new InvalidOperationException("The chat input has no members.");
    public int MembersChanges = 0;
    internal Chat.ChatImage _background = new() { Name = "ChatBackground" };
    public ChatId Target = new();
    public RenderDisplayList SystemName = new();
    public RenderDisplayList LocalName = new();
    public RenderDisplayList GroupName = new();
    public RenderDisplayList ConsoleName = new();
    public RenderDisplayList UniverseName = new();

    protected override void Destruct()
    {
        UniverseName.Delete();
        ConsoleName.Delete();
        GroupName.Delete();
        LocalName.Delete();
        SystemName.Delete();
        _background.Delete();
        base.Destruct();
    }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        bool result = base.Setup(parent, null);
        Outline = true;
        _background.RepeatWidth = 0.08f;
        _background.RepeatHeight = 0.05333333f;
        Width = Chat.InputWidth;
        Height = Chat.InputHeight;
        Chat.ReadText(SystemName, TextStyle.None, IdsSystem, "DEBUG - system");
        Chat.ReadText(LocalName, TextStyle.None, IdsLocal, "DEBUG - local");
        Chat.ReadText(GroupName, TextStyle.None, IdsGroup, "DEBUG - group");
        Chat.ReadText(ConsoleName, TextStyle.None, IdsConsole, "DEBUG - console");
        Chat.ReadText(UniverseName, TextStyle.None, IdsUniverse, "DEBUG - universe");
        if (Chat.s_groupMembers != null)
        {
            _members = Chat.s_groupMembers;
        }
        SetUseStyle(true);
        SetTarget(ChatId.System);
        Rebuild();
        Size = new WindowSize(Width * 0.5f, Height * 0.5f, 0.0f);
        MouseAreaOffset = new Vector(Width * 0.5f, Height * 0.5f, 0.0f);
        ZOrder = 7;
        Layer = NeuroNet.TopLayer;
        return result;
    }

    public void NextTarget()
    {
        ChatId next = new();
        ChatId self = new(Player.ClientId);
        if (Target == ChatId.System)
        {
            next = ChatId.System;
            foreach (KeyValuePair<ChatId, Chat.GroupMember> entry in Members._members)
            {
                if (!entry.Key.IsChannel && entry.Key != self)
                {
                    next = entry.Key;
                    break;
                }
            }
        }
        else if (Target == ChatId.Group)
        {
            next = ChatId.System;
        }
        else
        {
            List<ChatId> ids = Members.Ids();
            int index = ids.FindIndex(id => Chat.ChatIdGreater.s_order.Compare(id, Target) == 0);
            if (index != -1)
            {
                for (;;)
                {
                    ++index;
                    if (index == ids.Count)
                    {
                        next = ChatId.Group;
                        break;
                    }
                    if (ids[index] != self)
                    {
                        next = ids[index];
                        break;
                    }
                }
            }
        }
        if (next == ChatId.Group && !Chat.GroupHasPlayers())
        {
            next = ChatId.System;
        }
        SetTarget(next);
    }

    public void PreviousTarget()
    {
        ChatId previous = new();
        ChatId self = new(Player.ClientId);
        if (Target == ChatId.System && Chat.GroupHasPlayers())
        {
            previous = ChatId.Group;
        }
        else if (Target == ChatId.Group || Target == ChatId.System)
        {
            previous = ChatId.System;
            List<ChatId> ids = Members.Ids();
            for (int idIndex = ids.Count - 1; idIndex >= 0; idIndex--)
            {
                if (ids[idIndex].IsChannel)
                {
                    break;
                }
                if (ids[idIndex] != self)
                {
                    previous = ids[idIndex];
                    break;
                }
            }
        }
        else
        {
            previous = ChatId.System;
            List<ChatId> ids = Members.Ids();
            int index = ids.FindIndex(id => Chat.ChatIdGreater.s_order.Compare(id, Target) == 0);
            if (index != -1)
            {
                while (index != 0)
                {
                    --index;
                    if (ids[index].IsChannel)
                    {
                        break;
                    }
                    if (ids[index] != self)
                    {
                        previous = ids[index];
                        break;
                    }
                }
            }
        }
        if (previous == ChatId.Group && !Chat.GroupHasPlayers())
        {
            previous = ChatId.System;
        }
        SetTarget(previous);
    }

    public void SetTarget(in ChatId id)
    {
        string text = " ";
        RenderDisplayList? name = null;
        TextStyle style;
        if (id == ChatId.System)
        {
            style = TextStyle.System;
            name = SystemName;
            SetOutlineColor(InterfaceColors.LightBlue);
        }
        else if (id == ChatId.Local)
        {
            style = TextStyle.Local;
            name = LocalName;
            SetOutlineColor(InterfaceColors.Green);
        }
        else if (id == ChatId.Group)
        {
            style = TextStyle.Group;
            name = GroupName;
            SetOutlineColor(Chat.s_colorGroup);
        }
        else if (id == ChatId.Universe)
        {
            style = TextStyle.Universe;
            name = UniverseName;
            SetOutlineColor(Chat.s_colorUniverse);
        }
        else if (id == ChatId.Console)
        {
            style = TextStyle.Console;
            name = ConsoleName;
            SetOutlineColor(InterfaceColors.Green);
        }
        else
        {
            style = TextStyle.Private;
            if (_members != null)
            {
                name = _members.FindName(id);
            }
            else
            {
                text = " ????";
            }
            SetOutlineColor(InterfaceColors.Green);
        }
        Target = id;
        Prefix.Nodes.Clear();
        Prefix.Nodes.Add(new RdlEntry(new StyleNode(style)));
        Prefix.Nodes.Add(new RdlEntry(new TextNode(text, -1)));
        if (name != null)
        {
            Chat.AppendNodes(Prefix, name);
        }
        Prefix.Nodes.Add(new RdlEntry(new TextNode("->", -1)));
        GetStyle().Nodes.Clear();
        GetStyle().Nodes.Add(new RdlEntry(new StyleNode(style)));
    }

    public override void Update()
    {
        if (_members != null && MembersChanges != _members.ChangeCount)
        {
            if (!_members.Has(Target))
            {
                Chat.SetChatTarget(ChatId.System);
                Rebuild();
            }
            MembersChanges = _members.ChangeCount;
        }
        base.Update();
    }

    public override void Draw()
    {
        NeuroNet.FlushControls();
        if (!_background.Loaded)
        {
            _background.Load();
        }
        _background.Draw(Transform, Width, Height);
        base.Draw();
    }

    public override bool Handle(UserCommand @event)
    {
        if (@event != UserCommand.Pause)
        {
            return base.Handle(@event);
        }
        ClearText();
        Chat.SetInputOpen(false);
        KeyMap.SendEvent(UserCommand.Pause, false);
        return true;
    }

    public override bool HandleKey(KeyMapState state)
    {
        if (state.Down && Active)
        {
            switch (state.Key)
            {
                case VirtualKeys.Return:
                    if (GetLength() > 0)
                    {
                        Chat.Send(Text, Target);
                    }
                    ClearText();
                    Chat.SetInputOpen(false);
                    return true;

                case VirtualKeys.Escape:
                    ClearText();
                    Chat.SetInputOpen(false);
                    return true;

                case VirtualKeys.Up:
                    PreviousTarget();
                    Rebuild();
                    return true;

                case VirtualKeys.Down:
                    NextTarget();
                    Rebuild();
                    return true;
            }
        }
        return base.HandleKey(state);
    }

    internal const StringId IdsSystem = (StringId)0x6003B;
    internal const StringId IdsLocal = (StringId)0x6003A;
    internal const StringId IdsGroup = (StringId)0x60039;
    internal const StringId IdsConsole = (StringId)0x60038;
    internal const StringId IdsUniverse = (StringId)0x6003C;
}
