use crate::common::StringId;

pub struct FormattedStringIds;

impl FormattedStringIds {
    pub const IDS_FACTION_FIRST: StringId = StringId(196846);
    pub const FACTION_COUNT: u32 = 100;
    pub const IDS_FACTION_VARIANTS: StringId = StringId(328680);
    pub const IDS_ZONE_FIRST: StringId = StringId(261208);
    pub const ZONE_COUNT: u32 = 199;
    pub const IDS_ZONE_VARIANTS: StringId = StringId(331681);
    pub const IDS_SECTOR_VARIANTS: StringId = StringId(331680);
    pub const IDS_MISSION_TITLE: StringId = StringId(13050);
    pub const IDS_SECTOR: StringId = StringId(13083);
    pub const IDS_GRID_LETTERS: StringId = StringId(1286);
    pub const IDS_DIGITS: StringId = StringId(1300);
    pub const MAP_GRID_CELLS: u32 = 64;
    pub const IDS_INSTALLATIONS: StringId = StringId(329680);
    pub const IDS_LOOT: StringId = StringId(330680);
    pub const DESCRIPTION_COUNT: u32 = 100;
    pub const IDS_SPACE: StringId = StringId(1);
    pub const IDS_NONE: StringId = StringId(2);
    pub const IDS_NUMBER_PREFIX: StringId = StringId(31);
}
