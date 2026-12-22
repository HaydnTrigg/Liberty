#[derive(Clone, Copy, Default)]
pub struct EquipStatus {
    pub active: bool,
    pub destroyed: bool,
    pub disabled: bool,
    pub refire_ready: bool,
    pub no_ammo: bool,
    pub powered: bool,
}
