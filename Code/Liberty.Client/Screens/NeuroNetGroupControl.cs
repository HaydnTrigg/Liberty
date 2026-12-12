using System.Collections.Generic;
using Liberty.Game.Common.Ai;
using Liberty.Client.Common;
using Liberty.Client.Interface;
using Liberty.Client.Flight;

namespace Liberty.Client.Screens;

public class NeuroNetGroupControl : WindowControl
{
    internal Chat.GroupMembers? _members;
    public int MembersChangesShown;
    public ChatId RequestClient = new();
    public uint RequestShip;
    public SortedSet<ChatId> GroupPlayers = new(Chat.ChatIdLess.s_order);
    internal List<Chat.TradeRequest> _requests = [];
    public RenderDisplayList LeaveText = new();
    public RenderDisplayList InvitedText = new();
    public RenderDisplayList TradeRequestText = new();
    public RenderDisplayList AcceptText = new();
    public RenderDisplayList DeclineText = new();
    public RenderDisplayList AcceptTradeText = new();
    public RenderDisplayList DeclineTradeText = new();
    public RenderDisplayList NoRequestText = new();
    public RenderDisplayList InviteSentText = new();
    public RenderDisplayList JoinedText = new();
    public RenderDisplayList NewMemberText = new();
    public RenderDisplayList LeftText = new();
    public RenderDisplayList MemberLeftText = new();
    public RenderDisplayList OwnMissionText = new();
    public RenderDisplayList OnMissionText = new();
    public RenderDisplayList InviteSelfText = new();
    public RenderDisplayList InviteFullText = new();
    public RenderDisplayList InviteMemberText = new();
    public RenderDisplayList JoinSelfText = new();
    public RenderDisplayList NotInvitedText = new();
    public RenderDisplayList JoinMemberText = new();
    public RenderDisplayList JoinFullText = new();
    public RenderDisplayList NotInGroupText = new();
    public RenderDisplayList MemberDiedText = new();
    public RenderDisplayList TitleText = new();
    public ButtonControl? CloseButton;
    public RichTextWireButtonControl? LeaveButton;
    public RichTextWireButtonControl? AcceptButton;
    public RichTextWireButtonControl? DeclineButton;
    public RichTextWindow? RequestDisplay;
    public RichTextWindow? AttentionTitle;

    public NeuroNetGroupControl()
    {
        _members = null;
        MembersChangesShown = 0;
        RequestClient = ChatId.Console;
        RequestShip = 0;
        CloseButton = null;
        LeaveButton = null;
        AcceptButton = null;
        DeclineButton = null;
        RequestDisplay = null;
        AttentionTitle = null;
    }

    protected override void Destruct()
    {
        if (Chat.s_groupControl == this)
        {
            Chat.s_groupControl = null;
        }
        TitleText.Delete();
        MemberDiedText.Delete();
        NotInGroupText.Delete();
        JoinFullText.Delete();
        JoinMemberText.Delete();
        NotInvitedText.Delete();
        JoinSelfText.Delete();
        InviteMemberText.Delete();
        InviteFullText.Delete();
        InviteSelfText.Delete();
        OnMissionText.Delete();
        OwnMissionText.Delete();
        MemberLeftText.Delete();
        LeftText.Delete();
        NewMemberText.Delete();
        JoinedText.Delete();
        InviteSentText.Delete();
        NoRequestText.Delete();
        DeclineTradeText.Delete();
        AcceptTradeText.Delete();
        DeclineText.Delete();
        AcceptText.Delete();
        TradeRequestText.Delete();
        InvitedText.Delete();
        LeaveText.Delete();
        base.Destruct();
    }

    internal void SetMembers(Chat.GroupMembers? value)
    {
        _members = value;
        ShowFirstRequest();
    }

