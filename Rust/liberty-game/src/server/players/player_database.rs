use crate::Arrays;
use crate::GameRandom;
use crate::Text;
use crate::common::ClientId;
use crate::common::GamePaths;
use crate::common::ISave;
use crate::common::ObjectId;
use crate::common::PlayerAccount;
use crate::common::SystemId;
use crate::content::Story;
use crate::server::ControllerMessage;
use crate::server::Controllers;
use crate::server::FixedField;
use crate::server::IServer;
use crate::server::LoginRequest;
use crate::server::LoginResponseCode;
use crate::server::NewCharacterRequest;
use crate::server::Pause;
use crate::server::Saves;
use crate::server::ServerModule;
use crate::server::ServerReport;
use crate::server::SessionSettings;
use crate::server::TradeResult;
use crate::server::bases::BaseDatabase;
use crate::server::messages::LogoutMessage;
use crate::server::messages::SystemExitMessage;
use crate::server::players::Account;
use crate::server::players::ListKind;
use crate::server::players::PlayerData;
use crate::server::players::PlayerFiles;
use crate::server::players::SaveGameWriter;
use crate::server::players::exe_folder;
use crate::server::space::ServerSpace;
use indexmap::IndexMap;
use liberty_files::DataFolder;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
use liberty_files::text::AsciiLowerCaseComparer;
use liberty_files::text::AsciiLowerCaseKey;
use liberty_platform::Log;
use liberty_platform::latin1_bytes;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PlayerDatabase {
    pub this: Weak<Self>,
    pub slots: RefCell<Vec<Rc<PlayerData>>>,
    pub max_players: Cell<u32>,
    pub server_id: Cell<u32>,
    pub create_accounts: Cell<bool>,
    pub multiple_characters: Cell<bool>,
    pub server_account: Rc<PlayerAccount>,
    pub message_of_the_day: RefCell<String>,
    pub accounts_by_character_file: RefCell<IndexMap<AsciiLowerCaseKey, Rc<Account>>>,
    pub accounts: RefCell<IndexMap<AsciiLowerCaseKey, Rc<Account>>>,
}

