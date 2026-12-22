use crate::ClientConfig;
use crate::common::registry_store::RegistryStore;
use crate::interface::RegistryKeyStack;
use crate::network::LoginInfo;
use liberty_game::common::TextConversions;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct LoginList {
    pub this: Weak<Self>,
    pub current: Cell<u32>,
    pub logins: RefCell<BTreeMap<u32, Rc<LoginInfo>>>,
}

impl LoginList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            current: Cell::new(Default::default()),
            logins: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_account(&self, account: String) {
        *self.login(self.current.get()).account.borrow_mut() = account;
    }
    pub fn load(&self) {
        self.logins.borrow_mut().clear();

        let registry_key = ClientConfig::with_registry_key(|cell| cell.borrow().clone());
        let keys = RegistryKeyStack::new();
        keys.set_root(Some(RegistryStore::CURRENT_USER));
        if keys.open(registry_key.as_deref()).is_some() {
            let mut id = 0;
            let mut login_number = 1;
            while keys
                .open(Some(&format!("MP\\Logins\\Login{login_number}")))
                .is_some()
            {
                keys.get_int(Some("id"), &mut id);
                let login = self.login(id as u32);
                let mut account = login.account.borrow().clone();
                Self::read_hex_string(&keys, &mut account, Some("account"));
                *login.account.borrow_mut() = account;
                let mut password = login.password.borrow().clone();
                Self::read_hex_string(&keys, &mut password, Some("password"));
                *login.password.borrow_mut() = password;

                let mut time = 0;
                login
                    .last_login_time
                    .set(if keys.get_int(Some("time"), &mut time) {
                        time
                    } else {
                        0
                    });

                keys.close_top();
                login_number += 1;
            }
            keys.close_top();
        }
        keys.close();
    }
    pub fn save(&self) {
        let registry_key = ClientConfig::with_registry_key(|cell| cell.borrow().clone());
        let keys = RegistryKeyStack::new();
        keys.set_root(Some(RegistryStore::CURRENT_USER));
        if keys.create(registry_key.as_deref()).is_some()
            && keys.create(Some("MP\\Logins")).is_some()
        {
            let mut login_number = 1;
            for (id, login) in self.logins.borrow().iter() {
                if keys.create(Some(&format!("Login{login_number}"))).is_some() {
                    keys.set_int(Some("id"), *id as i32);
                    Self::write_hex_string(&keys, &login.account.borrow(), Some("account"));
                    Self::write_hex_string(&keys, &login.password.borrow(), Some("password"));
                    keys.set_int(Some("time"), login.last_login_time.get());
                    keys.close_top();
                }
                login_number += 1;
            }

            while keys.remove(Some(&format!("Login{login_number}"))) {
                login_number += 1;
            }
            keys.close_top();
        }
        keys.close();
    }
    pub fn has(&self, id: u32) -> bool {
        self.logins.borrow().contains_key(&id)
    }
    pub fn set_time(&self, time: i32) {
        self.login(self.current.get()).last_login_time.set(time);
    }
    pub fn get_time(&self, id: u32) -> i32 {
        self.logins
            .borrow()
            .get(&id)
            .map_or(0, |login| login.last_login_time.get())
    }
    fn login(&self, id: u32) -> Rc<LoginInfo> {
        self.logins.borrow_mut().entry(id).or_default().clone()
    }
    pub fn read_hex_string(keys: &Rc<RegistryKeyStack>, value: &mut String, name: Option<&str>) {
        let size = keys.get_string_size(name);
        if size == -1 {
            return;
        }

        let mut text = String::new();
        if keys.get_string(name, &mut text, size as u32) != size {
            return;
        }

        let mut wide = String::new();
        TextConversions::from_hex(&text, &mut wide);
        *value = wide.split('\0').next().unwrap_or("").to_string();
    }
    pub fn write_hex_string(keys: &Rc<RegistryKeyStack>, value: &str, name: Option<&str>) {
        let mut text = String::new();
        TextConversions::to_hex(value, &mut text);
        keys.set_string(name, &text);
    }
}
