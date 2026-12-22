use crate::content::NameLimits;
use crate::content::NpcDirectives;
use crate::content::mission_scripts::MissionBase;
use crate::content::mission_scripts::TriggerAction;
use crate::content::mission_scripts::TriggerActionBase;
use crate::content::players::ContentPlayer;
use crate::content::space::NpcGroups;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RelocateFormationAction {
    pub this: Weak<Self>,
    pub base: TriggerActionBase,
    pub ship: RefCell<String>,
    pub transform: Cell<Transform>,
}

impl RelocateFormationAction {
    pub fn new(mission: &Rc<dyn MissionBase>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: TriggerActionBase::new(mission.clone()),
            ship: RefCell::new(String::new()),
            transform: Cell::new(Transform::identity()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn ship(&self) -> String {
        self.ship.borrow().clone()
    }
    pub fn set_ship(&self, value: String) {
        *self.ship.borrow_mut() =
            NameLimits::cut(Some(&value), NameLimits::NICKNAME).unwrap_or_default();
    }
}

impl TriggerAction for RelocateFormationAction {
    fn trigger_action_base(&self) -> &TriggerActionBase {
        &self.base
    }
    fn trigger_action_rc(&self) -> Rc<dyn TriggerAction> {
        self.rc()
    }
    fn read(&self, ini: &mut IniReader) {
        self.set_ship(ini.get_string(0));
        let z = ini.get_float(3);
        let y = ini.get_float(2);
        let x = ini.get_float(1);
        let mut transform = self.transform.get();
        transform.translation = Vector::new(x, y, z);
        TriggerActionBase::read_orientation(ini, 4, &mut transform);
        self.transform.set(transform);
    }
    fn execute(&self) {
        let mission = self.base.mission();
        let leader = mission.find_ship_nickname(&self.ship());
        let Some(leader) = leader else {
            return;
        };
        if ContentPlayer::find(mission.mission_base().owner_client.get()).is_none() {
            return;
        }
        let followers = NpcGroups::collect_followers(leader.npc_directives_base().leader.get());
        let formation = leader.npc_directives_base().formation.borrow().clone();
        for follower in followers {
            let mut offset = Vector::default();
            let mut orientation = Matrix3::default();
            formation
                .as_ref()
                .expect("The leader has no formation.")
                .get_placement(
                    follower.npc_directives_base().formation_position.get(),
                    &mut offset,
                    &mut orientation,
                );
            let transform = self.transform.get();
            let mut place = transform;
            place.translation = transform.rotate_translate(offset);
            place.orientation = transform.orientation * orientation;
            let system = mission.owner_system().get_id();
            NpcGroups::relocate_ship(
                follower.get_id(),
                system,
                place.translation,
                place.orientation,
            );
        }
    }
}