impl PlayerDatabase {
    pub const CHEAT_MESSAGE_MAX_LENGTH: i32 = 79;
    pub const MAX_CHARACTERS: u32 = 5;
    pub const ACCOUNTS_CONFIG: &str = "accounts";
    pub const ACCOUNTS_CONFIG_EXTENSION: &str = "cfg";
    pub const ACCOUNT_STRING_SIZE: i32 = 36;
    const FREEPLAY_BASE: &str = "Li01_01_Base";
    const FREEPLAY_SHIP: &str = "ge_fighter";
    const FREEPLAY_LOADOUT: &str = "msn_playerloadout";
    const FREEPLAY_DROPPED_KEYS: [&str; 6] = [
        "system",
        "pos",
        "rotate",
        "ship_archetype",
        "equip",
        "cargo",
    ];
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            slots: RefCell::new(Vec::new()),
            max_players: Cell::new(0),
            server_id: Cell::new(0),
            create_accounts: Cell::new(false),
            multiple_characters: Cell::new(false),
            server_account: PlayerAccount::new(),
            message_of_the_day: RefCell::new(String::new()),
            accounts_by_character_file: RefCell::new(IndexMap::new()),
            accounts: RefCell::new(IndexMap::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get(&self, client: ClientId) -> Rc<PlayerData> {
        self.slots.borrow()[client.slot() as usize].clone()
    }
    pub fn is_logged_in(&self, client: ClientId) -> bool {
        if client == ClientId::none() {
            return false;
        }
        let index = client.slot();
        if index >= self.max_players.get() {
            return false;
        }
        if self.slots.borrow()[index as usize].client.get() == ClientId::none() {
            return false;
        }
        true
    }
    pub fn is_logged_in_ship_owner(&self, client: ClientId, ship: ObjectId) -> bool {
        if self.is_logged_in(client) {
            if self.get(client).ship.get() != ship {
                return false;
            }
            return true;
        }
        false
    }
    pub fn get_server_id(&self) -> u32 {
        self.server_id.get()
    }
    pub fn get_server_signature(&self) -> Option<String> {
        self.server_account.get_account_name_signature_string()
    }
    pub fn get_message_of_the_day(&self) -> String {
        self.message_of_the_day.borrow().clone()
    }
    pub fn client_ids(&self) -> Vec<ClientId> {
        (0..self.max_players.get())
            .map(ClientId::from_slot)
            .collect()
    }
    pub fn read_character_name(&self, file: &str) -> String {
        let text = PlayerFiles::read_save_game(file);
        if let Some(text) = text {
            let mut ini = IniReader::new();
            ini.open_text(&text);
            while ini.read_header() {
                if !ini.is_header("Player") {
                    continue;
                }
                let mut comment_depth = 0;
                while ini.read_value() {
                    if ini.is_value("/*") {
                        comment_depth += 1;
                    } else if ini.is_value("*/") {
                        comment_depth -= 1;
                    }
                    if comment_depth <= 0 && ini.is_value("name") {
                        return PlayerFiles::hex_to_text(&ini.value());
                    }
                }
            }
        }
        String::new()
    }
    pub fn create_restart_file(&self, directory: Option<&str>, story: bool) -> bool {
        let path = PlayerFiles::make_path(
            directory,
            Some(PlayerFiles::start_name(story)),
            Some(PlayerFiles::FILE_EXTENSION),
        );
        let Some(writer) = SaveGameWriter::open(&path) else {
            Log::warning(&format!("Failed to open '{}' for writing.", path));
            return false;
        };
        let file = FileSystem::join(&exe_folder(), "NewPlayer.fl");
        let Some(player) = PlayerFiles::read_save_game(&file) else {
            Log::warning(&format!("Failed to open '{}' for reading.", file));
            writer.close();
            PlayerFiles::delete_file(&path);
            return false;
        };
        let player_end = player
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(player.len());
        if story {
            writer.write_data(&player, player_end as i32);
        } else {
            Self::write_freeplay_player(&writer, &player[..player_end]);
        }
        let initial_world = ServerModule::current().initial_world.borrow().clone();
        let file = PlayerFiles::make_path(Some(&DataFolder::root()), Some(&initial_world), None);
        let world = match FileSystem::read_all_bytes(&file) {
            Ok(mut bytes) => PlayerFiles::text_mode_bytes(&mut bytes),
            Err(_) => {
                Log::warning(&format!("Failed to open '{}' for reading.", file));
                writer.close();
                PlayerFiles::delete_file(&path);
                return false;
            }
        };
        writer.write_data(&world, world.len() as i32);
        writer.close();
        true
    }
    fn write_freeplay_player(writer: &Rc<SaveGameWriter>, player: &[u8]) {
        let mut ini = IniReader::new();
        ini.open_text(player);
        while ini.read_header() {
            if ini.is_header(Story::KEY_STORY_INFO) {
                continue;
            }
            let is_player = ini.is_header("Player");
            let is_mission_player = ini.is_header("mPlayer");
            writer.write_header(Some(ini.header()));
            if is_player {
                writer.write_string(Some("base"), Some(Self::FREEPLAY_BASE));
                writer.write_string(Some("story"), Some("false"));
                writer.write_string(Some("ship_archetype"), Some(Self::FREEPLAY_SHIP));
                PlayerData::write_loadout(writer, Self::FREEPLAY_LOADOUT);
            }
            while ini.read_value() {
                let dropped = if is_player {
                    Self::FREEPLAY_DROPPED_KEYS
                        .iter()
                        .any(|key| ini.is_value(key))
                } else {
                    is_mission_player && ini.is_value("locked_gate")
                };
                if !dropped {
                    writer.write_line(Some(&ini.line()));
                }
            }
        }
        writer.write_line(None);
    }
    pub fn free(&self) {
        let slots = self.slots.borrow().clone();
        for player in slots.iter().rev() {
            player.delete();
        }
        self.slots.borrow_mut().clear();
        self.max_players.set(0);
    }
    pub fn initialize(&self, max_players: u32, create_accounts: bool, multiple_characters: bool) {
        self.create_accounts.set(create_accounts);
        self.multiple_characters.set(multiple_characters);
        self.max_players.set(max_players);
        *self.slots.borrow_mut() = Arrays::new_make(max_players as i32, &mut || PlayerData::new());
        let accounts_path = PlayerFiles::get_accounts_path();
        if SessionSettings::current().saves == Saves::Slots {
            return;
        }
        GamePaths::create_directory(&accounts_path);
        let file = PlayerFiles::make_path(
            Some(&accounts_path),
            Some(Self::ACCOUNTS_CONFIG),
            Some(Self::ACCOUNTS_CONFIG_EXTENSION),
        );
        let config_size = 2 * size_of::<u32>() + 2 * Self::ACCOUNT_STRING_SIZE as usize;
        loop {
            let mut read = vec![0u8; config_size];
            let mut opened = true;
            match FileSystem::read_all_bytes(&file) {
                Ok(bytes) => {
                    let length = bytes.len().min(read.len());
                    read[..length].copy_from_slice(&bytes[..length]);
                }
                Err(_) => opened = false,
            }
            if !opened {
                GameRandom::seed((liberty_platform::clock::tick_count() as i32) ^ process_id());
                let magic = Self::random_u_int32();
                let first = Self::random_u_int32();
                let second = Self::random_u_int32();
                self.server_id.set(first ^ second);
                self.server_account.generate_account(Some("SERVER"));
                let mut config = vec![0u8; config_size];
                config[0..4].copy_from_slice(&magic.to_le_bytes());
                config[4..8].copy_from_slice(&self.server_id.get().to_le_bytes());
                let name = Self::account_string_bytes(
                    self.server_account.get_account_name_string().as_deref(),
                );
                config[8..8 + Self::ACCOUNT_STRING_SIZE as usize].copy_from_slice(&name);
                let signature = Self::account_string_bytes(
                    self.server_account
                        .get_account_name_signature_string()
                        .as_deref(),
                );
                config[8 + Self::ACCOUNT_STRING_SIZE as usize..].copy_from_slice(&signature);
                if FileSystem::write_all_bytes(&file, &config).is_err() {
                    Log::error(&format!("cannot create {}", file));
                    break;
                }
                continue;
            }
            self.server_id
                .set(u32::from_le_bytes([read[4], read[5], read[6], read[7]]));
            let size = Self::ACCOUNT_STRING_SIZE as usize;
            let name = Self::account_string(&read[8..8 + size]);
            let signature = Self::account_string(&read[8 + size..8 + 2 * size]);
            self.server_account
                .load_account_from_strings(&name, &signature);
            if self.server_account.verify_account() {
                break;
            }
            PlayerFiles::delete_file(&file);
        }
        GameRandom::seed(liberty_platform::clock::tick_count() as i32);
        for folder in
            PlayerFiles::list_folder(Some(&accounts_path), Some("*"), None, ListKind::Folders)
        {
            let directory = PlayerFiles::make_path(Some(&accounts_path), Some(&folder), None);
            let account = Account::new();
            account.initialize_from_folder(Some(&directory));
            let account_name = account.name.borrow().clone();
            self.accounts
                .borrow_mut()
                .insert(AsciiLowerCaseKey::new(&account_name), account.clone());
            for listed in PlayerFiles::list_folder(
                Some(&directory),
                Some("*"),
                Some(PlayerFiles::FILE_EXTENSION),
                ListKind::All,
            ) {
                let character_file = PlayerFiles::ascii_lower(&listed);
                self.accounts_by_character_file
                    .borrow_mut()
                    .insert(AsciiLowerCaseKey::new(&character_file), account.clone());
                let name = self.read_character_name(&PlayerFiles::make_path(
                    Some(&directory),
                    Some(&character_file),
                    None,
                ));
                if !name.is_empty() {
                    account.characters.borrow_mut().push(name);
                }
            }
        }
        Self::load_cheat_message();
    }
    pub fn build_local_user_directory(&self) {
        if SessionSettings::current().saves == Saves::Accounts {
            GamePaths::create_directory(&PlayerFiles::get_accounts_path());
        }
    }
    pub fn make_local_user_path(&self, file_name: &str) -> String {
        format!("{}\\{}", PlayerFiles::get_accounts_path(), file_name)
    }
    pub fn create_account(&self, name: &mut String) -> bool {
        let directory = PlayerFiles::get_account_path(name);
        if FileSystem::exists(&directory) {
            return false;
        }
        GamePaths::create_directory(&directory);
        if !FileSystem::exists(&directory) {
            return false;
        }
        let bytes = Text::to_utf16(&PlayerFiles::scramble(name, PlayerFiles::NAME_KEY));
        if FileSystem::write_all_bytes(
            &PlayerFiles::make_path(Some(&directory), Some("name"), None),
            &bytes,
        )
        .is_err()
        {
            self.delete_account(name);
            return false;
        }
        if SessionSettings::current().saves == Saves::Accounts {
            ServerReport::log(&format!("Create account {} \"{}\"\n", name, directory));
        }
        let created = Account::new();
        created.initialize_from_folder(Some(&directory));
        let created_name = created.name.borrow().clone();
        self.accounts
            .borrow_mut()
            .insert(AsciiLowerCaseKey::new(&created_name), created);
        true
    }
    pub fn delete_account(&self, name: &mut String) {
        let account = self.find_account_from_name(name);
        if let Some(account) = &account {
            account.force_logout();
        }
        let directory = PlayerFiles::get_account_path(name);
        for entry in PlayerFiles::list_folder(Some(&directory), Some("*"), None, ListKind::Files) {
            PlayerFiles::delete_file(&PlayerFiles::make_path(
                Some(&directory),
                Some(&entry),
                None,
            ));
        }
        let _ = FileSystem::delete_directory(&directory, false);
        if SessionSettings::current().saves == Saves::Accounts {
            ServerReport::log(&format!("Delete account {} \"{}\"\n", name, directory));
        }
        if let Some(account) = account {
            let characters = account.characters.borrow().clone();
            for character in characters {
                self.accounts_by_character_file
                    .borrow_mut()
                    .shift_remove(&AsciiLowerCaseKey::new(&PlayerFiles::get_character_file(
                        "", &character,
                    )));
            }
            self.accounts
                .borrow_mut()
                .shift_remove(&AsciiLowerCaseKey::new(name));
            account.delete();
        }
    }
    pub fn find_account_from_name(&self, name: &mut str) -> Option<Rc<Account>> {
        self.accounts
            .borrow()
            .get(&AsciiLowerCaseKey::new(name))
            .cloned()
    }
    pub fn find_account_from_character_id(&self, file_name: &mut str) -> Option<Rc<Account>> {
        self.accounts_by_character_file
            .borrow()
            .get(&AsciiLowerCaseKey::new(file_name))
            .cloned()
    }
    pub fn delete_character_from_id(&self, file_name: &mut str) {
        let account = self.find_account_from_character_id(file_name);
        if let Some(account) = account {
            account.delete_character_from_id(file_name);
        }
        self.accounts_by_character_file
            .borrow_mut()
            .shift_remove(&AsciiLowerCaseKey::new(file_name));
    }
    pub fn login(&self, request: &Rc<LoginRequest>, client: ClientId) -> LoginResponseCode {
        let mut player = self.next_active_player(None);
        while let Some(current) = player {
            let account = request.account.borrow().clone();
            if !self.multiple_characters.get()
                && AsciiLowerCaseComparer::equals(&current.account_name.borrow(), &account)
            {
                return LoginResponseCode::InUse;
            }
            player = self.next_active_player(Some(&current));
        }
        self.load_user_data(request, client)
    }
    pub fn active_count(&self) -> i32 {
        self.slots
            .borrow()
            .iter()
            .filter(|player| player.client.get() != ClientId::none())
            .count() as i32
    }
    pub fn paused(&self) -> bool {
        SessionSettings::current().pause == Pause::Solo
            && self.active_count() == 1
            && self
                .next_active_player(None)
                .is_some_and(|player| player.paused.get())
    }
    pub fn next_active_player(&self, player: Option<&Rc<PlayerData>>) -> Option<Rc<PlayerData>> {
        let slots = self.slots.borrow().clone();
        let mut next = match player {
            None => 0,
            Some(player) => slots
                .iter()
                .position(|slot| Rc::ptr_eq(slot, player))
                .map_or(0, |index| index + 1),
        };
        while next < slots.len() {
            if slots[next].client.get() != ClientId::none() {
                return Some(slots[next].clone());
            }
            next += 1;
        }
        None
    }
    fn load_user_data(&self, request: &Rc<LoginRequest>, client: ClientId) -> LoginResponseCode {
        let account = request.account.borrow().clone();
        let directory = PlayerFiles::get_account_path(&account);
        if !FileSystem::exists(&directory)
            && (!request.new_account.get() || !self.create_requested_account(request))
        {
            return LoginResponseCode::NoPlayer;
        }
        if SessionSettings::current().saves == Saves::Accounts {
            let name = PlayerFiles::read_account_name_file(&PlayerFiles::make_path(
                Some(&directory),
                Some("name"),
                None,
            ));
            if name.as_deref() != Some(account.as_str()) {
                return LoginResponseCode::NoPlayer;
            }
        }
        let player = self.get(client);
        player.load(Some(directory), request, client)
    }
    fn create_requested_account(&self, request: &Rc<LoginRequest>) -> bool {
        let account = request.account.borrow().clone();
        let directory = PlayerFiles::get_account_path(&account);
        if SessionSettings::current().saves == Saves::Slots {
            if !FileSystem::exists(&directory) {
                GamePaths::create_directory(&directory);
            }
            return self.create_restart_file(Some(&directory), true);
        }
        if self.create_accounts.get() {
            let mut name = account;
            return self.create_account(&mut name);
        }
        false
    }
    pub fn create_new_character(
        &self,
        request: &Rc<NewCharacterRequest>,
        client: ClientId,
    ) -> bool {
        let name = request.name.borrow().clone();
        let mut id = PlayerFiles::get_character_file("", &name);
        if self.find_account_from_character_id(&mut id).is_some() {
            return false;
        }
        let player = self.get(client);
        let account = player.account.borrow().clone();
        if let Some(account) = &account
            && account.characters.borrow().len() as u32 >= Self::MAX_CHARACTERS
        {
            return true;
        }
        if !player.create_character(request) {
            return false;
        }
        if let Some(account) = account {
            account.characters.borrow_mut().push(name);
            self.accounts_by_character_file
                .borrow_mut()
                .insert(AsciiLowerCaseKey::new(&id), account);
        }
        true
    }
    pub fn cleanup(&self, client: ClientId) {
        let player = self.get(client);
        ServerSpace::remove_client(client);
        BaseDatabase::remove_client_from_base(client);
        if player.system.get().is_valid() {
            let message = SystemExitMessage::new();
            message.system.set(player.system.get());
            message.to_system.set(SystemId::none());
            message.client.set(client);
            Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        }
        if player.trade_offer.borrow().is_some() {
            ServerModule::current()
                .server
                .terminate_trade(client, TradeResult::Ended);
        }
    }
    pub fn logout(&self, client: ClientId) {
        let player = self.get(client);
        if SessionSettings::current().saves == Saves::Accounts {
            player.save();
        }
        self.cleanup(client);
        let message = LogoutMessage::new();
        message.base.client.set(client);
        Controllers::send_to_all(&(message as Rc<dyn ControllerMessage>));
        let group = player.group.borrow().clone();
        if let Some(group) = group {
            group.handle_client_logout(client);
        }
        if player.has_character() {
            for other in self.client_ids() {
                if other != client && self.is_logged_in(other) {
                    ServerModule::current()
                        .client()
                        .player_is_leaving_server(other, client);
                }
            }
        }
        let mut account_name = player.account_name.borrow().clone();
        let account = self.find_account_from_name(&mut account_name);
        if let Some(account) = account
            && SessionSettings::current().saves == Saves::Accounts
        {
            ServerReport::log(&format!(
                "Logout on account {} (\"{}\")\n",
                account_name,
                account.id.borrow()
            ));
        }
        player.clear();
    }
    pub fn logout_all(&self) {
        while let Some(player) = self.next_active_player(None) {
            self.logout(player.client.get());
        }
    }
    pub fn get_active_character_name(&self, client: ClientId) -> Option<String> {
        if self.is_logged_in(client) {
            let player = self.get(client);
            if player.has_character() {
                return Some(player.get_character_name());
            }
        }
        None
    }
    pub fn set_message_of_the_day(&self, text: &mut str) {
        *self.message_of_the_day.borrow_mut() = text.to_owned();
        for client in self.client_ids() {
            if self.is_logged_in(client) {
                ServerModule::current()
                    .client()
                    .send_message_of_the_day(client, text.to_owned());
            }
        }
    }
    pub fn get_group_id(&self, client: ClientId) -> u32 {
        if self.is_logged_in(client) {
            let group = self.get(client).group.borrow().clone();
            if let Some(group) = group {
                return group.get_id();
            }
        }
        0
    }
    pub fn send_group_id(&self, client: ClientId, group: u32) {
        for recipient in self.client_ids() {
            if self.is_logged_in(recipient) {
                ServerModule::current()
                    .client()
                    .send_player_group(recipient, client, group);
            }
        }
    }
    pub fn send_system_id(&self, client: ClientId, system: SystemId) {
        for recipient in self.client_ids() {
            if self.is_logged_in(recipient) {
                ServerModule::current()
                    .client()
                    .send_player_system(recipient, client, system);
            }
        }
    }
    pub fn load_cheat_message() {
        if SessionSettings::current().saves == Saves::Slots {
            return;
        }
        let path = FileSystem::join(&exe_folder(), "CheatMessage.txt");
        let Ok(bytes) = FileSystem::read_all_bytes(&path) else {
            return;
        };
        let text = Text::from_utf16(&bytes);
        if !text.is_empty() {
            *ServerModule::current().cheat_message.borrow_mut() =
                FixedField::text(&text, Self::CHEAT_MESSAGE_MAX_LENGTH);
        }
    }
    pub fn random_u_int32() -> u32 {
        let high = (GameRandom::next(1 << 16) as u32) << 16;
        high | GameRandom::next(1 << 16) as u32
    }
    pub fn account_string_bytes(text: Option<&str>) -> Vec<u8> {
        let mut bytes = vec![0u8; Self::ACCOUNT_STRING_SIZE as usize];
        let ansi: Vec<u8> = latin1_bytes(text.unwrap_or(""));
        let length = ansi.len().min(bytes.len());
        bytes[..length].copy_from_slice(&ansi[..length]);
        bytes
    }
    pub fn account_string(bytes: &[u8]) -> String {
        let end = bytes
            .iter()
            .position(|&byte| byte == 0)
            .unwrap_or(bytes.len());
        bytes[..end].iter().map(|&byte| byte as char).collect()
    }
}

#[cfg(not(target_arch = "wasm32"))]
fn process_id() -> i32 {
    std::process::id() as i32
}

#[cfg(target_arch = "wasm32")]
fn process_id() -> i32 {
    0
}
