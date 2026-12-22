use crate::ClientMain;
use crate::common::ResourceStrings;
use crate::flight::ClientObjectCast;
use crate::flight::ClientShip;
use crate::flight::HudManeuvers;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::flight::Space;
use crate::interface::ButtonControl;
use crate::interface::ButtonSpec;
use crate::interface::ControlNotification;
use crate::interface::IDataViewOwner;
use crate::interface::IWindowSetup;
use crate::interface::InterfaceColors;
use crate::interface::LinkTree;
use crate::interface::LinkTreeBase;
use crate::interface::RichTextAlignment;
use crate::interface::RichTextWindow;
use crate::interface::RichTextWireButtonControl;
use crate::interface::UserCommand;
use crate::interface::Window3D;
use crate::interface::Window3DBase;
use crate::interface::WindowCommand;
use crate::interface::WindowControl;
use crate::interface::WindowControlBase;
use crate::interface::WindowEvent;
use crate::interface::WindowManager;
use crate::interface::WireButtonSpec;
use crate::interface::window_control_delete;
use crate::interface::window_control_handle_command;
use crate::interface::window_control_handle_message;
use crate::interface::window3_d_setup;
use crate::interface::window3_d_update_disabled;
use crate::screens::Chat;
use crate::screens::ChatChatIdLess;
use crate::screens::ChatGroupMembers;
use crate::screens::ChatTradeRequest;
use crate::screens::GroupRequest;
use crate::screens::NeuroNet;
use crate::screens::NeuroNetMainButton;
use crate::screens::Player;
use crate::screens::add_node;
use crate::screens::append_style;
use crate::screens::create_window;
use crate::screens::current;
use crate::screens::justify_node;
use crate::screens::reference_node;
use crate::screens::same_object;
use crate::screens::show_node;
use crate::screens::size_to_model;
use crate::screens::style_node;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_game::common::ClientId;
use liberty_game::common::EquippedObject;
use liberty_game::common::ICommonObjectLink;
use liberty_game::common::ObjectId;
use liberty_game::common::ParagraphNode;
use liberty_game::common::RenderDisplayList;
use liberty_game::common::RenderDisplayListBase;
use liberty_game::common::Ship;
use liberty_game::common::SpaceObject;
use liberty_game::common::StringId;
use liberty_game::common::TextJustify;
use liberty_game::common::TextStyle;
use liberty_game::common::ai::BehaviorType;
use liberty_game::server::ChatId;
use liberty_game::server::GroupMessage;
use liberty_game::server::GroupMessageType;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeSet;
use std::rc::Rc;
use std::rc::Weak;

pub struct NeuroNetGroupControl {
    pub this: Weak<Self>,
    pub base: WindowControlBase,
    pub members: RefCell<Option<Rc<ChatGroupMembers>>>,
    pub members_changes_shown: Cell<i32>,
    pub request_client: Cell<ChatId>,
    pub request_ship: Cell<ObjectId>,
    pub group_players: RefCell<BTreeSet<ChatChatIdLess>>,
    pub requests: RefCell<Vec<ChatTradeRequest>>,
    pub leave_text: Rc<dyn RenderDisplayList>,
    pub invited_text: Rc<dyn RenderDisplayList>,
    pub trade_request_text: Rc<dyn RenderDisplayList>,
    pub accept_text: Rc<dyn RenderDisplayList>,
    pub decline_text: Rc<dyn RenderDisplayList>,
    pub accept_trade_text: Rc<dyn RenderDisplayList>,
    pub decline_trade_text: Rc<dyn RenderDisplayList>,
    pub no_request_text: Rc<dyn RenderDisplayList>,
    pub invite_sent_text: Rc<dyn RenderDisplayList>,
    pub joined_text: Rc<dyn RenderDisplayList>,
    pub new_member_text: Rc<dyn RenderDisplayList>,
    pub left_text: Rc<dyn RenderDisplayList>,
    pub member_left_text: Rc<dyn RenderDisplayList>,
    pub own_mission_text: Rc<dyn RenderDisplayList>,
    pub on_mission_text: Rc<dyn RenderDisplayList>,
    pub invite_self_text: Rc<dyn RenderDisplayList>,
    pub invite_full_text: Rc<dyn RenderDisplayList>,
    pub invite_member_text: Rc<dyn RenderDisplayList>,
    pub join_self_text: Rc<dyn RenderDisplayList>,
    pub not_invited_text: Rc<dyn RenderDisplayList>,
    pub join_member_text: Rc<dyn RenderDisplayList>,
    pub join_full_text: Rc<dyn RenderDisplayList>,
    pub not_in_group_text: Rc<dyn RenderDisplayList>,
    pub member_died_text: Rc<dyn RenderDisplayList>,
    pub title_text: Rc<dyn RenderDisplayList>,
    controls: RefCell<Option<Rc<NeuroNetGroupControlControlSet>>>,
}

