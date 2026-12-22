use crate::common::ClientId;
use crate::common::RoomId;
use crate::common::SequenceScriptType;
use crate::content::SceneActor;
use crate::content::SceneStringId;
use crate::content::bases::BaseInfo;
use crate::content::bases::Character;
use crate::content::bases::SceneLine;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static SCENE_SCENE_LINES: RefCell<Vec<Rc<SceneLine>>> = RefCell::new(initial_scene_lines());
}

fn initial_scene_lines() -> Vec<Rc<SceneLine>> {
    [
        (SceneStringId::Walkup, SequenceScriptType::Next),
        (SceneStringId::Greet, SequenceScriptType::Next),
        (SceneStringId::Action, SequenceScriptType::Next),
        (SceneStringId::Offer, SequenceScriptType::Next),
        (SceneStringId::Decision, SequenceScriptType::Offer),
        (SceneStringId::Accept, SequenceScriptType::Accepted),
        (SceneStringId::Decline, SequenceScriptType::Declined),
    ]
    .iter()
    .map(|(id, r#type)| {
        Rc::new_cyclic(|this| SceneLine {
            this: this.clone(),
            id: *id,
            r#type: *r#type,
        })
    })
    .collect()
}

pub struct Scene {
    pub this: Weak<Self>,
    pub base_2: Rc<BaseInfo>,
    pub id: Cell<i32>,
    pub client: Cell<ClientId>,
    pub location: Cell<RoomId>,
    pub users: RefCell<Vec<i32>>,
    pub characters: RefCell<Vec<Rc<Character>>>,
}

impl Scene {
    pub fn with_scene_lines<R>(f: impl FnOnce(&RefCell<Vec<Rc<SceneLine>>>) -> R) -> R {
        SCENE_SCENE_LINES.with(f)
    }
    pub fn new(base: Rc<BaseInfo>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base_2: base,
            id: Cell::new(0),
            client: Cell::new(ClientId::default()),
            location: Cell::new(RoomId::default()),
            users: RefCell::new(Vec::new()),
            characters: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn end(&self, kept_actors: Option<&[Rc<SceneActor>]>) {
        let speaker = self.characters.borrow().first().cloned();
        if let Some(speaker) = speaker {
            let mut kept = false;
            if let Some(kept_actors) = kept_actors {
                for actor in kept_actors {
                    if speaker.fixture() == actor.fixture() {
                        kept = true;
                        break;
                    }
                }
            }

            if !kept {
                speaker.set_behavior(Character::NO_BEHAVIOR);
            }
        }

        let characters = self.characters.borrow().clone();
        for character in &characters {
            self.base_2.release_character(character, kept_actors);
        }
        self.characters.borrow_mut().clear();

        let room = self.base_2.require_room(self.location.get());
        let users = self.users.borrow().clone();
        for spot in &users {
            room.remove_user(self.client.get(), *spot as u32);
        }
        self.users.borrow_mut().clear();
    }
}
