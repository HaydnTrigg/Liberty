#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Default)]
#[repr(u32)]
pub enum SpawnZoneKind {
    #[default]
    Zone = 0,
    Field = 1,
    ZoneAhead = 2,
}
