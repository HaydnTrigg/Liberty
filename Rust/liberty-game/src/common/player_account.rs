use crate::MD5Hash;
use indexmap::IndexMap;
use liberty_files::file_systems::FileSystem;
use liberty_files::ini::IniReader;
#[cfg(not(target_arch = "wasm32"))]
use liberty_network::Guid;
#[cfg(target_arch = "wasm32")]
use liberty_platform::DotNetRandom;
use liberty_platform::UserFolder;
use liberty_platform::UserFolders;
use liberty_platform::latin1_bytes;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PlayerAccount {
    pub this: Weak<Self>,
    pub account_name: RefCell<Option<Rc<MD5Hash>>>,
    pub account_name_signature: RefCell<Option<Rc<MD5Hash>>>,
}

impl PlayerAccount {
    pub const REGISTRY_KEY_NAME: &str = "Software\\Microsoft\\Microsoft Games\\Freelancer\\Liberty";
    pub const KEY_TEXT_LENGTH: i32 = 35;
    pub const KEY_CHECK_LENGTH: i32 = 4;
    const REGISTRY_TEXT_CAPACITY: i32 = 1024;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            account_name: RefCell::new(Default::default()),
            account_name_signature: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn toss_hashes(&self) {
        *self.account_name.borrow_mut() = None;
        *self.account_name_signature.borrow_mut() = None;
    }
    pub fn load_account_from_strings(&self, name: &str, signature: &str) {
        self.toss_hashes();
        let account_name = MD5Hash::new();
        let account_name_signature = MD5Hash::new();
        *self.account_name.borrow_mut() = Some(account_name.clone());
        *self.account_name_signature.borrow_mut() = Some(account_name_signature.clone());
        account_name.from_string(name);
        account_name_signature.from_string(signature);
    }
    pub fn load_account(&self) -> bool {
        self.toss_hashes();
        let account_name = MD5Hash::new();
        let account_name_signature = MD5Hash::new();
        *self.account_name.borrow_mut() = Some(account_name.clone());
        *self.account_name_signature.borrow_mut() = Some(account_name_signature.clone());
        if PlayerAccount::read_store().is_none() {
            return false;
        }
        if let Some(name_text) = PlayerAccount::query_string(
            PlayerAccount::REGISTRY_KEY_NAME,
            "MPAccountName",
            PlayerAccount::REGISTRY_TEXT_CAPACITY,
        ) {
            account_name.from_string(&name_text);
        }
        if let Some(signature_text) = PlayerAccount::query_string(
            PlayerAccount::REGISTRY_KEY_NAME,
            "MPAccountNameSig",
            PlayerAccount::REGISTRY_TEXT_CAPACITY,
        ) {
            account_name_signature.from_string(&signature_text);
        }
        true
    }
    pub fn exists() -> bool {
        let account = PlayerAccount::new();
        account.load_account() && account.verify_account()
    }
    pub fn generate_account(&self, salt: Option<&str>) {
        self.toss_hashes();
        let account_name = MD5Hash::new();
        let account_name_signature = MD5Hash::new();
        *self.account_name.borrow_mut() = Some(account_name.clone());
        *self.account_name_signature.borrow_mut() = Some(account_name_signature.clone());
        if !PlayerAccount::add_machine_data(&account_name) {
            self.toss_hashes();
            return;
        }
        if let Some(salt) = salt {
            PlayerAccount::add_string(&account_name, salt);
        }
        account_name.compute_value();
        PlayerAccount::add_string(&account_name_signature, &account_name.as_string());
        account_name_signature.compute_value();
    }
    pub fn verify_account(&self) -> bool {
        let account_name = self.account_name.borrow().clone();
        let account_name_signature = self.account_name_signature.borrow().clone();
        let (Some(account_name), Some(account_name_signature)) =
            (account_name, account_name_signature)
        else {
            return false;
        };
        let hash = MD5Hash::new();
        PlayerAccount::add_string(&hash, &account_name.as_string());
        hash.compute_value();
        account_name_signature.has_same_state(&hash)
    }
    pub fn get_account_name_string(&self) -> Option<String> {
        Some(
            self.account_name
                .borrow()
                .as_ref()
                .map(|hash| hash.as_string())
                .unwrap_or_default(),
        )
    }
    pub fn get_account_name_signature_string(&self) -> Option<String> {
        Some(
            self.account_name_signature
                .borrow()
                .as_ref()
                .map(|hash| hash.as_string())
                .unwrap_or_default(),
        )
    }
    pub fn get_server_signature(&self, server: &str) -> String {
        let Some(account_name_signature) = self.account_name_signature.borrow().clone() else {
            return String::new();
        };
        let hash = MD5Hash::new();
        hash.from_string(server);
        hash.xor_reversed(&account_name_signature);
        hash.as_string()
    }
    pub fn generate_text_key(key: &mut String) -> bool {
        let machine_hash = MD5Hash::new();
        if !PlayerAccount::add_machine_data(&machine_hash) {
            return false;
        }
        machine_hash.compute_value();
        *key = PlayerAccount::text_key_from(&machine_hash.as_string());
        true
    }
    pub fn text_key_from(raw_key: &str) -> String {
        let check_hash = MD5Hash::new();
        PlayerAccount::add_string(&check_hash, raw_key);
        check_hash.compute_value();
        let mut key = raw_key.to_string();
        key.push('-');
        let hash: Vec<char> = check_hash.as_string().chars().collect();
        key.extend(&hash[hash.len() - PlayerAccount::KEY_CHECK_LENGTH as usize..]);
        key
    }
    pub fn text_key() -> Option<String> {
        PlayerAccount::read_store()?
            .get(PlayerAccount::TEXT_KEY_NAME)
            .cloned()
    }
    #[cfg(not(target_arch = "wasm32"))]
    pub fn export_text_key(key: &str) -> Option<String> {
        let path = PlayerAccount::export_path()?;
        FileSystem::replace_all_bytes(&path, key.as_bytes()).ok()?;
        Some(path)
    }
    #[cfg(target_arch = "wasm32")]
    pub fn export_text_key(key: &str) -> Option<String> {
        liberty_platform::web::download(PlayerAccount::EXPORT_FILE_NAME, key.as_bytes());
        Some(PlayerAccount::EXPORT_FILE_NAME.to_string())
    }
    pub fn set_text_key(key: &mut str) -> bool {
        if !PlayerAccount::is_key_valid(key) {
            return false;
        }
        let mut store = PlayerAccount::read_store().unwrap_or_default();
        store.insert(PlayerAccount::TEXT_KEY_NAME.to_string(), key.to_owned());
        let name = MD5Hash::new();
        PlayerAccount::add_string(&name, key);
        name.compute_value();
        let name_string = name.as_string();
        store.insert("MPAccountName".to_string(), name_string.clone());
        let signature = MD5Hash::new();
        PlayerAccount::add_string(&signature, &name_string);
        signature.compute_value();
        store.insert("MPAccountNameSig".to_string(), signature.as_string());
        PlayerAccount::write_store(&store)
    }
    pub fn is_key_valid(key: &str) -> bool {
        let units: Vec<u16> = key.encode_utf16().collect();
        if units.len() as i32
            != PlayerAccount::KEY_TEXT_LENGTH + 1 + PlayerAccount::KEY_CHECK_LENGTH
        {
            return false;
        }
        let hash = MD5Hash::new();
        PlayerAccount::add_string(
            &hash,
            &String::from_utf16_lossy(&units[..PlayerAccount::KEY_TEXT_LENGTH as usize]),
        );
        hash.compute_value();
        let check: Vec<u16> = hash.as_string().encode_utf16().collect();
        check[check.len() - PlayerAccount::KEY_CHECK_LENGTH as usize..]
            == units[(PlayerAccount::KEY_TEXT_LENGTH + 1) as usize..]
    }
    pub fn query_string(key: &str, name: &str, size: i32) -> Option<String> {
        let _ = key;
        PlayerAccount::read_store()?
            .get(name)
            .filter(|text| (text.encode_utf16().count() as i32) < size)
            .cloned()
    }
    pub fn add_string(hash: &Rc<MD5Hash>, text: &str) {
        hash.add_data(&latin1_bytes(text));
    }
    pub fn add_machine_data(hash: &Rc<MD5Hash>) -> bool {
        let mut product_id = vec![0u8; 0x400];
        let mut size = product_id.len();
        let mut found = false;
        for path in [
            "Software\\Microsoft\\Windows\\CurrentVersion\\",
            "Software\\Microsoft\\Windows NT\\CurrentVersion\\",
        ] {
            if found {
                break;
            }
            if let Some(value) = PlayerAccount::machine_registry_value(path, "DigitalProductId")
                .filter(|value| value.len() <= size)
            {
                product_id[..value.len()].copy_from_slice(&value);
                size = value.len();
                found = true;
            }
        }
        if !found {
            product_id[..16].copy_from_slice(&PlayerAccount::new_guid_bytes());
            size = 16;
        }
        hash.add_data(&product_id[..size]);
        PlayerAccount::add_string(hash, &PlayerAccount::user_name());
        true
    }
}

