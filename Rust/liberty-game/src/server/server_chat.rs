use crate::common::BinaryRdlWriter;
use crate::common::ClientId;
use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RdlWriter;
use crate::common::RenderDisplayList;
use crate::common::RenderDisplayListBase;
use crate::common::StyleNode;
use crate::common::SystemId;
use crate::common::TextNode;
use crate::common::TextStyle;
use crate::server::ChatId;
use crate::server::ChatMessage;
use crate::server::CommandHandler;
use crate::server::GroupMessage;
use crate::server::GroupMessageType;
use crate::server::PlayerGroup;
use crate::server::ServerModule;
use crate::server::players::PlayerData;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_platform::Log;
use regex::Regex;
use std::cell::RefCell;
use std::collections::BTreeSet;
use std::rc::Rc;

thread_local! {
    static SERVER_CHAT_COMMANDS: RefCell<Vec<(Regex, CommandHandler)>> = RefCell::new(initial_commands());
}

fn initial_commands() -> Vec<(Regex, CommandHandler)> {
    let space = ServerChat::CHAT_SPACE;
    let rest = ServerChat::CHAT_REST;
    let commands: Vec<(String, CommandHandler)> = vec![
        (
            format!("^echo{}{}", space, rest),
            Rc::new(ServerChat::echo_command),
        ),
        (
            format!("^(invite|i){}{}", space, rest),
            Rc::new(ServerChat::invite_command),
        ),
        (
            format!("^(join|j){}{}", space, rest),
            Rc::new(ServerChat::join_command),
        ),
        (
            "^(leave|lv)".to_string(),
            Rc::new(ServerChat::leave_command),
        ),
        (
            format!("^(universe|u){}{}", space, rest),
            Rc::new(ServerChat::universe_command),
        ),
        (
            format!("^(system|s){}{}", space, rest),
            Rc::new(ServerChat::system_command),
        ),
        (
            format!("^(local|l){}{}", space, rest),
            Rc::new(ServerChat::local_command),
        ),
        (
            format!("^(group|g){}{}", space, rest),
            Rc::new(ServerChat::group_command),
        ),
    ];
    commands
        .into_iter()
        .map(|(pattern, handler)| (ServerChat::command(&pattern), handler))
        .collect()
}

fn dotnet_pattern(pattern: &str) -> String {
    pattern.replace(ServerChat::CHAT_SPACE, ServerChat::CHAT_SPACE_RUST)
}

pub struct ServerChat;

