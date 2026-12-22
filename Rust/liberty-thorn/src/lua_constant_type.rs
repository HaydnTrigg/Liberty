pub(crate) struct LuaConstantType;

impl LuaConstantType {
    pub(crate) const NUMBER: u8 = 1;

    pub(crate) const STRING: u8 = 2;

    #[allow(dead_code)]
    pub(crate) const FUNCTION: u8 = 4;

    pub(crate) const NIL: u8 = 6;
}
