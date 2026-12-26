use std::path::Path;

const FONT_FOLDER: &str = "../../Resources/Fonts";

const COMPRESSION_LEVEL: i32 = 19;

fn main() {
    let output = std::env::var("OUT_DIR").unwrap();
    println!("cargo::rerun-if-changed={FONT_FOLDER}");
    let mut fonts: Vec<String> = std::fs::read_dir(FONT_FOLDER)
        .unwrap()
        .map(|entry| entry.unwrap().file_name().to_string_lossy().into_owned())
        .filter(|name| name.to_lowercase().ends_with(".ttf"))
        .collect();
    fonts.sort();
    let mut table = format!(
        "const EMBEDDED_FONTS: [(&str, &[u8]); {}] = [\n",
        fonts.len()
    );
    for font in &fonts {
        let bytes = std::fs::read(Path::new(FONT_FOLDER).join(font)).unwrap();
        let packed = zstd::bulk::compress(&bytes, COMPRESSION_LEVEL).unwrap();
        std::fs::write(Path::new(&output).join(format!("{font}.zst")), packed).unwrap();
        table.push_str(&format!(
            "    ({font:?}, include_bytes!(concat!(env!(\"OUT_DIR\"), \"/{font}.zst\"))),\n"
        ));
    }
    table.push_str("];\n");
    std::fs::write(Path::new(&output).join("embedded_fonts.rs"), table).unwrap();
}
