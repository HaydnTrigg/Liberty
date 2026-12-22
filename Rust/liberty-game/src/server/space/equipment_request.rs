#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(i32)]
pub enum EquipmentRequest {
    #[default]
    EquipmentScan = 0,
    EquipmentCloak = 1,
    EquipmentLights = 2,
}
