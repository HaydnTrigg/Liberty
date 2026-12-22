use crate::GameRandom;
use crate::common::ObjectId;
use crate::common::ai::FleeDestinationType;
use crate::content::ControlledObject;
use crate::content::IReferenceCounted;
use crate::content::NpcDirectives;
use crate::content::NpcRanges;
use crate::content::VectorSet;
use crate::content::bases::BaseInfo;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcDirectiveType;
use crate::content::directives::NpcGotoDirective;
use crate::content::meta_behaviors::MetaBehavior;
use crate::content::meta_behaviors::MetaBehaviorBase;
use crate::content::meta_behaviors::MetaBehaviorParameters;
use crate::content::meta_behaviors::RouteBehavior;
use crate::content::meta_behaviors::RouteBehaviorBase;
use crate::content::space::SpawnPlaces;
use crate::server::ShipAiDirectivePriority;
use crate::server::space::Zones;
use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct WanderBehavior {
    pub this: Weak<Self>,
    pub base: RouteBehaviorBase,
    pub directive: RefCell<Option<Rc<dyn NpcDirective>>>,
    pub zone: Option<Vec<u32>>,
    pub radius: Cell<f32>,
    pub max_radius: Cell<f32>,
    pub height: f32,
}

impl WanderBehavior {
    pub const WANDER_RADIUS: f32 = 1500.0;
    pub const WANDER_MAX_RADIUS: f32 = 3000.0;
    pub const WANDER_HEIGHT: f32 = 500.0;
    pub fn new(other: &Rc<WanderBehavior>) -> Rc<Self> {
        let route: Rc<dyn RouteBehavior> = other.clone();
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RouteBehaviorBase::new_other(&route),
            directive: RefCell::new(other.directive.borrow().clone()),
            zone: other.zone.clone(),
            radius: Cell::new(other.radius.get()),
            max_radius: Cell::new(other.max_radius.get()),
            height: other.height,
        })
    }
    pub fn new_parameters(parameters: &Rc<MetaBehaviorParameters>) -> Rc<Self> {
        let base = RouteBehaviorBase::new(parameters);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            directive: RefCell::new(None),
            zone: parameters.zone.borrow().clone(),
            radius: Cell::new(Self::WANDER_RADIUS),
            max_radius: Cell::new(Self::WANDER_MAX_RADIUS),
            height: Self::WANDER_HEIGHT,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<WanderBehavior> {
        WanderBehavior::new(&self.rc())
    }
    pub fn set_wander_goto(position: Vector, range: f32) -> Rc<dyn NpcGotoDirective> {
        let goto_directive = NpcDirectiveBase::create_with_priority_npc_directive_type_npc_goto_directive_directive_priority(NpcDirectiveType::GotoPosition, ShipAiDirectivePriority::MayFight);
        goto_directive.set_target_vector_f32_f32_object_id_bool_bool(
            position,
            range,
            -1.0,
            ObjectId::none(),
            false,
            false,
        );
        let operation = &goto_directive.npc_goto_directive_base().operation;
        operation.force_cruise.set(false);
        operation.no_cruise.set(true);
        operation.keep_moving.set(true);
        goto_directive
    }
    fn set_directive(&self, directive: Rc<dyn NpcGotoDirective>) {
        let directive: Rc<dyn NpcDirective> = directive;
        *self.directive.borrow_mut() = Some(directive);
    }
}

impl MetaBehavior for WanderBehavior {
    fn meta_behavior_base(&self) -> &MetaBehaviorBase {
        &self.base.base
    }
    fn meta_behavior_rc(&self) -> Rc<dyn MetaBehavior> {
        self.rc()
    }
    fn clone_behavior(&self) -> Option<Rc<dyn MetaBehavior>> {
        Some(WanderBehavior::duplicate(self))
    }
    fn apply(&self) {
        let position = self.required_owner().get_position();
        let mut nearest = Vector::default();

        if SpawnPlaces::find_near_object(
            self.required_owner().required_system().get_id(),
            position,
            NpcRanges::WANDER_CLEARANCE,
            &mut nearest,
        ) {
            let mut away = position - nearest;
            away.normalize();
            away *= 200.0;

            self.set_directive(Self::set_wander_goto(position + away, 100.0));
        } else {
            let mut center = position;
            center.y = self.height;
            let mut points = [Vector::default(); 16];
            SpawnPlaces::get_wander_points(
                center,
                self.radius.get(),
                self.max_radius.get(),
                &mut points,
            );

            let mut found = false;
            let tried: Rc<VectorSet<u32>> = VectorSet::new();

            let mut tries = 0u32;
            while tries < 16 && !found {
                let mut index = GameRandom::next(16) as u32;
                while tried.base.borrow().contains(&(index & 15)) {
                    index = index.wrapping_add(1);
                }
                index &= 15;
                tried.add_unique(&index);

                if (self.zone.is_none()
                    || Zones::classify_point(
                        self.zone.as_ref().unwrap()[0],
                        points[index as usize],
                    ) < 1.0)
                    && SpawnPlaces::is_way_clear(
                        position,
                        points[index as usize],
                        &self.required_owner().required_system(),
                    )
                {
                    found = true;

                    self.set_directive(Self::set_wander_goto(points[index as usize], 500.0));
                    if self.radius.get() < Self::WANDER_RADIUS {
                        self.max_radius.set(Self::WANDER_MAX_RADIUS);
                        self.radius.set(Self::WANDER_RADIUS);
                    }
                }
                tries += 1;
            }

            if !found {
                if self.radius.get() > 100.0 {
                    let delay = NpcDirectiveBase::create_with_priority(
                        NpcDirectiveType::Delay,
                        ShipAiDirectivePriority::MayFight,
                    );
                    delay.set_delay(0.5);
                    let delay: Rc<dyn NpcDirective> = delay;
                    *self.directive.borrow_mut() = Some(delay);
                    self.radius.set(self.radius.get() * 0.5);
                    self.max_radius.set(self.max_radius.get() * 0.5);
                } else {
                    self.max_radius.set(Self::WANDER_MAX_RADIUS);
                    self.radius.set(Self::WANDER_RADIUS);
                    if let Some(zone) = &self.zone {
                        let zone_center = Zones::get_position(zone[0]);
                        let mut delta = zone_center - position;

                        let target = if delta.magnitude_squared() > 1000000.0 {
                            delta.normalize();
                            delta *= 1000.0;
                            position + delta
                        } else {
                            zone_center
                        };

                        self.set_directive(Self::set_wander_goto(target, 250.0));
                    }
                }
            }
        }

        self.required_owner().cancel_directives();
        let directive = self
            .directive
            .borrow()
            .clone()
            .expect("The behavior has given no directive.");
        self.required_owner().add_directive(&directive);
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

impl RouteBehavior for WanderBehavior {
    fn route_behavior_base(&self) -> &RouteBehaviorBase {
        &self.base
    }
    fn route_behavior_rc(&self) -> Rc<dyn RouteBehavior> {
        self.rc()
    }
}

impl IReferenceCounted for WanderBehavior {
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