impl NeuroNetGroupControl {
    pub const IDS_INVITED: StringId = StringId(393316);
    pub const IDS_TRADE_REQUEST: StringId = StringId(393327);
    pub const IDS_LEAVE_GROUP: StringId = StringId(393248);
    pub const IDS_ACCEPT: StringId = StringId(393235);
    pub const IDS_DECLINE: StringId = StringId(393242);
    pub const IDS_ACCEPT_TRADE: StringId = StringId(393236);
    pub const IDS_DECLINE_TRADE: StringId = StringId(393243);
    pub const IDS_NO_REQUEST: StringId = StringId(393325);
    pub const IDS_INVITE_SENT: StringId = StringId(393317);
    pub const IDS_JOINED: StringId = StringId(393319);
    pub const IDS_NEW_MEMBER: StringId = StringId(393318);
    pub const IDS_LEFT: StringId = StringId(393321);
    pub const IDS_MEMBER_LEFT: StringId = StringId(393320);
    pub const IDS_OWN_MISSION: StringId = StringId(393312);
    pub const IDS_ON_MISSION: StringId = StringId(393313);
    pub const IDS_INVITE_SELF: StringId = StringId(393307);
    pub const IDS_INVITE_FULL: StringId = StringId(393305);
    pub const IDS_INVITE_MEMBER: StringId = StringId(393306);
    pub const IDS_JOIN_SELF: StringId = StringId(393310);
    pub const IDS_NOT_INVITED: StringId = StringId(393314);
    pub const IDS_JOIN_MEMBER: StringId = StringId(393309);
    pub const IDS_JOIN_FULL: StringId = StringId(393308);
    pub const IDS_NOT_IN_GROUP: StringId = StringId(393311);
    pub const IDS_MEMBER_DIED: StringId = StringId(393297);
    pub const IDS_ATTENTION_REQUIRED: StringId = StringId(393234);
    pub fn new() -> Rc<Self> {
        let list = || -> Rc<dyn RenderDisplayList> { RenderDisplayListBase::new_rc() };
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: WindowControlBase::new(),
            members: RefCell::new(None),
            members_changes_shown: Cell::new(0),
            request_client: Cell::new(ChatId::console()),
            request_ship: Cell::new(ObjectId::none()),
            group_players: RefCell::new(BTreeSet::new()),
            requests: RefCell::new(Vec::new()),
            leave_text: list(),
            invited_text: list(),
            trade_request_text: list(),
            accept_text: list(),
            decline_text: list(),
            accept_trade_text: list(),
            decline_trade_text: list(),
            no_request_text: list(),
            invite_sent_text: list(),
            joined_text: list(),
            new_member_text: list(),
            left_text: list(),
            member_left_text: list(),
            own_mission_text: list(),
            on_mission_text: list(),
            invite_self_text: list(),
            invite_full_text: list(),
            invite_member_text: list(),
            join_self_text: list(),
            not_invited_text: list(),
            join_member_text: list(),
            join_full_text: list(),
            not_in_group_text: list(),
            member_died_text: list(),
            title_text: list(),
            controls: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_members(&self, value: Option<Rc<ChatGroupMembers>>) {
        *self.members.borrow_mut() = value;
        self.show_first_request();
    }
    fn controls(&self) -> Rc<NeuroNetGroupControlControlSet> {
        current(&self.controls).expect("The group window has no controls.")
    }
    fn finish_first_request(&self) {
        self.requests.borrow_mut().remove(0);
        self.show_first_request();
        if self.requests.borrow().is_empty() {
            NeuroNet::close_window();
        }
    }
    fn accept_request(&self) {
        let client = self.request_client.get();
        if client == ChatId::console() {
            return;
        }
        if self.request_ship.get() == ObjectId::none() {
            Chat::send_group_message(GroupMessageType::Join, client.client());
        } else {
            let player_ship = ObjectDatabase::find_by_id(Player::ship_id(), ObjectKind::Ship);
            let requesting_ship =
                ObjectDatabase::find_by_id(self.request_ship.get(), ObjectKind::Ship);
            if let (Some(player_ship), Some(requesting_ship)) = (player_ship, requesting_ship) {
                player_ship
                    .require_client::<ClientShip>()
                    .common_ship()
                    .set_target(Some(&(requesting_ship as Rc<dyn SpaceObject>)));
                ClientMain::server().request_trade(Player::client_id(), client.client());
            }
        }
        self.finish_first_request();
    }
    fn show_button(main_button_red: bool, request: GroupRequest) {
        if let Some(button) = NeuroNetMainButton::opened() {
            button.set_group_red(main_button_red);
            button.set_group_request(request);
        }
    }
    fn leave_formation() {
        let Some(maneuvers) = HudManeuvers::with_instance(current) else {
            return;
        };
        let ship = Ship::cast_i_common_object_link_2(
            Space::get_player()
                .map(|player| player as Rc<dyn ICommonObjectLink>)
                .as_ref(),
        );
        if let Some(behavior) = ship.and_then(|ship| ship.get_behavior_interface())
            && behavior.current_behavior.get() == BehaviorType::Formation
        {
            maneuvers.start_maneuver(BehaviorType::FreeFlight, false);
        }
    }
    fn receive_invitation(&self, line: &Rc<dyn RenderDisplayList>, player: ChatId) -> bool {
        if self
            .requests
            .borrow()
            .iter()
            .any(|request| request.requester == player && request.ship == ObjectId::none())
        {
            return false;
        }
        self.requests.borrow_mut().push(ChatTradeRequest {
            time: Chat::chat_time(),
            requester: player,
            ship: ObjectId::none(),
        });
        self.show_first_request();
        let Some(name) = Chat::required_members().find_name(player) else {
            return false;
        };
        append_style(line, TextStyle::Notice);
        add_node(line, reference_node(&self.invited_text));
        Chat::append_nodes(line, &name);
        true
    }
    fn texts(
        &self,
    ) -> [(
        &Rc<dyn RenderDisplayList>,
        TextStyle,
        StringId,
        &'static str,
    ); 25] {
        [
            (
                &self.invited_text,
                TextStyle::None,
                Self::IDS_INVITED,
                "DEBUG - You have received a group invitation from:",
            ),
            (
                &self.trade_request_text,
                TextStyle::None,
                Self::IDS_TRADE_REQUEST,
                "DEBUG - You have received a trade request from:",
            ),
            (
                &self.leave_text,
                TextStyle::Button,
                Self::IDS_LEAVE_GROUP,
                "DEBUG - Leave Group",
            ),
            (
                &self.accept_text,
                TextStyle::Button,
                Self::IDS_ACCEPT,
                "DEBUG - Accept",
            ),
            (
                &self.decline_text,
                TextStyle::Button,
                Self::IDS_DECLINE,
                "DEBUG - Decline",
            ),
            (
                &self.accept_trade_text,
                TextStyle::Button,
                Self::IDS_ACCEPT_TRADE,
                "DEBUG - Accept Trade",
            ),
            (
                &self.decline_trade_text,
                TextStyle::Button,
                Self::IDS_DECLINE_TRADE,
                "DEBUG - Decline Trade",
            ),
            (
                &self.no_request_text,
                TextStyle::Text,
                Self::IDS_NO_REQUEST,
                "DEBUG - There are no outstanding group invitations.",
            ),
            (
                &self.invite_sent_text,
                TextStyle::Notice,
                Self::IDS_INVITE_SENT,
                "DEBUG - Group invitation sent to:",
            ),
            (
                &self.joined_text,
                TextStyle::Notice,
                Self::IDS_JOINED,
                "DEBUG - You have joined into a group with:",
            ),
            (
                &self.new_member_text,
                TextStyle::Notice,
                Self::IDS_NEW_MEMBER,
                "DEBUG - New group member:",
            ),
            (
                &self.left_text,
                TextStyle::Notice,
                Self::IDS_LEFT,
                "DEBUG - You have left your group.",
            ),
            (
                &self.member_left_text,
                TextStyle::Notice,
                Self::IDS_MEMBER_LEFT,
                "DEBUG - A group member has left:",
            ),
            (
                &self.own_mission_text,
                TextStyle::Notice,
                Self::IDS_OWN_MISSION,
                "DEBUG - You must abort or complete your mission.",
            ),
            (
                &self.on_mission_text,
                TextStyle::Notice,
                Self::IDS_ON_MISSION,
                "DEBUG - A player failed to join your group due to already being involved in a mission: ",
            ),
            (
                &self.invite_self_text,
                TextStyle::Notice,
                Self::IDS_INVITE_SELF,
                "DEBUG - You cannot invite yourself to join a group.",
            ),
            (
                &self.invite_full_text,
                TextStyle::Notice,
                Self::IDS_INVITE_FULL,
                "DEBUG - Your group is full.",
            ),
            (
                &self.invite_member_text,
                TextStyle::Notice,
                Self::IDS_INVITE_MEMBER,
                "DEBUG - You cannot invite a player already in your group.",
            ),
            (
                &self.join_self_text,
                TextStyle::Notice,
                Self::IDS_JOIN_SELF,
                "DEBUG - You cannot join your own group.",
            ),
            (
                &self.not_invited_text,
                TextStyle::Notice,
                Self::IDS_NOT_INVITED,
                "DEBUG - You have not received an invitation to this group:",
            ),
            (
                &self.join_member_text,
                TextStyle::Notice,
                Self::IDS_JOIN_MEMBER,
                "DEBUG - You are already a member of this group:",
            ),
            (
                &self.join_full_text,
                TextStyle::Notice,
                Self::IDS_JOIN_FULL,
                "DEBUG - Sorry, but this group is now full:",
            ),
            (
                &self.not_in_group_text,
                TextStyle::Notice,
                Self::IDS_NOT_IN_GROUP,
                "DEBUG - You cannot leave your group because you are not in a group.",
            ),
            (
                &self.member_died_text,
                TextStyle::Notice,
                Self::IDS_MEMBER_DIED,
                "DEBUG - A player has died:",
            ),
            (
                &self.title_text,
                TextStyle::None,
                Self::IDS_ATTENTION_REQUIRED,
                "DEBUG - ATTENTION REQUIRED",
            ),
        ]
    }
    pub fn show_first_request(&self) {
        let first = self.requests.borrow().first().copied();
        let (client, ship) = first.map_or((ChatId::console(), ObjectId::none()), |request| {
            (request.requester, request.ship)
        });
        self.request_client.set(client);
        self.request_ship.set(ship);
        let controls = self.controls();
        let has_request = client != ChatId::console();
        let visible = self.window3_d_base().visible.get();
        controls
            .accept_button
            .window3_d_base()
            .active
            .set(has_request);
        controls
            .decline_button
            .window3_d_base()
            .active
            .set(has_request);
        let display = controls.request_display();
        display.clear();
        show_node(&display, justify_node(TextJustify::Center));
        show_node(&display, style_node(TextStyle::Text));
        if !has_request {
            show_node(&display, reference_node(&self.no_request_text));
            if !visible {
                Self::show_button(false, GroupRequest::None);
            }
        } else {
            let accept_label = controls.accept_button.required_rich_text();
            let decline_label = controls.decline_button.required_rich_text();
            accept_label.clear();
            decline_label.clear();
            let (text, accept, decline) = if ship == ObjectId::none() {
                (&self.invited_text, &self.accept_text, &self.decline_text)
            } else {
                (
                    &self.trade_request_text,
                    &self.accept_trade_text,
                    &self.decline_trade_text,
                )
            };
            show_node(&display, reference_node(text));
            show_node(&accept_label, reference_node(accept));
            show_node(&decline_label, reference_node(decline));
            show_node(&display, ParagraphNode::new());
            show_node(&display, justify_node(TextJustify::Center));
            show_node(&display, style_node(TextStyle::PlayerName));
            if let Some(name) = current(&self.members).and_then(|members| members.find_name(client))
            {
                display.append(&name);
            }
            if !visible {
                Self::show_button(
                    true,
                    if ship == ObjectId::none() {
                        GroupRequest::Group
                    } else {
                        GroupRequest::Trade
                    },
                );
            }
        }
        controls
            .leave_button
            .window3_d_base()
            .active
            .set(!self.group_players.borrow().is_empty());
    }
    pub fn add_trade_request(&self, ship: ObjectId) {
        if self
            .requests
            .borrow()
            .iter()
            .any(|request| request.from(ship))
        {
            return;
        }
        let requester = ObjectDatabase::find_by_id(ship, ObjectKind::Ship)
            .map_or_else(ChatId::new, |ship| ChatId::new_client(ship.owner_player()));
        self.requests.borrow_mut().push(ChatTradeRequest {
            time: Chat::chat_time(),
            requester,
            ship,
        });
        self.show_first_request();
        let line = Chat::new_log_line();
        if let Some(name) = Chat::required_members().find_name(requester) {
            append_style(&line, TextStyle::Notice);
            add_node(&line, reference_node(&self.trade_request_text));
            Chat::append_nodes(&line, &name);
            Chat::rebuild_log();
        } else {
            Chat::drop_log_line(&line);
        }
    }
    pub fn drop_invites(&self) -> bool {
        let mut requests = self.requests.borrow_mut();
        let count = requests.len();
        requests.retain(|request| {
            request.ship != ObjectId::none() || request.requester == ChatId::console()
        });
        requests.len() != count
    }
    pub fn drop_invite(&self, player: ClientId) {
        let id = ChatId::new_client(player);
        if id == ChatId::console() {
            return;
        }
        let index = self
            .requests
            .borrow()
            .iter()
            .position(|request| request.ship == ObjectId::none() && request.requester == id);
        if let Some(index) = index {
            self.requests.borrow_mut().remove(index);
            self.show_first_request();
        }
    }
    pub fn reset(&self) {
        self.group_players.borrow_mut().clear();
        self.requests.borrow_mut().clear();
        self.show_first_request();
    }
    pub fn receive(&self, message_bytes: &[u8], length: u32) {
        if length != GroupMessage::SIZE as u32 {
            Log::notice("Received mis-sized invite message.");
            return;
        }
        let line = Chat::new_log_line();
        let message = GroupMessage::from_bytes(message_bytes);
        let player = ChatId::new_client(message.client);
        #[cfg(feature = "testing")]
        crate::test::MeetRoute::on_group_message(message.r#type, message.client);

        let append_text = |text: &Rc<dyn RenderDisplayList>| {
            add_node(&line, reference_node(text));
            true
        };
        let append_text_with_name = |text: &Rc<dyn RenderDisplayList>| {
            let Some(name) = Chat::required_members().find_name(player) else {
                return false;
            };
            append_text(text);
            Chat::append_nodes(&line, &name);
            true
        };
        let shown = match message.r#type {
            GroupMessageType::Invite | GroupMessageType::Leave | GroupMessageType::Join => {
                Log::notice("Received a group command on a client. This is illegal.");
                false
            }
            GroupMessageType::InviteSent => append_text_with_name(&self.invite_sent_text),
            GroupMessageType::Invited => self.receive_invitation(&line, player),
            GroupMessageType::Joined => {
                if self.drop_invites() {
                    self.show_first_request();
                }
                self.group_players
                    .borrow_mut()
                    .insert(ChatChatIdLess(player));
                self.show_first_request();
                append_text_with_name(&self.joined_text)
            }
            GroupMessageType::MemberAdded => {
                self.drop_invite(message.client);
                self.group_players
                    .borrow_mut()
                    .insert(ChatChatIdLess(player));
                self.show_first_request();
                append_text_with_name(&self.new_member_text)
            }
            GroupMessageType::YouLeft => {
                self.group_players.borrow_mut().clear();
                self.show_first_request();
                Self::leave_formation();
                append_text(&self.left_text)
            }
            GroupMessageType::MemberLeft => {
                self.group_players
                    .borrow_mut()
                    .remove(&ChatChatIdLess(player));
                self.show_first_request();
                append_text_with_name(&self.member_left_text)
            }
            GroupMessageType::OnMission => {
                if message.client == Player::client_id() {
                    append_text(&self.own_mission_text)
                } else {
                    append_text_with_name(&self.on_mission_text)
                }
            }
            GroupMessageType::InviteSelf => append_text(&self.invite_self_text),
            GroupMessageType::InviteFull => append_text(&self.invite_full_text),
            GroupMessageType::InviteMember => append_text_with_name(&self.invite_member_text),
            GroupMessageType::JoinSelf => append_text(&self.join_self_text),
            GroupMessageType::NotInvited => append_text_with_name(&self.not_invited_text),
            GroupMessageType::JoinMember => append_text_with_name(&self.join_member_text),
            GroupMessageType::JoinFull => append_text_with_name(&self.join_full_text),
            GroupMessageType::NotInGroup => append_text(&self.not_in_group_text),
            GroupMessageType::MemberDied => append_text_with_name(&self.member_died_text),
            _ => false,
        };
        if shown {
            Chat::rebuild_log();
        } else {
            Chat::drop_log_line(&line);
        }
    }
}

impl LinkTree<dyn Window3D> for NeuroNetGroupControl {
    fn link_tree_base(&self) -> &LinkTreeBase<dyn Window3D> {
        &self.base.base.base
    }
    fn link_tree_rc(&self) -> Rc<dyn LinkTree<dyn Window3D>> {
        self.rc()
    }
}

impl Window3D for NeuroNetGroupControl {
    fn window3_d_base(&self) -> &Window3DBase {
        &self.base.base
    }
    fn window3_d_rc(&self) -> Rc<dyn Window3D> {
        self.rc()
    }
    fn delete(&self) {
        if same_object(Chat::group_control().as_ref(), Some(&self.rc())) {
            Chat::clear_group_control();
        }
        for (text, ..) in self.texts() {
            text.delete();
        }
        window_control_delete(self);
    }
    fn as_control(&self) -> Option<Rc<dyn WindowControl>> {
        crate::interface::window_control_as_control(self)
    }
    fn hit_test(&self, mouse: Vector) -> bool {
        crate::interface::window_control_hit_test(self, mouse)
    }
    fn move_to(&self, position: Vector) {
        crate::interface::window_control_move_to(self, position)
    }
    fn turn_to(&self, orientation: Matrix3) {
        crate::interface::window_control_turn_to(self, orientation)
    }
    fn setup(
        &self,
        parent: Option<&Rc<dyn Window3D>>,
        _setup: Option<&Rc<dyn IWindowSetup>>,
    ) -> bool {
        if !window3_d_setup(self, parent, None) {
            return false;
        }
        self.base.offset.set(Vector::new(0.0, 0.052, 0.0));
        self.set_model(
            "Interface\\intro\\objects\\MULTI_attentionreq'd.cmp".to_string(),
            None,
        );
        for (text, style, ids, fallback) in self.texts() {
            Chat::read_text(text, style, ids, fallback);
        }
        let controls = NeuroNetGroupControlControlSet::new(&self.rc());
        *self.controls.borrow_mut() = Some(controls.clone());
        controls.leave_button.show();
        controls.accept_button.show();
        controls.decline_button.show();
        if let Some(members) = Chat::group_members() {
            self.set_members(Some(members));
        }
        self.show_first_request();
        self.request_client.set(ChatId::console());
        self.request_ship.set(ObjectId::none());
        size_to_model(self);
        true
    }
    fn on_close(&self) {
        crate::interface::window_control_on_close(self)
    }
    fn update(&self) {
        if let Some(members) = current(&self.members)
            && self.members_changes_shown.get() != members.change_count.get()
        {
            self.members_changes_shown.set(members.change_count.get());
            self.show_first_request();
        }
        self.update_own();
    }
    fn update_disabled(&self) {
        if self.members.borrow().is_some() && !self.window3_d_base().visible.get() {
            let mut dropped = false;
            let now = Chat::chat_time();
            loop {
                let first = self.requests.borrow().first().copied();
                let Some(request) = first.filter(|request| {
                    now.wrapping_sub(request.time) > Chat::REQUEST_TIMEOUT_MILLISECONDS
                }) else {
                    break;
                };
                if request.requester != ChatId::console() && request.ship != ObjectId::none() {
                    ClientMain::server()
                        .stop_trade_request(Player::client_id(), request.requester.client());
                }
                self.requests.borrow_mut().remove(0);
                dropped = true;
            }
            if dropped {
                self.show_first_request();
            }
        }
        window3_d_update_disabled(self);
    }
    fn on_mouse_button(&self, mouse_event: &Rc<WindowEvent>) -> bool {
        crate::interface::window_control_on_mouse_button(self, mouse_event)
    }
    fn handle_command(
        &self,
        command: WindowCommand,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        match command {
            WindowCommand::Show => {
                if let Some(parent) = self.window3_d_base().parent() {
                    self.move_to(parent.window3_d_base().transform.get().translation);
                }
                self.show_first_request();
                true
            }
            WindowCommand::Hide => {
                if self.window3_d_base().parent().is_some() {
                    WindowManager::set_parent(Some(&self.window3_d_rc()), None);
                }
                self.hide();
                self.show_first_request();
                true
            }
            _ => window_control_handle_command(self, command, sender, value),
        }
    }
    fn draw(&self) {
        crate::interface::window_control_draw(self)
    }
}

impl WindowControl for NeuroNetGroupControl {
    fn window_control_base(&self) -> &WindowControlBase {
        &self.base
    }
    fn window_control_rc(&self) -> Rc<dyn WindowControl> {
        self.rc()
    }
    fn handle_message(
        &self,
        message: ControlNotification,
        sender: Option<&Rc<dyn WindowControl>>,
        value: i32,
    ) -> bool {
        if message == ControlNotification::Clicked {
            let controls = self.controls();
            if same_object(sender, Some(&controls.accept_button)) {
                self.accept_request();
                return false;
            }
            if same_object(sender, Some(&controls.decline_button)) {
                let client = self.request_client.get();
                if client != ChatId::console() {
                    if self.request_ship.get() != ObjectId::none() {
                        ClientMain::server()
                            .stop_trade_request(Player::client_id(), client.client());
                    }
                    self.finish_first_request();
                }
            } else if same_object(sender, Some(&controls.leave_button)) {
                Chat::send_group_message(GroupMessageType::Leave, Player::client_id());
                return false;
            } else if same_object(sender, Some(&controls.close_button)) {
                NeuroNet::close_window();
            }
        }
        window_control_handle_message(self, message, sender, value)
    }
}

impl IDataViewOwner for NeuroNetGroupControl {}

pub struct NeuroNetGroupControlControlSet {
    pub this: Weak<Self>,
    pub accept_button: Rc<RichTextWireButtonControl>,
    pub decline_button: Rc<RichTextWireButtonControl>,
    pub leave_button: Rc<RichTextWireButtonControl>,
    pub close_button: Rc<dyn ButtonControl>,
    request_display: Option<Rc<dyn RichTextWindow>>,
}

impl NeuroNetGroupControlControlSet {
    pub fn new(window: &Rc<NeuroNetGroupControl>) -> Rc<Self> {
        let request_display = create_window::<dyn RichTextWindow>(
            "RequestDisplay",
            "RichTextWin",
            Some(&window.window3_d_rc()),
            None,
        );
        if let Some(display) = &request_display {
            display.set_position(Vector::new(Chat::REQUEST_X, Chat::REQUEST_Y, 0.0));
            display.set_size(Chat::REQUEST_WIDTH, Chat::REQUEST_HEIGHT);
            display.set_auto_scroll_bar(true);
            display.set_outline_color(InterfaceColors::light_blue_alpha());
            display.set_vertical_align(RichTextAlignment::Center);
            let base = display.base_rich_text_window_base();
            base.tip.text_id.set(Chat::IDS_TIP_REQUEST);
            base.has_tip.set(true);
        }
        let make_button =
            |name: &str, position: Vector, tip: StringId, text: &Rc<dyn RenderDisplayList>| {
                let button = window.create_rich_text_button(
                    Some(name),
                    WireButtonSpec {
                        sound: Some("ui_select_item"),
                        position,
                        size: Chat::GROUP_BUTTON_SIZE,
                        white: false,
                        tool_tip: tip,
                        command: UserCommand::None,
                        sides: None,
                    },
                    StringId::None,
                );
                show_node(&button.required_rich_text(), reference_node(text));
                button
            };
        let accept_button = make_button(
            "BtnAccept",
            Chat::ACCEPT_POSITION,
            Chat::IDS_TIP_ACCEPT,
            &window.accept_text,
        );
        let decline_button = make_button(
            "BtnDecline",
            Chat::DECLINE_POSITION,
            Chat::IDS_TIP_DECLINE,
            &window.decline_text,
        );
        let leave_button = make_button(
            "BtnLeave",
            Chat::LEAVE_POSITION,
            Chat::IDS_TIP_LEAVE,
            &window.leave_text,
        );
        let close_button = window.create_button_control(
            Some("BtnClose"),
            ButtonSpec {
                model: Some("Interface\\NeuroNet\\Inventory\\X.3db"),
                toggled_model: None,
                sound: Some("ui_select_item"),
                event_name: None,
                offset: Vector::new(0.23, 0.23, 0.0),
                hardpoint: None,
                size: Vector::new(0.02, 0.02, 0.0),
                no_mesh_render: false,
                no_color_change: false,
                tool_tip: ResourceStrings::IDS_CLOSE,
                toggled_tool_tip: StringId::None,
            },
            UserCommand::None,
        );
        let title_position = Vector::new(
            Chat::REQUEST_X,
            Chat::ATTENTION_TITLE_HEIGHT + Chat::REQUEST_Y,
            0.0,
        );
        let attention_title = window.create_rich_text(
            Some("AttentionTitle"),
            Chat::REQUEST_WIDTH,
            Chat::ATTENTION_TITLE_HEIGHT,
            title_position,
            false,
        );
        show_node(&attention_title, style_node(TextStyle::Text));
        show_node(&attention_title, style_node(TextStyle::Title));
        show_node(&attention_title, reference_node(&window.title_text));
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            accept_button,
            decline_button,
            leave_button,
            close_button,
            request_display,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn request_display(&self) -> Rc<dyn RichTextWindow> {
        self.request_display
            .clone()
            .expect("The group window has no request text.")
    }
}
