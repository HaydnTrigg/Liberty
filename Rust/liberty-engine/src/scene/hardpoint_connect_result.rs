#[derive(Clone, Copy, Debug, Default, PartialEq, Eq, Hash)]
pub enum HardpointConnectResult {
    #[default]
    Ok,

    ParentHardpointNotFound,

    ChildHardpointNotFound,

    JointFailed,
}
