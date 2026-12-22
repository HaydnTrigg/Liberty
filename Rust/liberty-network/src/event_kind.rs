#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub(crate) enum EventKind {
    Connected,
    Received,
    Disconnected,
    Pinged,
}
