use crate::common::BaseId;
use crate::common::ObjectId;
use crate::common::ObjectType;
use crate::common::ai::FleeDestinationType;
use crate::content::ControlledObject;
use crate::content::DirectiveList;
use crate::content::GuideBehavior;
use crate::content::GuideBehaviorBase;
use crate::content::IReferenceCounted;
use crate::content::NpcDirectives;
use crate::content::NpcShip;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcDockDirective;
use crate::content::meta_behaviors::DockGuideDefinition;
use crate::content::meta_behaviors::GotoGuideBehavior;
use crate::content::meta_behaviors::GotoGuideBehaviorBase;
use crate::content::meta_behaviors::GotoGuideDefinition;
use crate::content::meta_behaviors::GuideState;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::goto_guide_behavior_apply;
use crate::content::meta_behaviors::goto_guide_behavior_efresh;
use crate::content::meta_behaviors::goto_guide_behavior_handle_event;
use crate::server::ControllerMessage;
use crate::server::ShipAiDirectivePriority;
use crate::server::messages::DockedMessage;
use crate::server::messages::HeartbeatMessage;
use crate::server::messages::JumpOutMessage;
use crate::server::messages::TradelaneEnterMessage;
use crate::server::space::SpaceObjects;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DockGuideBehavior {
    pub this: Weak<Self>,
    pub base: GotoGuideBehaviorBase,
    pub dock_target: ObjectId,
    pub dock_state_changed: Cell<bool>,
    pub docking_started: Cell<bool>,
}

impl DockGuideBehavior {
    pub fn new(definition: &Rc<DockGuideDefinition>) -> Rc<Self> {
        let goto_definition: Rc<dyn GotoGuideDefinition> = definition.clone();
        let behavior = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GotoGuideBehaviorBase::new_definition(&goto_definition),
            dock_target: definition.dock_target.get(),
            dock_state_changed: Cell::new(false),
            docking_started: Cell::new(false),
        });

        behavior.refresh_own_default();
        if let Some(owner) = behavior.meta_behavior_base().owner()
            && let Some(system) = owner.get_system()
        {
            GotoGuideBehaviorBase::plan_guide_waypoints_into(
                &system,
                owner.get_position(),
                behavior.base.destination.get(),
                &behavior.base.waypoints,
            );
        }
        behavior
    }
    pub fn new_dock_guide_behavior(other: &Rc<DockGuideBehavior>) -> Rc<Self> {
        let goto_behavior: Rc<dyn GotoGuideBehavior> = other.clone();
        let behavior = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: GotoGuideBehaviorBase::new(&goto_behavior),
            dock_target: other.dock_target,
            dock_state_changed: Cell::new(other.dock_state_changed.get()),
            docking_started: Cell::new(false),
        });

        behavior.refresh_own_default();
        behavior
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_dock_state(&self, state: GuideState) {
        let base = &self.base;
        if base.state.get() != state {
            base.last_state.set(base.state.get());
            base.state.set(state);
            self.dock_state_changed.set(true);
        }
    }
    pub fn clone_default(&self) -> Rc<DockGuideBehavior> {
        DockGuideBehavior::new_dock_guide_behavior(&self.rc())
    }
    fn refresh_own_default(&self) {
        let mut orientation = Matrix3::default();

        goto_guide_behavior_efresh(self);
        let mut destination = self.base.destination.get();
        SpaceObjects::get_location_orientation(
            self.dock_target,
            &mut destination,
            &mut orientation,
        );
        self.base.destination.set(destination);
    }
    fn forward_unless_docking(&self, message: &Rc<dyn ControllerMessage>) {
        if !self.docking_started.get() {
            goto_guide_behavior_handle_event(self, message);
        }
    }
}

