use liberty_files::file_systems::FileSystem;
use liberty_platform::{Host, HostKind, HostOptions};
use liberty_server::DedicatedServer;

const PROGRAM_FILES: [(&str, &[u8]); 3] = [
    (
        "Liberty.ini",
        include_bytes!("../../liberty-host/Liberty.ini"),
    ),
    (
        "newplayer.fl",
        include_bytes!("../../liberty-host/newplayer.fl"),
    ),
    ("mpnewcharacter.fl", include_bytes!("../mpnewcharacter.fl")),
];

struct Started;

impl Drop for Started {
    fn drop(&mut self) {
        Host::stop();
    }
}

pub fn main() -> i32 {
    for (name, bytes) in PROGRAM_FILES {
        FileSystem::add_program_file(name, bytes);
    }
    Host::start(HostOptions::new("LibertyServer", HostKind::Server));
    let _started = Started;
    let arguments: Vec<String> = std::env::args().skip(1).collect();
    run(&arguments)
}

fn run(arguments: &[String]) -> i32 {
    let registrations = signals::Registrations::create();
    let result = DedicatedServer::run(arguments);
    signals::set_exited();
    drop(registrations);
    result
}

#[cfg(windows)]
mod signals {
    use std::sync::{Condvar, Mutex};

    use liberty_server::DedicatedServer;
    use windows_sys::Win32::Foundation::{FALSE, TRUE};
    use windows_sys::Win32::System::Console::{
        CTRL_BREAK_EVENT, CTRL_C_EVENT, CTRL_CLOSE_EVENT, CTRL_SHUTDOWN_EVENT,
        SetConsoleCtrlHandler,
    };
    use windows_sys::core::BOOL;

    static EXITED: Mutex<bool> = Mutex::new(false);
    static EXITED_CHANGED: Condvar = Condvar::new();

    pub fn set_exited() {
        *EXITED
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = true;
        EXITED_CHANGED.notify_all();
    }

    fn wait_exited() {
        let mut exited = EXITED
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        while !*exited {
            exited = EXITED_CHANGED
                .wait(exited)
                .unwrap_or_else(|poisoned| poisoned.into_inner());
        }
    }

    unsafe extern "system" fn handler(kind: u32) -> BOOL {
        match kind {
            CTRL_C_EVENT | CTRL_BREAK_EVENT => {
                DedicatedServer::stop();
                TRUE
            }
            CTRL_CLOSE_EVENT | CTRL_SHUTDOWN_EVENT => {
                DedicatedServer::stop();
                wait_exited();
                TRUE
            }
            _ => FALSE,
        }
    }

    pub struct Registrations;

    impl Registrations {
        pub fn create() -> Registrations {
            unsafe {
                SetConsoleCtrlHandler(Some(handler), TRUE);
            }
            Registrations
        }
    }

    impl Drop for Registrations {
        fn drop(&mut self) {
            unsafe {
                SetConsoleCtrlHandler(Some(handler), FALSE);
            }
        }
    }
}

#[cfg(unix)]
mod signals {
    use liberty_server::DedicatedServer;

    const SIGNALS: [libc::c_int; 4] = [libc::SIGINT, libc::SIGQUIT, libc::SIGHUP, libc::SIGTERM];

    extern "C" fn handler(_signal: libc::c_int) {
        DedicatedServer::stop();
    }

    pub fn set_exited() {}

    pub struct Registrations {
        previous: Vec<(libc::c_int, libc::sigaction)>,
    }

    impl Registrations {
        pub fn create() -> Registrations {
            let mut previous = Vec::new();
            for signal in SIGNALS {
                unsafe {
                    let mut action: libc::sigaction = std::mem::zeroed();
                    action.sa_sigaction =
                        handler as extern "C" fn(libc::c_int) as libc::sighandler_t;
                    action.sa_flags = libc::SA_RESTART;
                    libc::sigemptyset(&mut action.sa_mask);
                    let mut old: libc::sigaction = std::mem::zeroed();
                    if libc::sigaction(signal, &action, &mut old) == 0 {
                        previous.push((signal, old));
                    }
                }
            }
            Registrations { previous }
        }
    }

    impl Drop for Registrations {
        fn drop(&mut self) {
            for (signal, old) in &self.previous {
                unsafe {
                    libc::sigaction(*signal, old, std::ptr::null_mut());
                }
            }
        }
    }
}