impl PlayerAccount {
    const STORE_FILE_NAME: &str = "Account.ini";
    const STORE_SECTION: &str = "Account";
    const TEXT_KEY_NAME: &str = "InstallKey";
    const EXPORT_FILE_NAME: &str = "AccountID.txt";
    fn store_path() -> Option<String> {
        UserFolders::get(UserFolder::LocalData)
            .map(|folder| FileSystem::join(&folder, PlayerAccount::STORE_FILE_NAME))
    }
    pub fn export_path() -> Option<String> {
        UserFolders::get(UserFolder::LocalData)
            .map(|folder| FileSystem::join(&folder, PlayerAccount::EXPORT_FILE_NAME))
    }
    fn read_store() -> Option<IndexMap<String, String>> {
        let bytes = FileSystem::read_all_bytes(&PlayerAccount::store_path()?).ok()?;
        let mut values = IndexMap::new();
        let mut ini = IniReader::new();
        if ini.open_text(&bytes) {
            while ini.read_header() {
                if !ini.is_header(PlayerAccount::STORE_SECTION) {
                    continue;
                }
                while ini.read_value() {
                    values.insert(ini.name().to_string(), ini.value());
                }
            }
            ini.close();
        }
        Some(values)
    }
    fn write_store(values: &IndexMap<String, String>) -> bool {
        let Some(path) = PlayerAccount::store_path() else {
            return false;
        };
        if let Some(folder) = UserFolders::get(UserFolder::LocalData) {
            let _ = FileSystem::create_directory(&folder);
        }
        let mut text = format!("[{}]\n", PlayerAccount::STORE_SECTION);
        for (name, value) in values {
            text.push_str(&format!("{} = {}\n", name, value));
        }
        FileSystem::replace_all_bytes(&path, text.as_bytes()).is_ok()
    }
    fn user_name() -> String {
        std::env::var("USERNAME")
            .or_else(|_| std::env::var("USER"))
            .unwrap_or_default()
    }
    #[cfg(not(target_arch = "wasm32"))]
    fn new_guid_bytes() -> [u8; 16] {
        *Guid::new_v4().as_bytes()
    }
    #[cfg(target_arch = "wasm32")]
    fn new_guid_bytes() -> [u8; 16] {
        let mut random =
            DotNetRandom::new((liberty_platform::clock::timestamp() * 1000000.0) as i64 as i32);
        let mut bytes = [0u8; 16];
        random.next_bytes(&mut bytes);
        bytes
    }
    #[cfg(windows)]
    pub fn machine_registry_value(path: &str, name: &str) -> Option<Vec<u8>> {
        use windows_sys::Win32::System::Registry::HKEY_LOCAL_MACHINE;
        use windows_sys::Win32::System::Registry::RRF_RT_REG_BINARY;
        use windows_sys::Win32::System::Registry::RRF_RT_REG_DWORD;
        use windows_sys::Win32::System::Registry::RegGetValueW;
        let path: Vec<u16> = path.encode_utf16().chain(std::iter::once(0)).collect();
        let name: Vec<u16> = name.encode_utf16().chain(std::iter::once(0)).collect();
        let flags = RRF_RT_REG_BINARY | RRF_RT_REG_DWORD;
        let mut size: u32 = 0;
        let result = unsafe {
            RegGetValueW(
                HKEY_LOCAL_MACHINE,
                path.as_ptr(),
                name.as_ptr(),
                flags,
                std::ptr::null_mut(),
                std::ptr::null_mut(),
                &mut size,
            )
        };
        if result != 0 {
            return None;
        }
        let mut data = vec![0u8; size as usize];
        let result = unsafe {
            RegGetValueW(
                HKEY_LOCAL_MACHINE,
                path.as_ptr(),
                name.as_ptr(),
                flags,
                std::ptr::null_mut(),
                data.as_mut_ptr().cast(),
                &mut size,
            )
        };
        if result != 0 {
            return None;
        }
        data.truncate(size as usize);
        Some(data)
    }
    #[cfg(not(windows))]
    pub fn machine_registry_value(path: &str, name: &str) -> Option<Vec<u8>> {
        let _ = (path, name);
        None
    }
}
