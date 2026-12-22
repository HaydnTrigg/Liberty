use crate::GameRandom;
use crate::common::BaseWatcher;
use crate::common::ControlExclusion;
use crate::common::DirectiveInfo;
use crate::common::DirectiveInfoKind;
use crate::common::EquippedObject;
use crate::common::GameMode;
use crate::common::Hierarchy;
use crate::common::LaunchTimes;
use crate::common::ObjectAction;
use crate::common::ObjectActionBase;
use crate::common::ObjectType;
use crate::common::PhysicsSystem;
use crate::common::PhysicsSystemControllerState;
use crate::common::PhysicsSystemIController;
use crate::common::SpaceObject;
use crate::common::TerminalType;
use crate::common::Watcher;
use crate::common::ai::BehaviorManager;
use crate::common::ai::BehaviorType;
use crate::common::object_action_destruct;
use crate::server::ShipAiIDirectiveCallback;
use crate::server::ShipAiLaunchDirective;
use crate::server::ShipAiOperation;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_physics::world::IPhysicsControllerUser;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LAUNCH_LAUNCH_EXCLUSION_RING: Cell<ControlExclusion> = Cell::new(ControlExclusion::all());
    static LAUNCH_LAUNCH_EXCLUSION_DIRECTIVE: Cell<ControlExclusion> = Cell::new(ControlExclusion { scripted: true, player: true, ..Default::default() });
}

pub struct Launch {
    pub this: Weak<Self>,
    pub base: ObjectActionBase,
    pub ship: Rc<Watcher<Rc<dyn SpaceObject>>>,
    pub base_2: Rc<dyn EquippedObject>,
    pub base_type: ObjectType,
    pub dock_index: i32,
    pub elapsed_time: Cell<f32>,
    pub position: Cell<Vector>,
    pub direction: Cell<Vector>,
    pub instant: Cell<bool>,
    pub done: Cell<bool>,
    pub orientation: Cell<Matrix3>,
    pub coast_distance: Cell<f32>,
    pub controller_state: Rc<PhysicsSystemControllerState>,
}

