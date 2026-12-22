use std::io::Write;

use liberty_physics::replay::{Replay, TraceReader};
use liberty_platform::{Host, HostKind, HostOptions};

const USAGE: &str = "usage: PhysicsReplay <trace>";

struct HostScope;

impl HostScope {
    fn start() -> HostScope {
        Host::start(HostOptions::new("PhysicsReplay", HostKind::Tool));
        HostScope
    }
}

impl Drop for HostScope {
    fn drop(&mut self) {
        Host::stop();
    }
}

fn main() {
    let arguments: Vec<String> = std::env::args().skip(1).collect();
    if arguments.len() == 1 && !arguments[0].starts_with("--") {
        let exit_code = {
            let _host = HostScope::start();
            Replay::run(&arguments[0])
        };
        std::process::exit(exit_code);
    }
    let mut error = std::io::stderr().lock();
    let _ = write!(error, "{USAGE}{}", TraceReader::NEW_LINE);
    let _ = error.flush();
    drop(error);
    std::process::exit(2);
}
