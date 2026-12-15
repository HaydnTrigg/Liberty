using System;
using System.Collections.Generic;
using Liberty.Client.Common;
using Liberty.Client.Flight;
using Liberty.Client.Interface;
using Liberty.Game.Common;
using Liberty.Game.Common.Ai;

namespace Liberty.Client.Screens;

public class NeuroNetGroupControl : WindowControl
{
    internal Chat.GroupMembers? _members;
    public int MembersChangesShown;
    public ChatId RequestClient = new();
    public ObjectId RequestShip;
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

    public NeuroNetGroupControl()
    {
        _members = null;
        MembersChangesShown = 0;
        RequestClient = ChatId.Console;
        RequestShip = ObjectId.None;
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

    private ControlSet Controls { get => field ?? throw new InvalidOperationException("The group window has no controls."); set; }

    public override bool Setup(Window3D? parent, IWindowSetup? setup)
    {
        if (!base.Setup(parent, null))
        {
            return false;
        }
        Offset = new Vector(0.0f, 0.052f, 0.0f);
        SetModel("Interface\\intro\\objects\\MULTI_attentionreq'd.cmp", null);

        Chat.ReadText(InvitedText, TextStyle.None, IdsInvited, "DEBUG - You have received a group invitation from:");
        Chat.ReadText(TradeRequestText, TextStyle.None, IdsTradeRequest, "DEBUG - You have received a trade request from:");
        Chat.ReadText(LeaveText, TextStyle.Button, IdsLeaveGroup, "DEBUG - Leave Group");
        Chat.ReadText(AcceptText, TextStyle.Button, IdsAccept, "DEBUG - Accept");
        Chat.ReadText(DeclineText, TextStyle.Button, IdsDecline, "DEBUG - Decline");
        Chat.ReadText(AcceptTradeText, TextStyle.Button, IdsAcceptTrade, "DEBUG - Accept Trade");
        Chat.ReadText(DeclineTradeText, TextStyle.Button, IdsDeclineTrade, "DEBUG - Decline Trade");
        Chat.ReadText(NoRequestText, TextStyle.Text, IdsNoRequest, "DEBUG - There are no outstanding group invitations.");
        Chat.ReadText(InviteSentText, TextStyle.Notice, IdsInviteSent, "DEBUG - Group invitation sent to:");
        Chat.ReadText(JoinedText, TextStyle.Notice, IdsJoined, "DEBUG - You have joined into a group with:");
        Chat.ReadText(NewMemberText, TextStyle.Notice, IdsNewMember, "DEBUG - New group member:");
        Chat.ReadText(LeftText, TextStyle.Notice, IdsLeft, "DEBUG - You have left your group.");
        Chat.ReadText(MemberLeftText, TextStyle.Notice, IdsMemberLeft, "DEBUG - A group member has left:");
        Chat.ReadText(OwnMissionText, TextStyle.Notice, IdsOwnMission, "DEBUG - You must abort or complete your mission.");
        Chat.ReadText(OnMissionText, TextStyle.Notice, IdsOnMission,
            "DEBUG - A player failed to join your group due to already being involved in a mission: ");
        Chat.ReadText(InviteSelfText, TextStyle.Notice, IdsInviteSelf, "DEBUG - You cannot invite yourself to join a group.");
        Chat.ReadText(InviteFullText, TextStyle.Notice, IdsInviteFull, "DEBUG - Your group is full.");
        Chat.ReadText(InviteMemberText, TextStyle.Notice, IdsInviteMember,
            "DEBUG - You cannot invite a player already in your group.");
        Chat.ReadText(JoinSelfText, TextStyle.Notice, IdsJoinSelf, "DEBUG - You cannot join your own group.");
        Chat.ReadText(NotInvitedText, TextStyle.Notice, IdsNotInvited,
            "DEBUG - You have not received an invitation to this group:");
        Chat.ReadText(JoinMemberText, TextStyle.Notice, IdsJoinMember, "DEBUG - You are already a member of this group:");
        Chat.ReadText(JoinFullText, TextStyle.Notice, IdsJoinFull, "DEBUG - Sorry, but this group is now full:");
        Chat.ReadText(NotInGroupText, TextStyle.Notice, IdsNotInGroup,
            "DEBUG - You cannot leave your group because you are not in a group.");
        Chat.ReadText(MemberDiedText, TextStyle.Notice, IdsMemberDied, "DEBUG - A player has died:");
        Chat.ReadText(TitleText, TextStyle.None, IdsAttentionRequired, "DEBUG - ATTENTION REQUIRED");

        Controls = new ControlSet(this);
        Controls.LeaveButton.Show();
        Controls.AcceptButton.Show();
        Controls.DeclineButton.Show();
        if (Chat.s_groupMembers != null)
        {
            SetMembers(Chat.s_groupMembers);
        }
        ShowFirstRequest();
        RequestClient = ChatId.Console;
        RequestShip = ObjectId.None;
        Size.Set(Object);
        return true;
    }

    public override bool HandleCommand(WindowCommand command, WindowControl? sender, int value)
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
                if (request.Requester != ChatId.Console && request.Ship != ObjectId.None)
                {
                    ClientMain.Server.StopTradeRequest(request.Requester.Client);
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

    public override bool HandleMessage(ControlNotification message, WindowControl? sender, int value)
    {
        if (message == ControlNotification.Clicked)
        {
            if (sender == Controls.AcceptButton)
            {
                if (RequestClient != ChatId.Console)
                {
                    if (RequestShip == ObjectId.None)
                    {
                        Chat.SendGroupMessage(GroupMessageType.Join, RequestClient.Client);
                    }
                    else
                    {
                        ClientGameObject? playerShip = ObjectDatabase.FindById(Player.ShipId, ObjectKind.Ship);
                        ClientGameObject? requestingShip = ObjectDatabase.FindById(RequestShip, ObjectKind.Ship);
                        if (playerShip != null && requestingShip != null)
                        {
                            ((ClientShip)playerShip).CommonShip().SetTarget(requestingShip);
                            ClientMain.Server.RequestTrade(Player.ClientId, RequestClient.Client);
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
            if (sender == Controls.DeclineButton)
            {
                if (RequestClient != ChatId.Console)
                {
                    if (RequestShip != ObjectId.None)
                    {
                        ClientMain.Server.StopTradeRequest(RequestClient.Client);
                    }
                    _requests.RemoveAt(0);
                    ShowFirstRequest();
                    if (_requests.Count == 0)
                    {
                        NeuroNet.CloseWindow();
                    }
                }
            }
            else if (sender == Controls.LeaveButton)
            {
                Chat.SendGroupMessage(GroupMessageType.Leave, Player.ClientId);
                return false;
            }
            else if (sender == Controls.CloseButton)
            {
                NeuroNet.CloseWindow();
            }
        }
        return base.HandleMessage(message, sender, value);
    }

    public void ShowFirstRequest()
    {
        RequestClient = ChatId.Console;
        RequestShip = ObjectId.None;
        if (_requests.Count != 0)
        {
            RequestClient = _requests[0].Requester;
            RequestShip = _requests[0].Ship;
        }
        if (RequestClient == ChatId.Console)
        {
            Controls.AcceptButton.Active = false;
            Controls.DeclineButton.Active = false;
            Controls.RequestDisplay.Clear();
            Controls.RequestDisplay.Append(new JustifyNode(TextJustify.Center));
            Controls.RequestDisplay.Append(new StyleNode(TextStyle.Text));
            Controls.RequestDisplay.Append(new RdlReferenceNode(NoRequestText));
            if (NeuroNetMainButton.Opened != null && !Visible)
            {
                NeuroNetMainButton.Opened.SetGroupRed(false);
                NeuroNetMainButton.Opened.SetGroupRequest(GroupRequest.None);
            }
        }
        else
        {
            Controls.AcceptButton.Active = true;
            Controls.DeclineButton.Active = true;
            Controls.RequestDisplay.Clear();
            Controls.RequestDisplay.Append(new JustifyNode(TextJustify.Center));
            Controls.RequestDisplay.Append(new StyleNode(TextStyle.Text));
            RichTextWindow acceptLabel = Controls.AcceptButton.RequiredRichText;
            RichTextWindow declineLabel = Controls.DeclineButton.RequiredRichText;
            acceptLabel.Clear();
            declineLabel.Clear();
            if (RequestShip == ObjectId.None)
            {
                Controls.RequestDisplay.Append(new RdlReferenceNode(InvitedText));
                acceptLabel.Append(new RdlReferenceNode(AcceptText));
                declineLabel.Append(new RdlReferenceNode(DeclineText));
            }
            else
            {
                Controls.RequestDisplay.Append(new RdlReferenceNode(TradeRequestText));
                acceptLabel.Append(new RdlReferenceNode(AcceptTradeText));
                declineLabel.Append(new RdlReferenceNode(DeclineTradeText));
            }
            Controls.RequestDisplay.Append(new ParagraphNode());
            Controls.RequestDisplay.Append(new JustifyNode(TextJustify.Center));
            Controls.RequestDisplay.Append(new StyleNode(TextStyle.PlayerName));
            if (_members != null)
            {
                RenderDisplayList? name = _members.FindName(RequestClient);
                if (name != null)
                {
                    Controls.RequestDisplay.Append(name);
                }
            }
            if (NeuroNetMainButton.Opened != null && !Visible)
            {
                NeuroNetMainButton.Opened.SetGroupRed(true);
                NeuroNetMainButton.Opened.SetGroupRequest(RequestShip == ObjectId.None ? GroupRequest.Group : GroupRequest.Trade);
            }
        }
        Controls.LeaveButton.Active = GroupPlayers.Count != 0;
    }

    public void AddTradeRequest(ObjectId ship)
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
        ClientGameObject? requestingShip = ObjectDatabase.FindById(ship, ObjectKind.Ship);
        if (requestingShip != null)
        {
            newRequest.Requester = new ChatId(requestingShip.OwnerPlayer());
        }
        newRequest.Time = Chat.ChatTime();
        _requests.Add(newRequest.Clone());
        ShowFirstRequest();

        RenderDisplayList line = Chat.NewLogLine();
        RenderDisplayList? name = Chat.RequiredMembers.FindName(newRequest.Requester);
        if (name != null)
        {
            line.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Notice)));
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
        return _requests.RemoveAll(request => request.Ship == ObjectId.None && request.Requester != ChatId.Console) != 0;
    }

    public void DropInvite(ClientId player)
    {
        ChatId id = new(player);
        if (id == ChatId.Console)
        {
            return;
        }
        int index = _requests.FindIndex(request => request.Ship == ObjectId.None && request.Requester == id);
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

        RenderDisplayList line = Chat.NewLogLine();
        GroupMessage message = GroupMessage.FromBytes(messageBytes);
        ChatId player = new(message.Client);

        bool AppendTextWithName(RenderDisplayList text)
        {
            RenderDisplayList? name = Chat.RequiredMembers.FindName(player);
            if (name == null)
            {
                return false;
            }
            line.Nodes.Add(new RdlEntry(new RdlReferenceNode(text)));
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
                    if (request.Requester == player && request.Ship == ObjectId.None)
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
                RenderDisplayList? name = Chat.RequiredMembers.FindName(player);
                if (name == null)
                {
                    shown = false;
                    break;
                }
                line.Nodes.Add(new RdlEntry(new StyleNode(TextStyle.Notice)));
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
                        if (behavior != null && behavior.CurrentBehavior == BehaviorType.Formation)
                        {
                            HudManeuvers.Instance.StartManeuver(BehaviorType.FreeFlight, false);
                        }
                    }
                }
                line.Nodes.Add(new RdlEntry(new RdlReferenceNode(LeftText)));
                break;

            case GroupMessageType.MemberLeft:
                GroupPlayers.Remove(player);
                ShowFirstRequest();
                shown = AppendTextWithName(MemberLeftText);
                break;

            case GroupMessageType.OnMission:
                if (message.Client == Player.ClientId)
                {
                    line.Nodes.Add(new RdlEntry(new RdlReferenceNode(OwnMissionText)));
                }
                else
                {
                    shown = AppendTextWithName(OnMissionText);
                }
                break;

            case GroupMessageType.InviteSelf:
                line.Nodes.Add(new RdlEntry(new RdlReferenceNode(InviteSelfText)));
                break;

            case GroupMessageType.InviteFull:
                line.Nodes.Add(new RdlEntry(new RdlReferenceNode(InviteFullText)));
                break;

            case GroupMessageType.InviteMember:
                shown = AppendTextWithName(InviteMemberText);
                break;

            case GroupMessageType.JoinSelf:
                line.Nodes.Add(new RdlEntry(new RdlReferenceNode(JoinSelfText)));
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
                line.Nodes.Add(new RdlEntry(new RdlReferenceNode(NotInGroupText)));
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

    internal const StringId IdsInvited = (StringId)0x60064;
    internal const StringId IdsTradeRequest = (StringId)0x6006F;
    internal const StringId IdsLeaveGroup = (StringId)0x60020;
    internal const StringId IdsAccept = (StringId)0x60013;
    internal const StringId IdsDecline = (StringId)0x6001A;
    internal const StringId IdsAcceptTrade = (StringId)0x60014;
    internal const StringId IdsDeclineTrade = (StringId)0x6001B;
    internal const StringId IdsNoRequest = (StringId)0x6006D;
    internal const StringId IdsInviteSent = (StringId)0x60065;
    internal const StringId IdsJoined = (StringId)0x60067;
    internal const StringId IdsNewMember = (StringId)0x60066;
    internal const StringId IdsLeft = (StringId)0x60069;
    internal const StringId IdsMemberLeft = (StringId)0x60068;
    internal const StringId IdsOwnMission = (StringId)0x60060;
    internal const StringId IdsOnMission = (StringId)0x60061;
    internal const StringId IdsInviteSelf = (StringId)0x6005B;
    internal const StringId IdsInviteFull = (StringId)0x60059;
    internal const StringId IdsInviteMember = (StringId)0x6005A;
    internal const StringId IdsJoinSelf = (StringId)0x6005E;
    internal const StringId IdsNotInvited = (StringId)0x60062;
    internal const StringId IdsJoinMember = (StringId)0x6005D;
    internal const StringId IdsJoinFull = (StringId)0x6005C;
    internal const StringId IdsNotInGroup = (StringId)0x6005F;
    internal const StringId IdsMemberDied = (StringId)0x60051;
    internal const StringId IdsAttentionRequired = (StringId)0x60012;

    private sealed class ControlSet
    {
        public readonly RichTextWireButtonControl AcceptButton;
        public readonly RichTextWireButtonControl DeclineButton;
        public readonly RichTextWireButtonControl LeaveButton;
        public readonly ButtonControl CloseButton;
        private readonly RichTextWindow? _requestDisplay;
        public RichTextWindow RequestDisplay => _requestDisplay ?? throw new InvalidOperationException("The group window has no request text.");

        public ControlSet(NeuroNetGroupControl window)
        {
            _requestDisplay = (RichTextWindow?)WindowManager.CreateWindow("RequestDisplay", "RichTextWin", window, null);
            if (_requestDisplay != null)
            {
                _requestDisplay.SetPosition(new Vector(Chat.RequestX, Chat.RequestY, 0.0f));
                _requestDisplay.SetSize(Chat.RequestWidth, Chat.RequestHeight);
                _requestDisplay.SetAutoScrollBar(true);
                _requestDisplay.SetOutlineColor(InterfaceColors.LightBlueAlpha);
                _requestDisplay.SetVerticalAlign(RichTextAlignment.Center);
                _requestDisplay.Tip.TextId = Chat.IdsTipRequest;
                _requestDisplay.SetHasTip(true);
            }
            AcceptButton = window.CreateRichTextButton("BtnAccept", "ui_select_item", Chat.s_acceptPosition, Chat.s_groupButtonSize, false,
                Chat.IdsTipAccept, StringId.None, UserCommand.None);
            AcceptButton.RequiredRichText.Append(new RdlReferenceNode(window.AcceptText));
            DeclineButton = window.CreateRichTextButton("BtnDecline", "ui_select_item", Chat.s_declinePosition, Chat.s_groupButtonSize, false,
                Chat.IdsTipDecline, StringId.None, UserCommand.None);
            DeclineButton.RequiredRichText.Append(new RdlReferenceNode(window.DeclineText));
            LeaveButton = window.CreateRichTextButton("BtnLeave", "ui_select_item", Chat.s_leavePosition, Chat.s_groupButtonSize, false,
                Chat.IdsTipLeave, StringId.None, UserCommand.None);
            LeaveButton.RequiredRichText.Append(new RdlReferenceNode(window.LeaveText));
            CloseButton = window.CreateButtonControl("BtnClose", "Interface\\NeuroNet\\Inventory\\X.3db", null,
                "ui_select_item", null, new Vector(0.23f, 0.23f, 0.0f), null, new Vector(0.02f, 0.02f, 0.0f), false, false, ResourceStrings.IdsClose, StringId.None, UserCommand.None);
            RichTextWindow attentionTitle = window.CreateRichText("AttentionTitle", Chat.RequestWidth, Chat.AttentionTitleHeight,
                new Vector(Chat.RequestX, Chat.AttentionTitleHeight + Chat.RequestY, 0.0f), false);
            attentionTitle.Append(new StyleNode(TextStyle.Text));
            attentionTitle.Append(new StyleNode(TextStyle.Title));
            attentionTitle.Append(new RdlReferenceNode(window.TitleText));
        }
    }
}
