use crate::Guid;

pub struct NetworkApplication;

impl NetworkApplication {
    pub const APPLICATION_ID: Guid = Guid::from_u128(0xA690F026_26F0_4E57_ACA0_ECF868E48D21);
}
