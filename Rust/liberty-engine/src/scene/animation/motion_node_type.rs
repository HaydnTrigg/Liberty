#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub(crate) enum MotionNodeType {
    Channel,

    Transition,

    Pose,
}