impl ServerChat {
    pub const MAXIMUM_TEXT_LENGTH: u32 = 1024;
    pub const CHAT_SPACE: &str = "[\\s\\u180E-[\\u0085\\u00A0\\uFEFF]]+";
    pub const CHAT_REST: &str = "([^\\n]*)";
    pub const CHAT_SPACE_RUST: &str = "[\\s\\x{180E}--[\\x{85}\\x{A0}\\x{FEFF}]]+";
    pub fn with_commands<R>(f: impl FnOnce(&RefCell<Vec<(Regex, CommandHandler)>>) -> R) -> R {
        SERVER_CHAT_COMMANDS.with(f)
    }
    pub fn encode_text(style: TextStyle, message: &str, size: &mut u32) -> bool {
        let list = RenderDisplayListBase::new_rc();
        list.nodes.borrow_mut().push(RdlEntry::new(
            &(StyleNode::new_new_style_id(style) as Rc<dyn RdlNode>),
        ));
        list.nodes.borrow_mut().push(RdlEntry::new(
            &(TextNode::new_new_text_length(message, -1) as Rc<dyn RdlNode>),
        ));
        let module = ServerModule::current();
        let mut command_buffer = module.command_buffer.borrow_mut();
        let length = command_buffer.len() as u32;
        let list: Rc<dyn RenderDisplayList> = list;
        BinaryRdlWriter::new().write_buffer(&list, &mut command_buffer, length, size)
    }
    pub fn invite(client: ClientId, target: ClientId, name: Option<&str>) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) || !module.players.is_logged_in(target) {
            return;
        }

        let player = module.players.get(client);
        let other = module.players.get(target);
        if !other.has_character()
            || name.is_some_and(|name| {
                !AsciiLowerCaseComparer::equals(name, &other.get_character_name())
            })
        {
            return;
        }

        let existing = player.group.borrow().clone();
        let group = match existing {
            Some(group) => group,
            None => {
                let group = PlayerGroup::new();
                group.add_member(client);
                group
            }
        };

        if player.client.get() == other.client.get() {
            Self::send_group_message(client, GroupMessageType::InviteSelf, player.get_client_id());
        } else if other.mission_id.get() != 0 {
            Self::send_group_message(
                player.get_client_id(),
                GroupMessageType::OnMission,
                other.get_client_id(),
            );
        } else if group.is_full() {
            Self::send_group_message(client, GroupMessageType::InviteFull, player.get_client_id());
        } else if group.is_member(other.client.get()) {
            Self::send_group_message(
                client,
                GroupMessageType::InviteMember,
                other.get_client_id(),
            );
        } else {
            group.add_invite(other.client.get());
            Self::send_group_message(client, GroupMessageType::InviteSent, other.get_client_id());
            Self::send_group_message(other.get_client_id(), GroupMessageType::Invited, client);
        }
    }
    pub fn join(client: ClientId, target: ClientId, name: Option<&str>) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) || !module.players.is_logged_in(target) {
            return;
        }

        let player = module.players.get(client);
        let other = module.players.get(target);
        if !other.has_character()
            || name.is_some_and(|name| {
                !AsciiLowerCaseComparer::equals(name, &other.get_character_name())
            })
        {
            return;
        }

        let group = other.group.borrow().clone();
        if player.client.get() == other.client.get() {
            Self::send_group_message(client, GroupMessageType::JoinSelf, player.get_client_id());
        } else if group
            .as_ref()
            .is_none_or(|group| !group.is_invited(player.client.get()))
        {
            Self::send_group_message(client, GroupMessageType::NotInvited, player.get_client_id());
        } else {
            let group = group.expect("The group exists.");
            if group.is_member(player.client.get()) {
                Self::send_group_message(
                    client,
                    GroupMessageType::JoinMember,
                    other.get_client_id(),
                );
            } else if player.mission_id.get() != 0 {
                Self::send_group_message(
                    player.get_client_id(),
                    GroupMessageType::OnMission,
                    player.get_client_id(),
                );
            } else if group.is_full() {
                Self::send_group_message(client, GroupMessageType::JoinFull, other.get_client_id());
            } else {
                let current = player.group.borrow().clone();
                if let Some(current) = current {
                    current.remove_member(player.client.get());
                }
                Self::send_group_message(
                    player.get_client_id(),
                    GroupMessageType::Joined,
                    other.get_client_id(),
                );
                group.add_member(player.client.get());
                group.remove_invite(player.client.get());
            }
        }
    }
    pub fn leave(client: ClientId) {
        let module = ServerModule::current();
        if !module.players.is_logged_in(client) {
            return;
        }

        let player = module.players.get(client);
        let group = player.group.borrow().clone();
        if let Some(group) = group {
            group.remove_member(player.client.get());
        } else {
            Self::send_group_message(
                player.get_client_id(),
                GroupMessageType::NotInGroup,
                player.get_client_id(),
            );
        }
    }
    pub fn handle_group_message(from: ChatId, size: u32, data: Option<&[u8]>) {
        if size != GroupMessage::SIZE as u32 {
            return;
        }

        let message = GroupMessage::from_bytes(data.unwrap_or(&[]));
        match message.r#type {
            GroupMessageType::Invite => Self::invite(from.client(), message.client, None),
            GroupMessageType::Leave => Self::leave(from.client()),
            GroupMessageType::Join => Self::join(from.client(), message.client, None),
            _ => {}
        }
    }
    pub fn find_character_client(message: &Rc<ChatMessage>, name: &str) -> ClientId {
        if message.sender.is_channel {
            return ClientId::none();
        }

        let module = ServerModule::current();
        let mut player = module.players.next_active_player(None);
        while let Some(current) = player {
            if current.has_character()
                && AsciiLowerCaseComparer::equals(name, &current.get_character_name())
            {
                return current.get_client_id();
            }
            player = module.players.next_active_player(Some(&current));
        }
        ClientId::none()
    }
    pub fn invite_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        if arguments.len() >= 3 {
            let target = Self::find_character_client(message, &arguments[2]);
            if target != ClientId::none() {
                Self::invite(message.sender.client(), target, Some(&arguments[2]));
            }
        }
    }
    pub fn join_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        if arguments.len() >= 3 {
            let target = Self::find_character_client(message, &arguments[2]);
            if target != ClientId::none() {
                Self::join(message.sender.client(), target, Some(&arguments[2]));
            }
        }
    }
    pub fn leave_command(message: &Rc<ChatMessage>, _arguments: &[String]) {
        if !message.sender.is_channel {
            Self::leave(message.sender.client());
        }
    }
    pub fn echo_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        let mut size = 0u32;
        if !Self::encode_text(
            TextStyle::Notice,
            if arguments.len() == 2 {
                &arguments[1]
            } else {
                "invalid argument count"
            },
            &mut size,
        ) {
            Log::notice("Failed to encode echo message.");
            return;
        }
        let module = ServerModule::current();
        let mut buffer = module.command_buffer.borrow().clone();
        module
            .chat_client()
            .dispatch_chat(message.sender, message.sender, size, Some(&mut buffer));
    }
    pub fn send_to_channel(
        message: &Rc<ChatMessage>,
        arguments: &[String],
        channel: ChatId,
        style: TextStyle,
    ) {
        if arguments.len() != 3 {
            return;
        }

        message.recipient.set(channel);
        let mut size = 0u32;
        if !Self::encode_text(style, &arguments[2], &mut size) {
            Log::notice("Failed to re-encode chat message.");
            return;
        }
        *message.rdl.borrow_mut() = Some(ServerModule::current().command_buffer.borrow().clone());
        message.size.set(size);
        message.changed.set(true);
    }
    pub fn universe_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        Self::send_to_channel(message, arguments, ChatId::universe(), TextStyle::Universe);
    }
    pub fn system_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        Self::send_to_channel(message, arguments, ChatId::system(), TextStyle::System);
    }
    pub fn local_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        Self::send_to_channel(message, arguments, ChatId::local(), TextStyle::Local);
    }
    pub fn group_command(message: &Rc<ChatMessage>, arguments: &[String]) {
        Self::send_to_channel(message, arguments, ChatId::group(), TextStyle::Group);
    }
    fn command(pattern: &str) -> Regex {
        Regex::new(&dotnet_pattern(pattern)).expect("The chat command pattern is valid.")
    }
    pub fn run_commands(message: &Rc<ChatMessage>, line: &str) -> bool {
        let commands = Self::with_commands(|cell| cell.borrow().clone());
        for index in (0..commands.len()).rev() {
            let (pattern, handler) = &commands[index];
            if let Some(captures) = pattern.captures(line) {
                let arguments: Vec<String> = (0..captures.len())
                    .map(|group| {
                        captures
                            .get(group)
                            .map_or(String::new(), |found| found.as_str().to_string())
                    })
                    .collect();
                handler(message, &arguments);
                return true;
            }
        }
        false
    }
    pub fn chat_to_universe(player: Option<&Rc<PlayerData>>, recipient: ChatId, size: u32) {
        if let Some(player) = player
            && player
                .account
                .borrow()
                .as_ref()
                .is_none_or(|account| !account.administrator.get())
        {
            Log::notice("Universe chat attempted from an account without the proper rights.");
            return;
        }

        let module = ServerModule::current();
        let mut other = module.players.next_active_player(None);
        while let Some(current) = other {
            let mut buffer = module.chat_buffer.borrow().clone();
            module.chat_client().dispatch_chat(
                ChatId::from(current.get_client_id()),
                recipient,
                size,
                Some(&mut buffer),
            );
            other = module.players.next_active_player(Some(&current));
        }
    }
    pub fn chat_to_system(
        player: Option<&Rc<PlayerData>>,
        system: Option<SystemId>,
        recipient: ChatId,
        size: u32,
    ) {
        if player.is_none() && system.is_none() {
            Log::notice("System chat attempted without a player or console system.");
            return;
        }

        let module = ServerModule::current();
        let mut other = module.players.next_active_player(None);
        while let Some(current) = other {
            if player.is_some_and(|player| current.system.get() == player.system.get())
                || Some(current.system.get()) == system
            {
                let mut buffer = module.chat_buffer.borrow().clone();
                module.chat_client().dispatch_chat(
                    ChatId::from(current.get_client_id()),
                    recipient,
                    size,
                    Some(&mut buffer),
                );
            }
            other = module.players.next_active_player(Some(&current));
        }
    }
    pub fn chat_to_local(
        player: Option<&Rc<PlayerData>>,
        client: ClientId,
        from: ChatId,
        recipient: ChatId,
        size: u32,
    ) {
        let Some(player) = player else {
            Log::notice("Local chat attempted from console.");
            return;
        };

        let module = ServerModule::current();
        let system = module
            .system_map
            .borrow()
            .get(&player.system.get())
            .cloned();
        if let Some(system) = system {
            let mut players = BTreeSet::new();
            system.get_known_players(client, &mut players);
            for known in players {
                let mut buffer = module.chat_buffer.borrow().clone();
                module.chat_client().dispatch_chat(
                    ChatId::from(known),
                    recipient,
                    size,
                    Some(&mut buffer),
                );
            }
        }

        let mut buffer = module.chat_buffer.borrow().clone();
        module
            .chat_client()
            .dispatch_chat(from, recipient, size, Some(&mut buffer));
    }
    pub fn chat_to_group(player: Option<&Rc<PlayerData>>, size: u32) {
        let group = player.and_then(|player| player.group.borrow().clone());
        if let Some(group) = group {
            let buffer = ServerModule::current().chat_buffer.borrow().clone();
            group.deliver_chat(size, Some(&buffer));
        } else {
            Log::notice("Console group chat attempted. Feature is not implemented.");
        }
    }
    pub fn chat_to_player(from: ChatId, recipient: ChatId, size: u32) {
        let module = ServerModule::current();
        if module.players.is_logged_in(recipient.client()) {
            let mut buffer = module.chat_buffer.borrow().clone();
            module
                .chat_client()
                .dispatch_chat(recipient, from, size, Some(&mut buffer));
        }
        let mut buffer = module.chat_buffer.borrow().clone();
        module
            .chat_client()
            .dispatch_chat(from, recipient, size, Some(&mut buffer));
    }
    pub fn send_group_message(recipient: ClientId, r#type: GroupMessageType, who: ClientId) {
        let mut bytes = GroupMessage {
            r#type,
            client: who,
        }
        .to_bytes();
        let length = bytes.len() as u32;
        ServerModule::current().chat_client().dispatch_chat(
            ChatId::from(recipient),
            ChatId::group_control(),
            length,
            Some(&mut bytes),
        );
    }
    pub fn send_group_message_to_all(r#type: GroupMessageType, who: ClientId) {
        let module = ServerModule::current();
        let mut player = module.players.next_active_player(None);
        while let Some(current) = player {
            Self::send_group_message(current.get_client_id(), r#type, who);
            player = module.players.next_active_player(Some(&current));
        }
    }
}
