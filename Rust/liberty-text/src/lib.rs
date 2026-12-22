pub const TABLES: [(&str, &[u8]); 7] = [
    (
        "EquipResources.txt",
        include_bytes!("../text/EquipResources.txt"),
    ),
    ("InfoCards.txt", include_bytes!("../text/InfoCards.txt")),
    ("MiscText.txt", include_bytes!("../text/MiscText.txt")),
    (
        "MiscTextInfo2.txt",
        include_bytes!("../text/MiscTextInfo2.txt"),
    ),
    (
        "NameResources.txt",
        include_bytes!("../text/NameResources.txt"),
    ),
    (
        "OfferBribeResources.txt",
        include_bytes!("../text/OfferBribeResources.txt"),
    ),
    ("Resources.txt", include_bytes!("../text/Resources.txt")),
];

pub fn table(file_name: &str) -> Option<&'static [u8]> {
    TABLES
        .iter()
        .find(|(name, _)| name.eq_ignore_ascii_case(file_name))
        .map(|(_, bytes)| *bytes)
}
