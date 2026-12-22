use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::IReferenceCounted;
use crate::content::NpcDirectives;
use crate::content::bases::BaseInfo;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::RouteBehavior;
use crate::content::meta_behaviors::RouteBehaviorBase;
use crate::server::ShipAiDirectivePriority;
use liberty_engine::mathematics::Vector;
use std::rc::Rc;
use std::rc::Weak;

pub struct NothingBehavior {
    pub this: Weak<Self>,
    pub base: RouteBehaviorBase,
    pub directive: Rc<dyn NpcDirective>,
}

impl NothingBehavior {
    pub fn new(other: &Rc<NothingBehavior>) -> Rc<Self> {
        let route: Rc<dyn RouteBehavior> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RouteBehaviorBase::new_other(&route),
            directive: other.directive.clone(),
        })
    }
    pub fn new_parameters(parameters: &Rc<MetaBehaviorParameters>) -> Rc<Self> {
        let base = RouteBehaviorBase::new(parameters);
        let delay = NpcDirectiveBase::create_with_priority(
            NpcDirectiveType::Delay,
            ShipAiDirectivePriority::MayFight,
        );
        delay.set_delay(10000.0);
        let directive: Rc<dyn NpcDirective> = delay;
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            directive,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<NothingBehavior> {
        NothingBehavior::new(&self.rc())
    }
}

impl MetaBehavior for NothingBehavior {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase {
        &self.base.base
    }
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior> {
        self.rc()
    }
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        Some(NothingBehavior::duplicate(self))
    }
    fn apply(&self) {
        self.required_owner().cancel_directives();
        self.required_owner().add_directive(&self.directive);
        self.required_owner().restart_directives();
    }
    fn reset(&self) {
        crate::content::meta_behaviors::route_behavior_eset(self)
    }
    fn directive_event(&self) {
        self.apply();
    }
    fn get_destination(
        &self,
        kind: &mut FleeDestinationType,
        position: &mut Vector,
        object_id: &mut ObjectId,
        radius: &mut f32,
    ) -> bool {
        crate::content::meta_behaviors::route_behavior_get_destination(
            self, kind, position, object_id, radius,
        )
    }
    fn get_route(
        &self,
        home: &mut ObjectId,
        destination: &mut ObjectId,
        home_base: &mut Option<Rc<BaseInfo>>,
        destination_base: &mut Option<Rc<BaseInfo>>,
    ) {
        crate::content::meta_behaviors::route_behavior_get_route(
            self,
            home,
            destination,
            home_base,
            destination_base,
        )
    }
}

impl RouteBehavior for NothingBehavior {
    fn route_behavior_base(&self) -> &RouteBehaviorBase {
        &self.base
    }
    fn route_behavior_rc(&self) -> Rc<dyn RouteBehavior> {
        self.rc()
    }
}

impl IReferenceCounted for NothingBehavior {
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
