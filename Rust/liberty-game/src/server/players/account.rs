use crate::common::ClientId;
use crate::server::ServerModule;
use crate::server::players::PlayerFiles;
use liberty_files::file_systems::FileSystem;
use liberty_files::text::AsciiLowerCaseComparer;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Account {
    pub this: Weak<Self>,
    pub name: RefCell<String>,
    pub id: RefCell<String>,
    pub characters: RefCell<Vec<String>>,
    pub locked: bool,
    pub enabled: Cell<bool>,
    pub administrator: Cell<bool>,
    pub clients: RefCell<Vec<ClientId>>,
}

impl Account {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: RefCell::new(String::new()),
            id: RefCell::new(String::new()),
            characters: RefCell::new(Vec::new()),
            locked: false,
            enabled: Cell::new(true),
            administrator: Cell::new(false),
            clients: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn initialize_from_folder(&self, folder: Option<&str>) {
        let text = PlayerFiles::read_account_name_file(&PlayerFiles::make_path(
            folder,
            Some("name"),
            None,
        ));
        if let Some(text) = text {
            *self.name.borrow_mut() = match text.find('\0') {
                Some(end) => text[..end].to_string(),
                None => text,
            };
        }
        if FileSystem::file_exists(&PlayerFiles::make_path(folder, Some("banned"), None)) {
            self.enabled.set(false);
        }
        if FileSystem::file_exists(&PlayerFiles::make_path(folder, Some("admin"), None)) {
            self.administrator.set(true);
        }
    }
    pub fn delete_character_from_id(&self, file_name: &mut str) {
        let mut character_index = 0;
        while character_index < self.characters.borrow().len() {
            let character = self.characters.borrow()[character_index].clone();
            if AsciiLowerCaseComparer::equals(
                file_name,
                &PlayerFiles::get_character_file("", &character),
            ) {
                let name = self.name.borrow().clone();
                PlayerFiles::delete_file(&PlayerFiles::get_character_file(
                    &PlayerFiles::get_account_path(&name),
                    &character,
                ));
                self.characters.borrow_mut().remove(character_index);
                return;
            }
            character_index += 1;
        }
    }
    pub fn force_logout(&self) {
        let logged_in = self.clients.borrow().clone();
        for client in logged_in {
            ServerModule::current().client().drop_client(client);
        }
    }
}
