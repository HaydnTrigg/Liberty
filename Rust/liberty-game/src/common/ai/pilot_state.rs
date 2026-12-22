use crate::common::BaseWatcher;
use crate::common::EquippedObjectBase;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::SystemManager;
use crate::common::SystemManagerBase;
use crate::common::ThrustManager;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::Countermeasures;
use crate::common::ai::Formation;
use crate::common::ai::RepairManager;
use crate::common::ai::ShipInfo;
use crate::common::ai::Surroundings;
use crate::common::ai::TargetManager;
use crate::common::ai::TractorManager;
use crate::common::ai::WeaponControl;
use crate::server::ShipAiPersonality;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct PilotState {
    pub this: Weak<Self>,
    pub base: SystemManagerBase,
    pub manager: Option<Weak<BehaviorManager>>,
    pub ship: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub uses_leader_personality: Cell<bool>,
    pub thrust: RefCell<Option<Rc<ThrustManager>>>,
    pub surroundings: Rc<Surroundings>,
    pub weapons: Rc<WeaponControl>,
    pub countermeasures: Rc<Countermeasures>,
    pub formation: Rc<Formation>,
    pub targets: Rc<TargetManager>,
    pub tractor: Rc<TractorManager>,
    pub repair: Rc<RepairManager>,
    pub own_ship: Rc<ShipInfo>,
    pub personality: Rc<ShipAiPersonality>,
}

impl PilotState {
    pub fn new(ship: &Rc<dyn SpaceObject>, manager: Weak<BehaviorManager>) -> Rc<Self> {
        let personality = ShipAiPersonality::new();
        let state = Rc::new_cyclic(|this: &Weak<Self>| Self {
            this: this.clone(),
            base: SystemManagerBase::new(),
            manager: Some(manager),
            ship: Watcher::new(Some(ship)),
            uses_leader_personality: Cell::new(false),
            thrust: RefCell::new(None),
            surroundings: Surroundings::new(this.clone()),
            weapons: WeaponControl::new(this.clone()),
            countermeasures: Countermeasures::new(this.clone()),
            formation: Formation::new(this.clone()),
            targets: TargetManager::new(this.clone()),
            tractor: TractorManager::new(this.clone()),
            repair: RepairManager::new(this.clone()),
            own_ship: ShipInfo::new(Some(ship), ship),
            personality,
        });
        *state.thrust.borrow_mut() = Some(ThrustManager::new(state.clone()));
        state
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn thrust(&self) -> Rc<ThrustManager> {
        self.thrust
            .borrow()
            .clone()
            .expect("The pilot's thrust manager is gone.")
    }
    pub fn manager(&self) -> Rc<BehaviorManager> {
        self.manager
            .as_ref()
            .and_then(Weak::upgrade)
            .expect("The pilot has no behavior manager.")
    }
    pub fn destruct(&self) {
        self.tractor.delete();
        self.formation.delete();
        self.weapons.delete();
        self.surroundings.delete();
        self.ship.delete();
        *self.thrust.borrow_mut() = None;
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn required_ship(&self) -> Rc<dyn SpaceObject> {
        self.ship.get().expect("The pilot's ship is gone.")
    }
    pub fn initialize(&self) {
        self.surroundings.initialize();
        self.thrust().initialize();
        self.weapons.initialize();
        self.targets.initialize();
        self.tractor.initialize();
        self.repair.initialize();
        self.countermeasures.initialize();
    }
    pub fn update(&self, delta_time: f32) {
        if let Some(ship) = self.ship.get() {
            self.own_ship.set(Some(ship.clone()), ship);
        }
        self.targets.update(delta_time);
        self.weapons.update(delta_time);
        self.countermeasures.update(delta_time);
        self.thrust().update();
        self.surroundings.update(delta_time);
        self.repair.update(delta_time);
        self.formation.update(delta_time);

        if self.uses_leader_personality.get()
            && !self.own_ship.is_player()
            && self.personality.formation.leader_makes_me_tougher.get()
            && self.formation.get_leader().is_none()
        {
            self.uses_leader_personality.set(false);
            self.personality
                .formation
                .leader_makes_me_tougher
                .set(false);
            self.update_personality();
        }
    }
    pub fn update_personality(&self) {
        self.weapons.set_personality();
        self.surroundings.set_personality();
        self.repair.set_personality();
        self.formation.update_personality();
    }
    pub fn object_destroyed(&self, object_id: ObjectId) {
        self.formation.object_destroyed(object_id);
    }
    pub fn get_personality_source(state: &Rc<PilotState>) -> Rc<PilotState> {
        if !state.own_ship.is_player()
            && state.personality.formation.leader_makes_me_tougher.get()
            && let Some(leader) = state.formation.get_leader()
            && let Some(equipped_object) =
                EquippedObjectBase::cast_game_object(leader.get_common_object().as_ref())
            && let Some(manager) = equipped_object.get_behavior_interface()
        {
            state.uses_leader_personality.set(true);
            return manager.pilot.clone();
        }
        state.clone()
    }
}

impl SystemManager for PilotState {
    fn system_manager_base(&self) -> &SystemManagerBase {
        &self.base
    }
    fn system_manager_rc(&self) -> Rc<dyn SystemManager> {
        self.rc()
    }
}