impl MetaBehavior for DockGuideBehavior {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase {
        &self.base.base.base
    }
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior> {
        self.rc()
    }
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        Some(self.clone_default())
    }
    fn apply(&self) {
        if !self.docking_started.get() {
            goto_guide_behavior_apply(self);
        }

        if self.dock_state_changed.get() && !self.required_owner().in_trade_lane() {
            if self.base.state.get() == GuideState::Docking {
                let directives = DirectiveList::new();
                let dock = (NpcDirectiveBase::require(NpcDirectiveType::Dock) as Rc<dyn Any>)
                    .downcast::<NpcDockDirective>()
                    .expect("Specified cast is not valid.");
                dock.set_target(self.dock_target, ObjectId::none());
                let directive: Rc<dyn NpcDirective> = dock;
                *self.base.directive.borrow_mut() = Some(directive.clone());
                directives.base.borrow_mut().push(directive);
                self.required_owner()
                    .set_directives(&directives, ShipAiDirectivePriority::HoldFire);
            }
            self.dock_state_changed.set(false);
        }
    }
    fn reset(&self) {
        crate::content::meta_behaviors::goto_guide_behavior_eset(self)
    }
    fn directive_event(&self) {
        crate::content::meta_behaviors::goto_guide_behavior_directive_event(self)
    }
    fn handle_event(&self, message: &Rc<dyn ControllerMessage>) {
        let any = message.clone() as Rc<dyn Any>;
        if any.is::<HeartbeatMessage>() {
            match self.base.state.get() {
                GuideState::Docked => self.meta_behavior_base().done.set(true),
                GuideState::AtDestination => {
                    self.docking_started.set(true);
                    self.meta_behavior_base().done.set(false);
                    self.set_dock_state(GuideState::Docking);
                }
                _ => self.forward_unless_docking(message),
            }
        } else if let Ok(dock) = any.clone().downcast::<DockedMessage>() {
            if self.base.state.get() != GuideState::Docking {
                self.forward_unless_docking(message);
            } else {
                let mut object_type = ObjectType::None;
                if dock.ship.get() == self.required_owner().get_id()
                    && SpaceObjects::get_type(self.dock_target, &mut object_type)
                {
                    let mut base = BaseId::none();
                    SpaceObjects::get_docking_target(self.dock_target, &mut base);
                    if (object_type == ObjectType::Station
                        && dock.target.get().is_valid()
                        && base == dock.target.get())
                        || (object_type == ObjectType::DockingRing
                            && self.dock_target == dock.host.get())
                    {
                        self.set_dock_state(GuideState::Docked);
                    }
                }
            }
        } else if let Ok(jump) = any.clone().downcast::<JumpOutMessage>() {
            if self.base.state.get() != GuideState::Docking {
                self.forward_unless_docking(message);
            } else {
                let mut object_type = ObjectType::None;
                if jump.ship.get() == self.required_owner().get_id()
                    && SpaceObjects::get_type(self.dock_target, &mut object_type)
                    && object_type.is_gate()
                    && self.dock_target == jump.gate.get()
                {
                    self.set_dock_state(GuideState::Docked);
                }
            }
        } else if let Ok(lane) = any.downcast::<TradelaneEnterMessage>() {
            if self.base.state.get() != GuideState::Docking {
                self.forward_unless_docking(message);
            } else if lane.base.ship.get() == self.required_owner().get_id()
                && lane.base.first_ring.get() == self.dock_target
            {
                self.set_dock_state(GuideState::Docked);
            }
        } else {
            self.forward_unless_docking(message);
        }

        if self.dock_state_changed.get() {
            self.apply();
        }
    }
    fn set_owner(&self, owner: Option<Rc<NpcShip>>) {
        crate::content::meta_behaviors::goto_guide_behavior_set_owner(self, owner)
    }
    fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        crate::content::meta_behaviors::goto_guide_behavior_get_destination(
            self, kind, position, object_id, radius,
        )
    }
    fn destruct(&self) {
        crate::content::meta_behaviors::goto_guide_behavior_destruct(self)
    }
}

impl GuideBehavior for DockGuideBehavior {
    fn guide_behavior_base(&self) -> &GuideBehaviorBase {
        &self.base.base
    }
    fn guide_behavior_rc(&self) -> Rc<dyn GuideBehavior> {
        self.rc()
    }
}

impl GotoGuideBehavior for DockGuideBehavior {
    fn goto_guide_behavior_base(&self) -> &GotoGuideBehaviorBase {
        &self.base
    }
    fn goto_guide_behavior_rc(&self) -> Rc<dyn GotoGuideBehavior> {
        self.rc()
    }
    fn refresh(&self) {
        self.refresh_own_default();
    }
}

impl IReferenceCounted for DockGuideBehavior {
    fn reference_count(&self) -> i32 {
        crate::content::meta_behaviors::meta_behavior_eference_count(self)
    }
    fn set_reference_count(&self, value: i32) {
        crate::content::meta_behaviors::meta_behavior_set_reference_count(self, value)
    }
    fn delete(&self) {
        crate::content::meta_behaviors::meta_behavior_delete(self)
    }
}
