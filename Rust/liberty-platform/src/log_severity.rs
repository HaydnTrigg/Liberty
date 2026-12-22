crate::open_enum! {
    pub struct LogSeverity(i32) {
        Fatal = 0,
        Error = 1,
        Warning = 2,
        Notice = 3,
        Trace1 = 4,
        Trace4 = 7,
        Trace5 = 8,
    }
}
