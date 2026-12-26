#[cfg(target_arch = "wasm32")]
fn main() {}

#[cfg(not(target_arch = "wasm32"))]
const PANIC_EXIT_CODE: i32 = 101;

#[cfg(not(target_arch = "wasm32"))]
const PROGRAM_FILES: [(&str, &[u8]); 4] = [
    ("Liberty.ini", include_bytes!("../Liberty.ini")),
    ("dacom.ini", include_bytes!("../dacom.ini")),
    ("newplayer.fl", include_bytes!("../newplayer.fl")),
    (
        "liberty.ico",
        include_bytes!("../../../Resources/liberty.ico"),
    ),
];

#[cfg(not(target_arch = "wasm32"))]
fn main() {
    use liberty_client::Program;
    use liberty_files::file_systems::FileSystem;
    use liberty_platform::{Host, HostKind, HostOptions};

    for (name, bytes) in PROGRAM_FILES {
        FileSystem::add_program_file(name, bytes);
    }
    Host::start(HostOptions::new("Lancer", HostKind::Client));
    let code = std::panic::catch_unwind(|| Program::run(None)).unwrap_or(PANIC_EXIT_CODE);
    Host::exit(code)
}
