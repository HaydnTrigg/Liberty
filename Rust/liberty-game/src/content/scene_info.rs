use crate::common::BaseId;
use crate::common::NicknameId;
use crate::common::RoomId;
use crate::common::StringId;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::NameLimits;
use crate::content::NpcCharacter;
use crate::content::SceneActor;
use crate::content::SceneString;
use crate::content::SceneStringId;
use crate::server::GameApi;
use crate::server::bases::Gameflow;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SceneInfo {
    pub this: Weak<Self>,
    pub location: Cell<RoomId>,
    pub base_2: Cell<BaseId>,
    pub autoplay: Cell<bool>,
    pub actors: RefCell<Vec<Rc<SceneActor>>>,
    pub reserved_placements: RefCell<Vec<i32>>,
    pub text: Cell<StringId>,
    pub mission_text: Cell<StringId>,
    pub relocate_location: Cell<RoomId>,
    pub start_room: Cell<RoomId>,
    pub rtc: Cell<u32>,
    pub strings: RefCell<Vec<Rc<SceneString>>>,
}

impl SceneInfo {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            location: Cell::new(Default::default()),
            base_2: Cell::new(Default::default()),
            autoplay: Cell::new(Default::default()),
            actors: RefCell::new(Default::default()),
            reserved_placements: RefCell::new(Default::default()),
            text: Cell::new(Default::default()),
            mission_text: Cell::new(Default::default()),
            relocate_location: Cell::new(Default::default()),
            start_room: Cell::new(Default::default()),
            rtc: Cell::new(Default::default()),
            strings: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_string(&self, id: SceneStringId) -> Option<String> {
        for line in self.strings.borrow().iter() {
            if line.id.get() == id {
                return Some(line.text());
            }
        }
        None
    }
    pub fn load(&self, file: &str) -> bool {
        let mut ini = IniReader::new();
        let opened = ContentData::open_ini(Some(file), &mut ini);
        if !opened {
            return false;
        }

        while ini.read_header() {
            if ini.is_header("CharacterEncounter") {
                while ini.read_value() {
                    let line = SceneString::new();

                    if ini.is_value("Location") {
                        let base_name =
                            NameLimits::cut(Some(&ini.get_string(0)), NameLimits::SHORT_NAME);
                        let room_name =
                            NameLimits::cut(Some(&ini.get_string(1)), NameLimits::LONG_NAME);
                        let mut base = self.base_2.get();
                        GameApi::get_base_id(&mut base, base_name.as_deref());
                        self.base_2.set(base);
                        self.location.set(Gameflow::find_location(
                            self.base_2.get(),
                            room_name.as_deref(),
                        ));
                        continue;
                    }

                    if ini.is_value("action") {
                        line.id.set(SceneStringId::Action);
                    } else if ini.is_value("walkup") {
                        line.id.set(SceneStringId::Walkup);
                    } else if ini.is_value("greet") {
                        line.id.set(SceneStringId::Greet);
                    } else if ini.is_value("offer") {
                        line.id.set(SceneStringId::Offer);
                    } else if ini.is_value("decision") {
                        line.id.set(SceneStringId::Decision);
                    } else if ini.is_value("accept") {
                        line.id.set(SceneStringId::Accept);
                    } else if ini.is_value("decline") || ini.is_value("reject") {
                        line.id.set(SceneStringId::Decline);
                    } else {
                        if ini.is_value("autoplay") {
                            self.autoplay.set(true);
                        } else if ini.is_value("mission_text_id") {
                            self.mission_text.set(StringId(ini.get_int(0) as u32));
                            self.text.set(StringId(ini.get_int(0) as u32));
                        } else if ini.is_value("relocate_player") {
                            if eq_ignore_case(&ini.get_string(0), "Spaceflight") {
                                self.relocate_location
                                    .set(Gameflow::get_spaceflight_location());
                            } else {
                                self.relocate_location
                                    .set(SceneInfo::read_room(&mut ini, self.base_2.get()));
                            }
                        } else if ini.is_value("start_room") {
                            self.start_room
                                .set(SceneInfo::read_room(&mut ini, self.base_2.get()));
                        }
                        continue;
                    }

                    line.set_text(ini.value());
                    self.strings.borrow_mut().push(line);
                }
            } else if ini.is_header("Reserve") {
                while ini.read_value() {
                    if ini.is_value("spot") {
                        let mut placement = 0;
                        if Gameflow::get_character_placement_by_name(
                            self.location.get(),
                            Some(&ini.value()),
                            &mut placement,
                        ) {
                            self.reserved_placements.borrow_mut().push(placement);
                        }
                    }
                }
            } else if ini.is_header("Char") {
                let actor = SceneActor::new();

                while ini.read_value() {
                    if ini.is_value("actor") {
                        actor.set_fixture(ini.value());
                        if actor.npc.borrow().is_none() {
                            *actor.npc.borrow_mut() = SceneInfo::find_npc_character(&ini.value());
                        }
                    } else if ini.is_value("spot") {
                        let mut placement = actor.placement.get();
                        Gameflow::get_character_placement_by_name(
                            self.location.get(),
                            Some(&ini.value()),
                            &mut placement,
                        );
                        actor.placement.set(placement);
                    } else if ini.is_value("npc") {
                        let npc = SceneInfo::find_npc_character(&ini.value());
                        if npc.is_some() {
                            *actor.npc.borrow_mut() = npc;
                        }
                    } else if ini.is_value("fidget") {
                        *actor.posture.borrow_mut() = ini.value();
                    }
                }

                self.actors.borrow_mut().push(actor);
            }
        }

        opened
    }
    fn find_npc_character(nickname: &str) -> Option<Rc<dyn NpcCharacter>> {
        ContentModule::current()
            .npc_characters
            .borrow()
            .get(&NicknameId::create(Some(nickname)))
            .cloned()
    }
    fn read_room(ini: &mut IniReader, base: BaseId) -> RoomId {
        let mut base = base;
        let room = NameLimits::cut(Some(&ini.get_string(0)), NameLimits::LONG_NAME);
        if !ini.is_empty(1) {
            GameApi::get_base_id(&mut base, Some(&ini.get_string(1)));
        }
        Gameflow::find_location(base, room.as_deref())
    }
}
