use crate::common::IdMaker;

pub struct NicknameId;

impl NicknameId {
    pub const ID_MASK: u32 = 1073741823;
    pub const STATIC_BIT: u32 = 2147483648;

    pub fn is_null(id: u32) -> bool {
        (id & NicknameId::ID_MASK) == 0
    }

    pub fn create(name: Option<&str>) -> u32 {
        IdMaker::get_instance().create_static_id(name)
    }
}
