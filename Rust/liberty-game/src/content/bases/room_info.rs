use crate::common::ClientId;
use crate::content::RoomUser;
use crate::content::bases::Character;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RoomInfo {
    pub this: Weak<Self>,
    pub users: RefCell<Vec<Rc<RoomUser>>>,
    pub characters: RefCell<Vec<Rc<Character>>>,
    pub client_characters: RefCell<Vec<Rc<Character>>>,
}

impl RoomInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            users: RefCell::new(Default::default()),
            characters: RefCell::new(Default::default()),
            client_characters: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn has_user(&self, client: ClientId, user: u32) -> bool {
        for entry in self.users.borrow().iter() {
            if entry.client.get() == client && entry.user.get() == user {
                return true;
            }
        }
        false
    }
    pub fn has_character(&self, client: ClientId, placement: i32) -> bool {
        for character in self.characters.borrow().iter() {
            if character.client.get() == client && character.placement.get() == placement {
                return true;
            }
        }
        false
    }
    pub fn add_user(&self, client: ClientId, user: u32) {
        for room_user in self.users.borrow().iter() {
            if room_user.client.get() == client && room_user.user.get() == user {
                room_user.count.set(room_user.count.get().wrapping_add(1));
                return;
            }
        }

        let entry = RoomUser::new();
        entry.client.set(client);
        entry.user.set(user);
        entry.count.set(1);
        self.users.borrow_mut().push(entry);
    }
    pub fn remove_user(&self, client: ClientId, user: u32) {
        let mut users = self.users.borrow_mut();
        for index in 0..users.len() {
            let entry = users[index].clone();
            if entry.client.get() == client && entry.user.get() == user {
                entry.count.set(entry.count.get().wrapping_sub(1));
                if entry.count.get() == 0 {
                    users.remove(index);
                }
                return;
            }
        }
    }
    pub fn find_character(
        &self,
        fixture: &str,
        client: ClientId,
        character: &mut Option<Rc<Character>>,
    ) -> bool {
        for candidate in self.characters.borrow().iter() {
            if eq_ignore_case(fixture, &candidate.fixture()) && candidate.client.get() == client {
                *character = Some(candidate.clone());
                return true;
            }
        }
        false
    }
    pub fn count_characters(&self, client: ClientId) -> i32 {
        let mut result = 0;
        for character in self.characters.borrow().iter() {
            if character.client.get() == client {
                result += 1;
            }
        }
        result
    }
}
