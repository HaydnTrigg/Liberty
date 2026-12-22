use crate::common::BehaviorEvent;
use crate::common::EvaluateResult;
use crate::common::ObjectId;
use crate::common::SpaceObject;
use crate::common::ai::Behavior;
use crate::common::ai::BehaviorBase;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorStatus;
use crate::common::ai::BehaviorType;
use crate::common::ai::FleeDestinationType;
use crate::common::ai::PilotState;
use crate::server::GotoType;
use crate::server::ShipAiDockDirective;
use crate::server::ShipAiGotoDirective;
use crate::server::ShipAiIContentCallbackFleeReason;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::Vector;
use liberty_platform::Log;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct FleeBehavior {
    pub this: Weak<Self>,
    pub base: BehaviorBase,
    pub started: Cell<bool>,
    pub reason: Cell<ShipAiIContentCallbackFleeReason>,
    pub destination_type: Cell<FleeDestinationType>,
    pub fleeing_with_leader: Cell<bool>,
    pub resume_saved_directive: Cell<bool>,
    pub saved_goto: Rc<ShipAiGotoDirective>,
    pub saved_dock: Rc<ShipAiDockDirective>,
}

impl FleeBehavior {
    pub fn new(
        owner: &Rc<dyn SpaceObject>,
        manager: &Rc<BehaviorManager>,
        pilot: &Rc<PilotState>,
    ) -> Rc<Self> {
        let saved_goto = ShipAiGotoDirective::new();
        let saved_dock = ShipAiDockDirective::new();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: BehaviorBase::new(owner.clone(), manager.clone(), pilot.clone()),
            started: Cell::new(false),
            reason: Cell::new(ShipAiIContentCallbackFleeReason::Other),
            destination_type: Cell::new(FleeDestinationType::None),
            fleeing_with_leader: Cell::new(false),
            resume_saved_directive: Cell::new(false),
            saved_goto,
            saved_dock,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn formation(&self) -> Rc<dyn Behavior> {
        self.base.manager().get(BehaviorType::Formation)
    }
}

impl Behavior for FleeBehavior {
    fn behavior_base(&self) -> &BehaviorBase {
        &self.base
    }
    fn behavior_rc(&self) -> Rc<dyn Behavior> {
        self.rc()
    }
    fn evaluate(&self) -> EvaluateResult {
        let pilot = &self.base.pilot;
        let job = pilot.personality.job.clone();
        self.fleeing_with_leader.set(false);
        let mut status = EvaluateResult::Refused;
        if job.flee_when_leader_flees_style.get()
            && let Some(leader) = pilot.formation.get_formation_leader()
            && BehaviorManager::require(&leader).current_behavior.get() == BehaviorType::Flee
        {
            self.fleeing_with_leader.set(true);
            self.started.set(true);
            self.reason
                .set(ShipAiIContentCallbackFleeReason::LeaderFled);
        }
        if self.started.get() {
            return EvaluateResult::Required;
        }

        let mut shield = 0.0f32;
        let mut max_shield = 0.0f32;
        pilot
            .required_ship()
            .get_shield_status_max_health(&mut shield, &mut max_shield);
        let mut flee = (pilot.own_ship.get_hit_points() + shield)
            / (pilot.own_ship.get_max_hit_points() + max_shield)
            < job.flee_when_hull_damaged_percent.get();
        if flee {
            self.reason.set(ShipAiIContentCallbackFleeReason::Damaged);
        }
        if pilot.targets.threat.get()
            > pilot
                .personality
                .get_toughness_ratio(job.flee_scene_threat_style.get())
        {
            flee = true;
            self.reason
                .set(ShipAiIContentCallbackFleeReason::SceneTooTough);
        }
        if job.flee_no_weapons_style.get() && !pilot.weapons.has_weapons() {
            flee = true;
            self.reason.set(ShipAiIContentCallbackFleeReason::NoWeapons);
        }
        if flee {
            status = EvaluateResult::Required;
        }
        status
    }
    fn update(&self) -> BehaviorStatus {
        let pilot = &self.base.pilot;
        let manager = self.base.manager();
        let delta_time = self.base.delta_time.get();
        if !self.started.get() {
            self.started.set(true);
            let mut range = 500.0f32;
            let mut destination_type = FleeDestinationType::None;
            let mut destination_object = ObjectId::none();
            let mut destination_position = Vector::default();
            if !manager.request_flee_destination(
                self.reason.get(),
                &mut destination_type,
                &mut destination_position,
                &mut destination_object,
                &mut range,
            ) {
                destination_type = FleeDestinationType::Position;
                let center = pilot.own_ship.get_center();
                destination_position = Vector::new(center.x + 10000.0, center.y, center.z);
                range = 500.0;
            }
            self.destination_type.set(destination_type);
            match destination_type {
                FleeDestinationType::Object | FleeDestinationType::Position => {
                    let directive = ShipAiGotoDirective::new();
                    if destination_type == FleeDestinationType::Position {
                        directive.goto_type.set(GotoType::Position);
                        directive.position.set(destination_position);
                    } else {
                        directive.goto_type.set(GotoType::Object);
                        directive.target.set(destination_object);
                    }
                    directive.range.set(range);
                    self.resume_saved_directive.set(false);
                    let current = manager.get_current_directive();
                    let goto = manager.goto();
                    if current.behavior.get() == BehaviorType::Goto
                        && goto.get_directive(&self.saved_goto)
                    {
                        self.resume_saved_directive.set(true);
                    }
                    let operation: Rc<dyn ShipAiOperation> = directive;
                    goto.set_directive(&operation);
                    goto.activate();
                }
                FleeDestinationType::Dock => {
                    let directive = ShipAiDockDirective::new();
                    directive.target.set(destination_object);
                    self.resume_saved_directive.set(false);
                    let current = manager.get_current_directive();
                    let dock = manager.dock();
                    if current.behavior.get() == BehaviorType::Dock
                        && dock.get_directive(&self.saved_dock)
                    {
                        self.resume_saved_directive.set(true);
                    }
                    let operation: Rc<dyn ShipAiOperation> = directive;
                    dock.set_directive(&operation);
                    dock.activate();
                }
                FleeDestinationType::None => {
                    Log::error(
                        "FleeBehavior.Update has an uninitialized flee type from the callback.",
                    );
                }
            }
        }

        if self.fleeing_with_leader.get() {
            let formation = self.formation();
            formation.activate();
            formation.behavior_base().delta_time.set(delta_time);
            formation.update();
        } else {
            let result = match self.destination_type.get() {
                FleeDestinationType::Object | FleeDestinationType::Position => {
                    let goto = manager.goto();
                    goto.behavior_base().delta_time.set(delta_time);
                    goto.update()
                }
                FleeDestinationType::Dock => {
                    let dock = manager.dock();
                    dock.behavior_base().delta_time.set(delta_time);
                    dock.update()
                }
                FleeDestinationType::None => BehaviorStatus::Finished,
            };
            if result == BehaviorStatus::Finished || result == BehaviorStatus::Failed {
                self.started.set(false);
                manager.set_behavior_result(BehaviorType::Flee);
                self.base.result.set(BehaviorStatus::Finished);
                return BehaviorStatus::Finished;
            }
        }
        self.base.result.set(BehaviorStatus::Running);
        BehaviorStatus::Running
    }
    fn notify(&self, event: &Rc<dyn BehaviorEvent>) {
        if self.fleeing_with_leader.get() {
            self.formation().notify(event);
            return;
        }
        match self.destination_type.get() {
            FleeDestinationType::Object | FleeDestinationType::Position => {
                self.base.manager().goto().notify(event);
            }
            FleeDestinationType::Dock => {
                self.base.manager().dock().notify(event);
            }
            FleeDestinationType::None => {
                Log::error("FleeBehavior.Notify failed because of uninitialized values.");
            }
        }
    }
    fn activate(&self) {
        if self.started.get() {
            let destination_type = self.destination_type.get();
            if self.fleeing_with_leader.get() {
                self.formation().activate();
            } else if destination_type == FleeDestinationType::Object
                || destination_type == FleeDestinationType::Position
            {
                self.base.manager().goto().activate();
            } else if destination_type == FleeDestinationType::Dock {
                self.base.manager().dock().activate();
            }
        }
    }
    fn deactivate(&self) {
        if self.fleeing_with_leader.get() {
            self.formation().deactivate();
            return;
        }
        let manager = self.base.manager();
        match self.destination_type.get() {
            FleeDestinationType::Object | FleeDestinationType::Position => {
                let goto = manager.goto();
                goto.deactivate();
                let current = manager.get_current_directive();
                if current.behavior.get() == BehaviorType::Goto && self.resume_saved_directive.get()
                {
                    let operation: Rc<dyn ShipAiOperation> = self.saved_goto.clone();
                    goto.set_directive(&operation);
                }
            }
            FleeDestinationType::Dock => {
                let dock = manager.dock();
                dock.deactivate();
                dock.finish();
                let current = manager.get_current_directive();
                if current.behavior.get() == BehaviorType::Dock && self.resume_saved_directive.get()
                {
                    let operation: Rc<dyn ShipAiOperation> = self.saved_dock.clone();
                    dock.set_directive(&operation);
                }
            }
            FleeDestinationType::None => {}
        }
    }
}
