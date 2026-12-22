crate::open_enum! {
    pub struct HostKind(i32) {
        Client = 0,
        Server = 1,
        Tool = 2,
    }
}

#[derive(Clone, PartialEq, Eq, Hash, Debug)]
pub struct HostOptions {
    pub program: String,
    pub kind: HostKind,
}

impl HostOptions {
    pub fn new(program: &str, kind: HostKind) -> Self {
        Self {
            program: program.to_string(),
            kind,
        }
    }
}
