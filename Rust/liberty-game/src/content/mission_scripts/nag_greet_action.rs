use crate::common::IdString;
use crate::common::NicknameId;
use crate::content::NameLimits;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::MissionGreetNag;
use crate::content::mission_scripts::MissionNag;
use crate::content::mission_scripts::MissionNags;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct NagGreetAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub nag: Cell<IdString>,
    pub speaker: RefCell<String>,
}

impl NagGreetAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            nag: Cell::new(IdString::new()),
            speaker: RefCell::new(String::new()),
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
}

impl TriggerAction for NagGreetAction {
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
    }
    fn execute(&self) {
        let mission = self.base.mission();
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let speaker = self.speaker();
        let npc = MissionNags::find_nag_npc(&mission, &speaker);
        let greet = MissionGreetNag::new();
        greet.base.speaker.set(mission.find_object_id(&speaker));
        let nag: Rc<dyn MissionNag> = greet.clone();
        MissionNags::set_nag_speaker(&nag, &mission, npc.as_ref());
        let nags = mission.mission_base_base().nags.clone();
        let id = self.nag.get().id;
        let added = {
            let mut objects = nags.objects.borrow_mut();
            if let std::collections::btree_map::Entry::Vacant(e) = objects.entry(id) {
                e.insert(nag.clone());
                true
            } else {
                false
            }
        };
        if !added {
            greet.delete();
        }
    }
}
