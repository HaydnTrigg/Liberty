#[cfg(not(target_arch = "wasm32"))]
mod data;
#[cfg(not(target_arch = "wasm32"))]
mod session;
#[cfg(not(target_arch = "wasm32"))]
mod waits;

#[cfg(target_arch = "wasm32")]
fn main() {}

#[cfg(not(target_arch = "wasm32"))]
fn main() {
    use liberty_files::file_systems::FileSystem;
    use liberty_platform::{Log, LogSeverity};

    let arguments: Vec<String> = std::env::args().skip(1).collect();
    if arguments.len() < 3 {
        eprintln!(
            "usage: client-c3-check <exe folder> <output folder> config|images|audio|bases|market|options|modal"
        );
        eprintln!(
            "       client-c3-check <exe folder> <output folder> session <port> <server name> [<list server>]"
        );
        eprintln!(
            "       client-c3-check <exe folder> <output folder> refusals <port> <dead port>"
        );
        std::process::exit(2);
    }
    let (exe, output, section) = (&arguments[0], &arguments[1], arguments[2].as_str());
    std::env::set_current_dir(exe).expect("cannot enter the exe folder");
    Log::set_max_severity(LogSeverity::Error);
    let mut out = String::new();
    let passed = match section {
        "config" => data::config(output, &mut out),
        "images" => data::images(&mut out),
        "audio" => data::audio(&mut out),
        "bases" => data::bases(&mut out),
        "market" => data::market(&mut out),
        "options" => data::options(output, &mut out),
        "modal" => waits::modal(&mut out),
        "refusals" => waits::refusals(
            arguments[3].parse().expect("no port"),
            arguments[4].parse().expect("no port"),
            &mut out,
        ),
        "session" => session::run(
            arguments[3].parse().expect("no port"),
            &arguments[4],
            arguments.get(5).map(String::as_str),
            &mut out,
        ),
        _ => false,
    };
    FileSystem::write_all_bytes(
        &FileSystem::join(output, &format!("{section}.txt")),
        out.as_bytes(),
    )
    .expect("cannot write the dump");
    if !passed {
        eprintln!("client-c3-check {section}: failed");
        std::process::exit(1);
    }
}
