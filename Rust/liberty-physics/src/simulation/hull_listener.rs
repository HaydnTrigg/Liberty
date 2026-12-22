use std::any::Any;

use crate::simulation::*;

pub trait HullListener: Any {
    fn min_list_index(&self) -> u32;
    fn set_min_list_index(&self, index: u32);
    fn get_hull_element_type(&self) -> HullElementType;
    fn hull_limit_exceeded_event(&self, hull_intrusion_value: f32);
    fn hull_manager_is_going_to_be_deleted_event(&self);
    fn hull_manager_is_reset(&self, _value_shift: f32, _center_value_shift: f32) {}
}
