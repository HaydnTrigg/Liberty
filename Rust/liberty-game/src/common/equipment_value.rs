use crate::common::MunitionKind;
use crate::common::ObjectId;

#[derive(Clone, Copy, Default)]
pub struct EquipmentValue {
    pub as_float: f32,
    pub as_int: i32,
    pub as_object_id: ObjectId,
    pub as_munition_kind: MunitionKind,
    pub as_bool: bool,
}
