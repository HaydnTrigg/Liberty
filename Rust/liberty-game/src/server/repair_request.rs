#[derive(Clone, Default)]
pub struct RepairRequest {
    pub hull: bool,
    pub groups: Vec<u16>,
    pub equipment: Vec<u16>,
}