    public override bool Setup(Window3D? parent, object? argument)
    {
        if (!base.Setup(parent, 0))
        {
            return false;
        }
        Offset = new Vector(0.0f, 0.052f, 0.0f);
        SetModel("Interface\\intro\\objects\\MULTI_attentionreq'd.cmp", null);

        Chat.ReadText(InvitedText, 0, 0x60064, "DEBUG - You have received a group invitation from:");
        Chat.ReadText(TradeRequestText, 0, 0x6006F, "DEBUG - You have received a trade request from:");
        Chat.ReadText(LeaveText, RichTextStyle.Button, 0x60020, "DEBUG - Leave Group");
        Chat.ReadText(AcceptText, RichTextStyle.Button, 0x60013, "DEBUG - Accept");
        Chat.ReadText(DeclineText, RichTextStyle.Button, 0x6001A, "DEBUG - Decline");
        Chat.ReadText(AcceptTradeText, RichTextStyle.Button, 0x60014, "DEBUG - Accept Trade");
        Chat.ReadText(DeclineTradeText, RichTextStyle.Button, 0x6001B, "DEBUG - Decline Trade");
        Chat.ReadText(NoRequestText, RichTextStyle.Text, 0x6006D, "DEBUG - There are no outstanding group invitations.");
        Chat.ReadText(InviteSentText, RichTextStyle.Notice, 0x60065, "DEBUG - Group invitation sent to:");
        Chat.ReadText(JoinedText, RichTextStyle.Notice, 0x60067, "DEBUG - You have joined into a group with:");
        Chat.ReadText(NewMemberText, RichTextStyle.Notice, 0x60066, "DEBUG - New group member:");
        Chat.ReadText(LeftText, RichTextStyle.Notice, 0x60069, "DEBUG - You have left your group.");
        Chat.ReadText(MemberLeftText, RichTextStyle.Notice, 0x60068, "DEBUG - A group member has left:");
        Chat.ReadText(OwnMissionText, RichTextStyle.Notice, 0x60060, "DEBUG - You must abort or complete your mission.");
        Chat.ReadText(OnMissionText, RichTextStyle.Notice, 0x60061,
            "DEBUG - A player failed to join your group due to already being involved in a mission: ");
        Chat.ReadText(InviteSelfText, RichTextStyle.Notice, 0x6005B, "DEBUG - You cannot invite yourself to join a group.");
        Chat.ReadText(InviteFullText, RichTextStyle.Notice, 0x60059, "DEBUG - Your group is full.");
        Chat.ReadText(InviteMemberText, RichTextStyle.Notice, 0x6005A,
            "DEBUG - You cannot invite a player already in your group.");
        Chat.ReadText(JoinSelfText, RichTextStyle.Notice, 0x6005E, "DEBUG - You cannot join your own group.");
        Chat.ReadText(NotInvitedText, RichTextStyle.Notice, 0x60062,
            "DEBUG - You have not received an invitation to this group:");
        Chat.ReadText(JoinMemberText, RichTextStyle.Notice, 0x6005D, "DEBUG - You are already a member of this group:");
        Chat.ReadText(JoinFullText, RichTextStyle.Notice, 0x6005C, "DEBUG - Sorry, but this group is now full:");
        Chat.ReadText(NotInGroupText, RichTextStyle.Notice, 0x6005F,
            "DEBUG - You cannot leave your group because you are not in a group.");
        Chat.ReadText(MemberDiedText, RichTextStyle.Notice, 0x60051, "DEBUG - A player has died:");
        Chat.ReadText(TitleText, 0, 0x60012, "DEBUG - ATTENTION REQUIRED");

        RequestDisplay = (RichTextWindow?)WindowManager.CreateWindow("RequestDisplay", "RichTextWin", this, null);
        if (RequestDisplay != null)
        {
            RequestDisplay.SetPosition(new Vector(Chat.RequestX, Chat.RequestY, 0.0f));
            RequestDisplay.SetSize(Chat.RequestWidth, Chat.RequestHeight);
            RequestDisplay.SetAutoScrollBar(true);
            RequestDisplay.SetOutlineColor(InterfaceColors.LightBlueAlpha);
            RequestDisplay.SetVerticalAlign(BaseRichTextWindow.AlignCenter);
            RequestDisplay.GetToolTip()!.TextId = Chat.IdsTipRequest;
            RequestDisplay.SetHasTip(true);
        }
        AcceptButton = CreateRichTextButton("BtnAccept", "ui_select_item", Chat.s_acceptPosition, Chat.s_groupButtonSize, false,
            (int)Chat.IdsTipAccept, 0, 0, 0);
        AcceptButton!.RichTextReference!.Append(new RdlReferenceNode(AcceptText));
        DeclineButton = CreateRichTextButton("BtnDecline", "ui_select_item", Chat.s_declinePosition, Chat.s_groupButtonSize, false,
            (int)Chat.IdsTipDecline, 0, 0, 0);
        DeclineButton!.RichTextReference!.Append(new RdlReferenceNode(DeclineText));
        LeaveButton = CreateRichTextButton("BtnLeave", "ui_select_item", Chat.s_leavePosition, Chat.s_groupButtonSize, false,
            (int)Chat.IdsTipLeave, 0, 0, 0);
        LeaveButton!.RichTextReference!.Append(new RdlReferenceNode(LeaveText));
        CloseButton = CreateButtonControl("BtnClose", "Interface\\NeuroNet\\Inventory\\X.3db", null,
            "ui_select_item", null, new Vector(0.23f, 0.23f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, (int)ResourceStrings.IdsClose, 0, 0);
        AttentionTitle = CreateRichText("AttentionTitle", Chat.RequestWidth, Chat.AttentionTitleHeight,
            new Vector(Chat.RequestX, Chat.AttentionTitleHeight + Chat.RequestY, 0.0f), false);
        AttentionTitle!.Append(new StyleNode(RichTextStyle.Text));
        AttentionTitle.Append(new StyleNode(RichTextStyle.Title));
        AttentionTitle.Append(new RdlReferenceNode(TitleText));
        LeaveButton.Show();
        AcceptButton.Show();
        DeclineButton.Show();
        if (Chat.s_groupMembers != null)
        {
            SetMembers(Chat.s_groupMembers);
        }
        ShowFirstRequest();
        RequestClient = ChatId.Console;
        RequestShip = 0;
        Size.Set(Object);
        return true;
    }

    public override bool HandleCommand(int command, WindowControl? sender, int value)
    {
        switch (command)
        {
            case WindowCommand.Show:
                if (Parent != null)
                {
                    MoveTo(Parent.Transform.Translation);
                }
                ShowFirstRequest();
                return true;

            case WindowCommand.Hide:
                if (Parent != null)
                {
                    WindowManager.SetParent(this, null);
                }
                Hide();
                ShowFirstRequest();
                return true;
        }
        return base.HandleCommand(command, sender, value);
    }

    public override void UpdateDisabled()
    {
        if (_members != null && !Visible)
        {
            bool dropped = false;
            uint now = Chat.ChatTime();
            while (_requests.Count != 0 && now - _requests[0].Time > Chat.RequestTimeoutMilliseconds)
            {
                Chat.TradeRequest request = _requests[0];
                if (request.Requester != ChatId.Console && request.Ship != 0)
                {
                    ClientMain.Server!.StopTradeRequest(request.Requester.Id);
                }
                _requests.RemoveAt(0);
                dropped = true;
            }
            if (dropped)
            {
                ShowFirstRequest();
            }
        }
        base.UpdateDisabled();
    }

    public override void Update()
    {
        if (_members != null && MembersChangesShown != _members.ChangeCount)
        {
            MembersChangesShown = _members.ChangeCount;
            ShowFirstRequest();
        }
        UpdateOwn();
    }

    public override bool HandleMessage(uint message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked)
        {
            if (sender == AcceptButton)
            {
                if (RequestClient != ChatId.Console)
                {
                    if (RequestShip == 0)
                    {
                        Chat.SendGroupMessage(GroupMessageType.Join, RequestClient);
                    }
                    else
                    {
                        ClientGameObject? playerShip = ObjectDatabase.FindById(Player.ShipId, (int)ObjectKind.Ship);
                        ClientGameObject? requestingShip = ObjectDatabase.FindById(RequestShip, (int)ObjectKind.Ship);
                        if (playerShip != null && requestingShip != null)
                        {
                            ClientShip.Cast(playerShip)!.GetCommonShip()!.SetTarget(requestingShip);
                            ClientMain.Server!.RequestTrade(Player.ClientId, RequestClient.Id);
                        }
                    }
                    _requests.RemoveAt(0);
                    ShowFirstRequest();
                    if (_requests.Count == 0)
                    {
                        NeuroNet.CloseWindow();
                    }
                }
                return false;
            }
            if (sender == DeclineButton)
            {
                if (RequestClient != ChatId.Console)
                {
                    if (RequestShip != 0)
                    {
                        ClientMain.Server!.StopTradeRequest(RequestClient.Id);
                    }
                    _requests.RemoveAt(0);
                    ShowFirstRequest();
                    if (_requests.Count == 0)
                    {
                        NeuroNet.CloseWindow();
                    }
                }
            }
            else if (sender == LeaveButton)
            {
                Chat.SendGroupMessage(GroupMessageType.Leave, new ChatId(Player.ClientId));
                return false;
            }
            else if (sender == CloseButton)
            {
                NeuroNet.CloseWindow();
            }
        }
        return base.HandleMessage(message, sender, value);
    }

