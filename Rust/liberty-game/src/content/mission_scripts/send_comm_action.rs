use crate::common::Costume;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::players::PlayerShip;
use crate::server::GameApi;
use crate::server::space::CommSpeaker;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct SendCommAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub sender: RefCell<String>,
    pub receiver: RefCell<String>,
    pub line: Cell<u32>,
    pub costume: RefCell<Costume>,
    pub voice: Cell<u32>,
    pub sender_name_ids: Cell<StringId>,
    pub delay: Cell<i32>,
}

impl SendCommAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            sender: RefCell::new(String::new()),
            receiver: RefCell::new(String::new()),
            line: Cell::new(0),
            costume: RefCell::new(Costume::new()),
            voice: Cell::new(0),
            sender_name_ids: Cell::new(StringId::None),
            delay: Cell::new(-1),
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
    pub fn receiver(&self) -> String {
        self.receiver.borrow().clone()
    }
    pub fn set_receiver(&self, value: String) {
        *self.receiver.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for SendCommAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mission = self.base.mission();
        self.set_sender(ini.get_string(0));
        self.set_receiver(ini.get_string(1));
        self.line
            .set(GameApi::get_nickname_id(Some(&ini.get_string(2))));
        if !ini.is_empty(3) {
            self.delay.set(ini.get_int(3));
            if self.delay.get() < -1 || self.delay.get() == 0 || self.delay.get() > 10 {
                self.delay.set(-1);
            }
        }
        if !ini.is_empty(4) {
            let mut voice = self.voice.get();
            GameApi::get_voice_id(&mut voice, Some(&ini.get_string(4)));
            self.voice.set(voice);
            if !ini.is_empty(5) {
                self.sender_name_ids.set(StringId(ini.get_int(5) as u32));
            }
            if !ini.is_empty(6) {
                let mut costume = self.costume.borrow().clone();
                TriggerActionBase::read_comm_costume(ini, 6, &mut costume);
                *self.costume.borrow_mut() = costume.clone();
                if eq_ignore_case(&self.receiver(), PlayerShip::SCRIPT_NICKNAME) {
                    mission
                        .mission_base_base()
                        .player_costumes
                        .add_unique(&costume);
                }
            }
        }
        if ini.is_empty(6)
            && eq_ignore_case(&self.receiver(), PlayerShip::SCRIPT_NICKNAME)
            && let Some(found) = mission.find_costume(&self.sender())
        {
            mission
                .mission_base_base()
                .player_costumes
                .add_unique(&found);
        }
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let anyone = eq_ignore_case(&self.receiver(), "anyone");
        let sender_id = mission.find_object_id(&self.sender());
        let receiver_id = mission.find_object_id(&self.receiver());
        if !sender_id.is_valid() || (!receiver_id.is_valid() && !anyone) {
            return;
        }
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let Some(system) = mission.required_owner_player().get_system() else {
            return;
        };
        let mut time = TriggerActionBase::COMM_DELAY;
        if self.delay.get() != -1 {
            time = self.delay.get() as f32;
        } else if receiver_id == mission.required_owner_player().get_ship_id()
            && receiver_id.is_valid()
        {
            time = TriggerActionBase::COMM_DELAY_PLAYER;
        }
        let costume = self.costume.borrow().clone();
        if costume.head != 0 {
            system.send_comm(
                sender_id,
                receiver_id,
                self.line.get(),
                CommSpeaker {
                    voice: self.voice.get(),
                    costume: Some(costume),
                    name: self.sender_name_ids.get(),
                },
                time,
            );
        } else {
            system.send_comm(
                sender_id,
                receiver_id,
                self.line.get(),
                CommSpeaker::default(),
                time,
            );
        }
    }
}
