use crate::common::IdString;
use crate::common::NicknameId;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionBaseBase;
use crate::content::mission_scripts::MissionDistanceNag;
use crate::content::mission_scripts::MissionNag;
use crate::content::mission_scripts::MissionNags;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NagDistanceLeavingAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub nag: Cell<IdString>,
    pub speaker: RefCell<String>,
    pub target: RefCell<String>,
    pub position: Cell<Vector>,
    pub has_position: Cell<bool>,
    pub distance: Cell<f32>,
    pub failure: Cell<StringId>,
    pub in_combat: Cell<bool>,
    pub out_of_combat: Cell<bool>,
}

impl NagDistanceLeavingAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            nag: Cell::new(IdString::new()),
            speaker: RefCell::new(String::new()),
            target: RefCell::new(String::new()),
            position: Cell::new(Vector::default()),
            has_position: Cell::new(false),
            distance: Cell::new(MissionNags::NAG_DISTANCE),
            failure: Cell::new(MissionBaseBase::DEFAULT_RESULT_TEXT),
            in_combat: Cell::new(false),
            out_of_combat: Cell::new(true),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn speaker(&self) -> String {
        self.speaker.borrow().clone()
    }
    pub fn set_speaker(&self, value: String) {
        *self.speaker.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
    pub fn target(&self) -> String {
        self.target.borrow().clone()
    }
    pub fn set_target(&self, value: String) {
        *self.target.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for NagDistanceLeavingAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        let mut nag = self.nag.get();
        nag.id = NicknameId::create(Some(&ini.get_string(0)));
        self.nag.set(nag);
        self.set_speaker(ini.get_string(1));
        self.set_target(ini.get_string(2));
        let mut index = 3;
        if eq_ignore_case(&self.target(), "position") {
            let z = ini.get_float(5);
            let y = ini.get_float(4);
            let x = ini.get_float(3);
            self.position.set(Vector::new(x, y, z));
            self.has_position.set(true);
            index = 6;
        }
        if !ini.is_empty(index) {
            self.failure.set(StringId(ini.get_int(index) as u32));
        }
        if !ini.is_empty(index + 1) {
            self.distance.set(ini.get_float(index + 1));
            if self.distance.get() == -1.0 {
                self.distance.set(MissionNags::NAG_DISTANCE);
            }
        }
        let mut in_combat = self.in_combat.get();
        let mut out_of_combat = self.out_of_combat.get();
        MissionNags::read_nag_combat(ini, index + 2, &mut in_combat, &mut out_of_combat);
        self.in_combat.set(in_combat);
        self.out_of_combat.set(out_of_combat);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let speaker = self.speaker();
        let target = self.target();
        let npc = MissionNags::find_nag_npc(&mission, &speaker);
        let nag_object = MissionDistanceNag::new(mission.clone());
        nag_object
            .base
            .speaker
            .set(if !eq_ignore_case(&speaker, "none") {
                mission.find_object_id(&speaker)
            } else {
                ObjectId::none()
            });
        let nag: Rc<dyn MissionNag> = nag_object.clone();
        MissionNags::set_nag_speaker(&nag, &mission, npc.as_ref());
        if target.is_empty() || eq_ignore_case(&target, "position") {
            nag_object.base.speaker.set(ObjectId::none());
            nag_object.is_mission_area_nag.set(true);
            nag_object.target.set(ObjectId::none());
        } else {
            nag_object.target.set(mission.find_object_id(&target));
        }
        nag_object.distance.set(self.distance.get());
        nag_object.failure_text.set(self.failure.get());
        nag_object.in_combat.set(self.in_combat.get());
        nag_object.out_of_combat.set(self.out_of_combat.get());
        nag_object.has_position.set(self.has_position.get());
        if self.has_position.get() {
            nag_object.target_position.set(self.position.get());
        }
        mission
            .mission_base_base()
            .nags
            .add(self.nag.get().id, &nag);
    }
}