    public void ShowFirstRequest()
    {
        RequestClient = ChatId.Console;
        RequestShip = 0;
        if (_requests.Count != 0)
        {
            RequestClient = _requests[0].Requester;
            RequestShip = _requests[0].Ship;
        }
        if (RequestClient == ChatId.Console)
        {
            AcceptButton!.Active = false;
            DeclineButton!.Active = false;
            RequestDisplay!.Clear();
            RequestDisplay.Append(new JustifyNode(TextJustify.Center));
            RequestDisplay.Append(new StyleNode(RichTextStyle.Text));
            RequestDisplay.Append(new RdlReferenceNode(NoRequestText));
            if (NeuroNetMainButton.Opened != null && !Visible)
            {
                NeuroNetMainButton.Opened.SetGroupRed(false);
                NeuroNetMainButton.Opened.SetGroupRequest(0);
            }
        }
        else
        {
            AcceptButton!.Active = true;
            DeclineButton!.Active = true;
            RequestDisplay!.Clear();
            RequestDisplay.Append(new JustifyNode(TextJustify.Center));
            RequestDisplay.Append(new StyleNode(RichTextStyle.Text));
            RichTextWindow? acceptLabel = AcceptButton.RichTextReference;
            RichTextWindow? declineLabel = DeclineButton.RichTextReference;
            acceptLabel!.Clear();
            declineLabel!.Clear();
            if (RequestShip == 0)
            {
                RequestDisplay.Append(new RdlReferenceNode(InvitedText));
                acceptLabel.Append(new RdlReferenceNode(AcceptText));
                declineLabel.Append(new RdlReferenceNode(DeclineText));
            }
            else
            {
                RequestDisplay.Append(new RdlReferenceNode(TradeRequestText));
                acceptLabel.Append(new RdlReferenceNode(AcceptTradeText));
                declineLabel.Append(new RdlReferenceNode(DeclineTradeText));
            }
            RequestDisplay.Append(new ParagraphNode());
            RequestDisplay.Append(new JustifyNode(TextJustify.Center));
            RequestDisplay.Append(new StyleNode(Chat.StyleRequestPlayerName));
            if (_members != null)
            {
                RenderDisplayList? name = _members.FindName(RequestClient);
                if (name != null)
                {
                    RequestDisplay.Append(name);
                }
            }
            if (NeuroNetMainButton.Opened != null && !Visible)
            {
                NeuroNetMainButton.Opened.SetGroupRed(true);
                NeuroNetMainButton.Opened.SetGroupRequest(RequestShip == 0 ? 2 : 1);
            }
        }
        LeaveButton!.Active = GroupPlayers.Count != 0;
    }

