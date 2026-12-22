use crate::common::Costume;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::server::GameApi;
use crate::server::space::CommSpeaker;
use crate::server::space::SpaceObjects;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EtherCommAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub sender: RefCell<String>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
    pub sender_name_ids: Cell<StringId>,
    pub line: Cell<u32>,
    pub priority: Cell<i32>,
}

impl EtherCommAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            sender: RefCell::new(String::new()),
            costume: RefCell::new(Costume::new()),
            voice: Cell::new(0),
            sender_name_ids: Cell::new(StringId::None),
            line: Cell::new(0),
            priority: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn sender(&self) -> String {
        self.sender.borrow().clone()
    }
    pub fn set_sender(&self, value: String) {
        *self.sender.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for EtherCommAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut voice = self.voice.get();
        GameApi::get_voice_id(&mut voice, Some(&ini.get_string(0)));
        self.voice.set(voice);
        self.sender_name_ids.set(StringId(ini.get_int(1) as u32));
        self.set_sender(ini.get_string(2));
        self.line
            .set(GameApi::get_nickname_id(Some(&ini.get_string(3))));
        self.priority.set(ini.get_int(4));
        if self.priority.get() < -1 || self.priority.get() == 0 || self.priority.get() > 10 {
            self.priority.set(-1);
        }
        let mut costume = self.costume.borrow().clone();
        TriggerActionBase::read_comm_costume(ini, 5, &mut costume);
        *self.costume.borrow_mut() = costume.clone();
        self.base
            .mission()
            .mission_base_base()
            .player_costumes
            .add_unique(&costume);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let ship = mission.find_ship_id(&self.sender());
        let mut time = TriggerActionBase::COMM_DELAY;
        if self.priority.get() != -1 {
            time = self.priority.get() as f32;
        } else if ContentPlayer::find(mission.mission_base().owner_client.get()).is_some()
            && ship == mission.required_owner_player().get_ship_id()
            && ship.is_valid()
        {
            time = TriggerActionBase::COMM_DELAY_PLAYER;
        }
        let costume = self.costume.borrow().clone();
        SpaceObjects::send_comm(
            ObjectId::none(),
            ship,
            CommSpeaker {
                voice: self.voice.get(),
                costume: Some(costume),
                name: self.sender_name_ids.get(),
            },
            &[self.line.get()],
            StringId::None,
            time,
            true,
        );
    }
}
