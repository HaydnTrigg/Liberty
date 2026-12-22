liberty_platform::open_enum! {
    pub struct GeneralResult(i32) {
        Ok = 0,
        Generic = -1,
        InvalidParameters = -2,
        FileError = -6,
    }
}
