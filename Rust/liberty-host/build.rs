use std::path::PathBuf;

const ICON_FILE: &str = "../../Resources/liberty.ico";

const ICON_TYPE: u16 = 3;

const ICON_GROUP_TYPE: u16 = 14;

const ICON_GROUP_ID: u16 = 32512;

const DIRECTORY_SIZE: usize = 6;

const ENTRY_SIZE: usize = 16;

fn add_resource(resources: &mut Vec<u8>, kind: u16, id: u16, data: &[u8]) {
    const HEADER_SIZE: u32 = 32;
    resources.extend((data.len() as u32).to_le_bytes());
    resources.extend(HEADER_SIZE.to_le_bytes());
    for ordinal in [kind, id] {
        resources.extend(u16::MAX.to_le_bytes());
        resources.extend(ordinal.to_le_bytes());
    }
    resources.extend([0; 16]);
    resources.extend(data);
    resources.resize(resources.len().next_multiple_of(4), 0);
}

fn icon_resources(icon: &[u8]) -> Vec<u8> {
    let number =
        |offset: usize| u32::from_le_bytes(icon[offset..offset + 4].try_into().unwrap()) as usize;
    let mut resources = Vec::new();
    add_resource(&mut resources, 0, 0, &[]);
    let mut group = icon[..DIRECTORY_SIZE].to_vec();
    for (index, entry) in icon[DIRECTORY_SIZE..]
        .chunks(ENTRY_SIZE)
        .take(icon[4] as usize)
        .enumerate()
    {
        let offset = DIRECTORY_SIZE + index * ENTRY_SIZE;
        let (size, start) = (number(offset + 8), number(offset + 12));
        let id = index as u16 + 1;
        add_resource(&mut resources, ICON_TYPE, id, &icon[start..start + size]);
        group.extend(&entry[..12]);
        group.extend(id.to_le_bytes());
    }
    add_resource(&mut resources, ICON_GROUP_TYPE, ICON_GROUP_ID, &group);
    resources
}

fn main() {
    println!("cargo::rerun-if-changed={ICON_FILE}");
    if std::env::var("CARGO_CFG_TARGET_ENV").is_ok_and(|environment| environment == "msvc") {
        let file = PathBuf::from(std::env::var("OUT_DIR").unwrap()).join("liberty.res");
        std::fs::write(&file, icon_resources(&std::fs::read(ICON_FILE).unwrap())).unwrap();
        println!("cargo::rustc-link-arg-bins={}", file.display());
    }
}