    public void AddTradeRequest(uint ship)
    {
        foreach (Chat.TradeRequest request in _requests)
        {
            if (request.From(ship))
            {
                return;
            }
        }

        Chat.TradeRequest newRequest = new();
        newRequest.Ship = ship;
        ClientGameObject? requestingShip = ObjectDatabase.FindById(ship, (int)ObjectKind.Ship);
        if (requestingShip != null)
        {
            newRequest.Requester = new ChatId(requestingShip.OwnerPlayer());
        }
        newRequest.Time = Chat.ChatTime();
        _requests.Add(newRequest.Clone());
        ShowFirstRequest();

        RenderDisplayList? line = Chat.NewLogLine();
        RenderDisplayList? name = Chat.s_groupMembers!.FindName(newRequest.Requester);
        if (name != null)
        {
            line!.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Notice)));
            line.Nodes.Add(new RdlEntry(new RdlReferenceNode(TradeRequestText)));
            Chat.AppendNodes(line, name);
            if (Chat.s_chatLog != null)
            {
                Chat.s_chatLog.Rebuild();
            }
        }
        else
        {
            Chat.DropLogLine(line);
        }
    }

    public bool DropInvites()
    {
        return _requests.RemoveAll(request => request.Ship == 0 && request.Requester != ChatId.Console) != 0;
    }

    public void DropInvite(uint player)
    {
        ChatId id = new(player);
        if (id == ChatId.Console)
        {
            return;
        }
        int index = _requests.FindIndex(request => request.Ship == 0 && request.Requester == id);
        if (index != -1)
        {
            _requests.RemoveAt(index);
            ShowFirstRequest();
        }
    }

    public void Reset()
    {
        GroupPlayers.Clear();
        _requests.Clear();
        ShowFirstRequest();
    }

    public void Receive(global::System.ReadOnlySpan<byte> messageBytes, uint length)
    {
        if (length != GroupMessage.Size)
        {
            GameLog.Notice("Received mis-sized invite message.");
            return;
        }

        RenderDisplayList? line = Chat.NewLogLine();
        GroupMessage message = GroupMessage.FromBytes(messageBytes);
        ChatId player = new(message.Client);

        bool AppendTextWithName(RenderDisplayList text)
        {
            RenderDisplayList? name = Chat.s_groupMembers!.FindName(player);
            if (name == null)
            {
                return false;
            }
            line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(text)));
            Chat.AppendNodes(line, name);
            return true;
        }

        bool shown = true;
        switch (message.Type)
        {
            case GroupMessageType.Invite:
            case GroupMessageType.Leave:
            case GroupMessageType.Join:
                GameLog.Notice("Received a group command on a client. This is illegal.");
                shown = false;
                break;

            case GroupMessageType.InviteSent:
                shown = AppendTextWithName(InviteSentText);
                break;

            case GroupMessageType.Invited:
            {
                bool listed = false;
                foreach (Chat.TradeRequest request in _requests)
                {
                    if (request.Requester == player && request.Ship == 0)
                    {
                        listed = true;
                        break;
                    }
                }
                if (listed)
                {
                    shown = false;
                    break;
                }
                Chat.TradeRequest invitation = new();
                invitation.Requester = player;
                invitation.Time = Chat.ChatTime();
                _requests.Add(invitation.Clone());
                ShowFirstRequest();
                RenderDisplayList? name = Chat.s_groupMembers!.FindName(player);
                if (name == null)
                {
                    shown = false;
                    break;
                }
                line!.Nodes.Add(new RdlEntry(new StyleNode(RichTextStyle.Notice)));
                line.Nodes.Add(new RdlEntry(new RdlReferenceNode(InvitedText)));
                Chat.AppendNodes(line, name);
                break;
            }

            case GroupMessageType.Joined:
                if (DropInvites())
                {
                    ShowFirstRequest();
                }
                GroupPlayers.Add(player);
                ShowFirstRequest();
                shown = AppendTextWithName(JoinedText);
                break;

            case GroupMessageType.MemberAdded:
                DropInvite(message.Client);
                GroupPlayers.Add(player);
                ShowFirstRequest();
                shown = AppendTextWithName(NewMemberText);
                break;

            case GroupMessageType.YouLeft:
                GroupPlayers.Clear();
                ShowFirstRequest();
                if (HudManeuvers.Instance != null)
                {
                    Ship? ship = Ship.Cast(Space.GetPlayer());
                    if (ship != null)
                    {
                        BehaviorManager? behavior = ship.GetBehaviorInterface();
                        if (behavior != null && behavior.CurrentBehavior == BehaviorTypes.Formation)
                        {
                            HudManeuvers.Instance.StartManeuver(BehaviorTypes.FreeFlight, false);
                        }
                    }
                }
                line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(LeftText)));
                break;

            case GroupMessageType.MemberLeft:
                GroupPlayers.Remove(player);
                ShowFirstRequest();
                shown = AppendTextWithName(MemberLeftText);
                break;

            case GroupMessageType.OnMission:
                if (message.Client == Player.ClientId)
                {
                    line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(OwnMissionText)));
                }
                else
                {
                    shown = AppendTextWithName(OnMissionText);
                }
                break;

            case GroupMessageType.InviteSelf:
                line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(InviteSelfText)));
                break;

            case GroupMessageType.InviteFull:
                line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(InviteFullText)));
                break;

            case GroupMessageType.InviteMember:
                shown = AppendTextWithName(InviteMemberText);
                break;

            case GroupMessageType.JoinSelf:
                line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(JoinSelfText)));
                break;

            case GroupMessageType.NotInvited:
                shown = AppendTextWithName(NotInvitedText);
                break;

            case GroupMessageType.JoinMember:
                shown = AppendTextWithName(JoinMemberText);
                break;

            case GroupMessageType.JoinFull:
                shown = AppendTextWithName(JoinFullText);
                break;

            case GroupMessageType.NotInGroup:
                line!.Nodes.Add(new RdlEntry(new RdlReferenceNode(NotInGroupText)));
                break;

            case GroupMessageType.MemberDied:
                shown = AppendTextWithName(MemberDiedText);
                break;

            default:
                shown = false;
                break;
        }

        if (!shown)
        {
            Chat.DropLogLine(line);
        }
        else if (Chat.s_chatLog != null)
        {
            Chat.s_chatLog.Rebuild();
        }
    }
}