impl Launch {
    pub fn launch_exclusion_ring() -> ControlExclusion {
        LAUNCH_LAUNCH_EXCLUSION_RING.with(Cell::get)
    }
    pub fn set_launch_exclusion_ring(value: ControlExclusion) {
        LAUNCH_LAUNCH_EXCLUSION_RING.with(|cell| cell.set(value));
    }
    pub fn launch_exclusion_directive() -> ControlExclusion {
        LAUNCH_LAUNCH_EXCLUSION_DIRECTIVE.with(Cell::get)
    }
    pub fn set_launch_exclusion_directive(value: ControlExclusion) {
        LAUNCH_LAUNCH_EXCLUSION_DIRECTIVE.with(|cell| cell.set(value));
    }
    pub fn new(
        object: Option<&Rc<dyn SpaceObject>>,
        from: Rc<dyn EquippedObject>,
        index: i32,
    ) -> Rc<Self> {
        let ship_watcher: Rc<Watcher<Rc<dyn SpaceObject>>> = Watcher::new(object);
        let base_type = from.get_object_type();
        let dock_index = if base_type == ObjectType::DockingRing {
            1
        } else {
            index
        };
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ObjectActionBase::new(),
            ship: ship_watcher,
            base_2: from,
            base_type,
            dock_index,
            elapsed_time: Cell::new(0.0),
            position: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            direction: Cell::new(Vector::new(0.0, 0.0, 0.0)),
            instant: Cell::new(false),
            done: Cell::new(false),
            orientation: Cell::new(Matrix3::identity()),
            coast_distance: Cell::new(0.0),
            controller_state: PhysicsSystemControllerState::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn required_ship(&self) -> Rc<dyn SpaceObject> {
        self.ship.get().expect("The launching ship is gone.")
    }
    pub fn start(&self) {
        let object = self.required_ship().required_common_object();
        if self.base_type == ObjectType::DockingRing {
            object.enable_collisions(false);
            object
                .as_equipped_object()
                .expect("The ship is not an equipped object.")
                .equipped_object_base()
                .control_exclusion
                .set(Self::launch_exclusion_ring());
            self.required_ship().set_throttle(0.0);
            let mut position = self.position.get();
            let mut orientation = self.orientation.get();
            self.base_2
                .get_launch_point(&mut position, &mut orientation, self.dock_index);
            self.orientation.set(orientation);
            position += -orientation.get_k() * LaunchTimes::LAUNCH_OFFSET;
            let mut mount = Vector::default();
            let instance = object.engine_object_base().instance.borrow().clone();
            Hierarchy::hardpoint_position(instance.as_ref(), Some("hpmount"), &mut mount);
            position += object.get_position() - mount;
            self.position.set(position);
            self.direction.set(orientation.get_k());
            self.coast_distance
                .set(LaunchTimes::LAUNCH_SPEED * LaunchTimes::LAUNCH_COAST_TIME);
            let controller: Rc<dyn PhysicsSystemIController> = self.rc();
            <dyn PhysicsSystemIController>::register(&controller, &object);
            self.instant.set(
                !self
                    .base_2
                    .equipped_archetype()
                    .archetype_equipped_object_base()
                    .docking_camera
                    .get(),
            );
        } else if self.base_type == ObjectType::Station || self.base_type == ObjectType::Capital {
            let directive = ShipAiLaunchDirective::new();
            directive.target.set(self.base_2.get_id());
            directive.index.set(self.dock_index);
            directive.terminal.set(TerminalType::Berth);
            if let Some(behavior) = BehaviorManager::get_or_create(Some(&self.required_ship())) {
                let callback: Rc<dyn ShipAiIDirectiveCallback> = self.rc();
                behavior.set_directive_callback(Some(&callback));
                object
                    .as_equipped_object()
                    .expect("The ship is not an equipped object.")
                    .equipped_object_base()
                    .control_exclusion
                    .set(Self::launch_exclusion_directive());
                let directive_info = DirectiveInfo::new();
                directive_info.kind.set(DirectiveInfoKind::Behavior);
                directive_info
                    .fire_weapons
                    .set(directive.base.fire_weapons.get());
                directive_info.behavior.set(BehaviorType::Launch);
                let operation: Rc<dyn ShipAiOperation> = directive;
                behavior.set_current_directive(&directive_info, Some(&operation));
            }
        }
    }
}

impl ObjectAction for Launch {
    fn object_action_base(&self) -> &ObjectActionBase {
        &self.base
    }
    fn object_action_rc(&self) -> Rc<dyn ObjectAction> {
        self.rc()
    }
    fn update(&self, _delta: f32) -> bool {
        if self.ship.get().is_none() {
            self.done.set(true);
        } else if self.base_type == ObjectType::DockingRing {
            if !self.instant.get() {
                self.done.set(
                    LaunchTimes::LAUNCH_DECELERATION_TIME + LaunchTimes::LAUNCH_COAST_TIME
                        <= self.elapsed_time.get(),
                );
                if self.done.get() {
                    self.required_ship().set_throttle(1.0);
                    let object = self.required_ship().required_common_object();
                    PhysicsSystem::add_to_velocity(
                        &object,
                        object.get_orientation().get_k() * -LaunchTimes::LAUNCH_SPEED,
                    );
                }
            }
            if self.done.get() {
                let object = self.required_ship().required_common_object();
                if !GameMode::is_single_player() && self.required_ship().is_player() {
                    let mut turned = self.required_ship().get_orientation();
                    turned.y_rotate_right(GameRandom::next_single_minimum_limit(
                        -MathConstants::PI / 8.0,
                        MathConstants::PI / 8.0,
                    ));
                    turned.x_rotate_right(GameRandom::next_single_minimum_limit(
                        -MathConstants::PI / 8.0,
                        MathConstants::PI / 8.0,
                    ));
                    object.beam_object(self.required_ship().get_center_of_mass(), turned, false);
                }
                object.enable_collisions(true);
                object
                    .as_equipped_object()
                    .expect("The ship is not an equipped object.")
                    .equipped_object_base()
                    .control_exclusion
                    .set(ControlExclusion::none());
                self.required_ship()
                    .report_launch_complete(self.base_2.get_id());
                self.required_ship().set_throttle(1.0);
                if let Some(behavior) = BehaviorManager::get_or_create(Some(&self.required_ship()))
                {
                    behavior.update_current_behavior_throttle(1.0);
                }
            } else {
                PhysicsSystemIController::wakeup(self);
            }
        }
        !self.done.get()
    }
    fn get_id(&self) -> Option<String> {
        Some("Launch".to_string())
    }
    fn destruct(&self) {
        if self.ship.get().is_some()
            && let Some(behavior) = BehaviorManager::get_or_create(Some(&self.required_ship()))
        {
            let callback: Rc<dyn ShipAiIDirectiveCallback> = self.rc();
            behavior.remove_directive_callback(Some(&callback));
        }
        BaseWatcher::delete(&*self.ship);
        self.controller_state.delete();
        object_action_destruct(self);
    }
}

impl PhysicsSystemIController for Launch {
    fn controller_state(&self) -> Rc<PhysicsSystemControllerState> {
        self.controller_state.clone()
    }
}

impl IPhysicsControllerUser for Launch {
    fn simulate(&self, delta_time: f32) {
        let delta = delta_time;
        if self.base_type == ObjectType::DockingRing {
            self.elapsed_time.set(self.elapsed_time.get() + delta);
        }
        if self.ship.get().is_none() {
            return;
        }
        let object = self.required_ship().required_common_object();
        if self.instant.get() {
            object.beam_object(self.position.get(), self.orientation.get(), false);
            self.done.set(true);
            return;
        }

        let elapsed_time = self.elapsed_time.get();
        let distance = if elapsed_time < LaunchTimes::LAUNCH_DECELERATION_TIME {
            let left = LaunchTimes::LAUNCH_DECELERATION_TIME - elapsed_time;
            let fraction = left / LaunchTimes::LAUNCH_DECELERATION_TIME;
            LaunchTimes::LAUNCH_DECELERATION * fraction * fraction
                + LaunchTimes::LAUNCH_SPEED * left
                + self.coast_distance.get()
        } else {
            (LaunchTimes::LAUNCH_COAST_TIME + LaunchTimes::LAUNCH_DECELERATION_TIME - elapsed_time)
                / LaunchTimes::LAUNCH_COAST_TIME
                * self.coast_distance.get()
        };
        object.beam_object(
            self.position.get() + self.direction.get() * distance,
            self.orientation.get(),
            false,
        );
    }
}

impl ShipAiIDirectiveCallback for Launch {
    fn directive_event(&self) {
        if self.ship.get().is_some() {
            self.required_ship()
                .required_common_object()
                .as_equipped_object()
                .expect("The ship is not an equipped object.")
                .equipped_object_base()
                .control_exclusion
                .set(ControlExclusion::none());
            self.required_ship()
                .report_launch_complete(self.base_2.get_id());
            self.done.set(true);
        }
    }
}
