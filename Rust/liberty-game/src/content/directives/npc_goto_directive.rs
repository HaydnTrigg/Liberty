use crate::common::ObjectId;
use crate::common::StringId;
use crate::content::directives::NpcDirective;
use crate::content::directives::NpcDirectiveBase;
use crate::content::directives::NpcGotoPositionDirective;
use crate::content::directives::NpcGotoShipDirective;
use crate::content::directives::NpcGotoSplineDirective;
use crate::server::GotoType;
use crate::server::ShipAiGotoDirective;
use liberty_engine::mathematics::Vector;
use std::any::Any;
use std::cell::Cell;
use std::rc::Rc;

pub struct NpcGotoDirectiveBase {
    pub base: NpcDirectiveBase,
    pub operation: Rc<ShipAiGotoDirective>,
    pub report: Cell<StringId>,
}

impl NpcGotoDirectiveBase {
    pub fn new() -> Self {
        Self {
            base: NpcDirectiveBase::new(),
            operation: ShipAiGotoDirective::new(),
            report: Cell::new(StringId::None),
        }
    }
}

impl Default for NpcGotoDirectiveBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait NpcGotoDirective: NpcDirective {
    fn npc_goto_directive_base(&self) -> &NpcGotoDirectiveBase;
    fn npc_goto_directive_rc(&self) -> Rc<dyn NpcGotoDirective>;
    fn set_target(&self, target: ObjectId, range: f32, thrust: f32) {
        let operation = &self.npc_goto_directive_base().operation;
        operation.goto_type.set(GotoType::Object);
        operation.target.set(target);
        operation.range.set(range);
        operation.keep_moving.set(false);
        operation.thrust.set(thrust);
    }
    fn set_target_vector_f32_f32_object_id_bool_bool(
        &self,
        position: Vector,
        range: f32,
        thrust: f32,
        pace_object: ObjectId,
        no_cruise: bool,
        force_cruise: bool,
    ) {
        let operation = &self.npc_goto_directive_base().operation;
        operation.goto_type.set(GotoType::Position);
        operation.position.set(position);
        operation.range.set(range);
        operation.thrust.set(thrust);
        operation.keep_moving.set(false);
        if pace_object.is_valid() {
            operation.pace_object.set(pace_object);
        }
        operation.no_cruise.set(no_cruise);
        operation.force_cruise.set(force_cruise);
    }
}

pub fn npc_goto_directive_of(directive: &Rc<dyn NpcDirective>) -> Option<Rc<dyn NpcGotoDirective>> {
    let any = directive.clone() as Rc<dyn Any>;
    let any = match any.downcast::<NpcGotoShipDirective>() {
        Ok(directive) => return Some(directive),
        Err(any) => any,
    };
    let any = match any.downcast::<NpcGotoSplineDirective>() {
        Ok(directive) => return Some(directive),
        Err(any) => any,
    };
    match any.downcast::<NpcGotoPositionDirective>() {
        Ok(directive) => Some(directive),
        Err(_) => None,
    }
}
