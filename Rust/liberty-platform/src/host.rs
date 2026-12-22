use std::path::PathBuf;
use std::sync::{Mutex, OnceLock};

use crate::{
    CrashDumps, HostKind, HostOptions, Log, LogSeverity, MemoryStatus, UserFolder, UserFolders,
};

static OPTIONS: Mutex<Option<HostOptions>> = Mutex::new(None);

static USER_CULTURE: OnceLock<UserCulture> = OnceLock::new();

#[derive(Clone, PartialEq, Eq, Hash, Debug)]
pub struct UserCulture {
    pub short_date_pattern: String,
    pub short_time_pattern: String,
}

impl UserCulture {
    pub fn invariant() -> Self {
        Self {
            short_date_pattern: "MM/dd/yyyy".to_string(),
            short_time_pattern: "HH:mm".to_string(),
        }
    }
}

pub struct Host;

impl Host {
    pub const SPEW_FILE_NAME: &str = "FLSpew.txt";

    pub fn options() -> Option<HostOptions> {
        OPTIONS
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner())
            .clone()
    }

    pub fn user_culture() -> UserCulture {
        USER_CULTURE.get_or_init(culture::current).clone()
    }

    pub fn start(options: HostOptions) {
        Self::use_invariant_culture();
        *OPTIONS
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = Some(options.clone());
        CrashDumps::install(&options.program);
        if options.kind == HostKind::Client {
            Log::set_max_severity(LogSeverity::Trace4);
            if cfg!(not(target_arch = "wasm32"))
                && let Some(folder) = UserFolders::get(UserFolder::Logs)
            {
                Log::open_file(
                    &PathBuf::from(folder)
                        .join(Self::SPEW_FILE_NAME)
                        .to_string_lossy(),
                    LogSeverity::Trace4,
                    false,
                    None,
                );
            }
        }
    }

    pub fn use_invariant_culture() {
        USER_CULTURE.get_or_init(culture::current);
    }

    pub fn stop() {
        Log::close_files();
    }

    #[cfg(not(target_arch = "wasm32"))]
    pub fn exit(code: i32) -> ! {
        use std::io::Write;
        Self::stop();
        let _ = std::io::stdout().flush();
        end_process(code)
    }

    pub fn set_title(title: &str) {
        console_title::set(title);
    }

    pub fn get_memory_status() -> MemoryStatus {
        memory::status()
    }

    pub fn base_directory() -> PathBuf {
        base_directory()
    }
}

#[cfg(windows)]
fn end_process(code: i32) -> ! {
    use windows_sys::Win32::System::Threading::{GetCurrentProcess, TerminateProcess};
    unsafe {
        TerminateProcess(GetCurrentProcess(), code as u32);
    }
    std::process::abort()
}

#[cfg(unix)]
fn end_process(code: i32) -> ! {
    unsafe { libc::_exit(code) }
}

#[cfg(not(target_arch = "wasm32"))]
pub(crate) fn base_directory() -> PathBuf {
    std::env::current_exe()
        .ok()
        .and_then(|exe| exe.parent().map(PathBuf::from))
        .unwrap_or_else(|| std::env::current_dir().unwrap_or_default())
}

#[cfg(target_arch = "wasm32")]
pub(crate) fn base_directory() -> PathBuf {
    PathBuf::from("/")
}

#[cfg(windows)]
mod culture {
    use windows_sys::Win32::Globalization::{
        GetLocaleInfoEx, LOCALE_SSHORTDATE, LOCALE_SSHORTTIME,
    };

    use super::UserCulture;

    fn locale_text(kind: u32) -> Option<String> {
        let mut buffer = [0u16; 128];
        let length = unsafe {
            GetLocaleInfoEx(
                std::ptr::null(),
                kind,
                buffer.as_mut_ptr(),
                buffer.len() as i32,
            )
        };
        if length <= 1 {
            return None;
        }
        Some(String::from_utf16_lossy(&buffer[..(length - 1) as usize]))
    }

    pub fn current() -> UserCulture {
        let invariant = UserCulture::invariant();
        UserCulture {
            short_date_pattern: locale_text(LOCALE_SSHORTDATE)
                .unwrap_or(invariant.short_date_pattern),
            short_time_pattern: locale_text(LOCALE_SSHORTTIME)
                .unwrap_or(invariant.short_time_pattern),
        }
    }
}

#[cfg(not(windows))]
mod culture {
    use super::UserCulture;

    pub fn current() -> UserCulture {
        UserCulture::invariant()
    }
}

#[cfg(windows)]
mod console_title {
    use windows_sys::Win32::System::Console::SetConsoleTitleW;

    pub fn set(title: &str) {
        let text: Vec<u16> = title.encode_utf16().chain(std::iter::once(0)).collect();
        unsafe {
            SetConsoleTitleW(text.as_ptr());
        }
    }
}

#[cfg(all(not(windows), not(target_arch = "wasm32")))]
mod console_title {
    use std::io::{IsTerminal, Write};

    pub fn set(title: &str) {
        let mut out = std::io::stdout();
        if out.is_terminal() {
            let _ = write!(out, "\x1b]0;{title}\x07");
            let _ = out.flush();
        }
    }
}

#[cfg(target_arch = "wasm32")]
mod console_title {
    pub fn set(_title: &str) {}
}

#[cfg(windows)]
mod memory {
    use windows_sys::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};

    use crate::MemoryStatus;

    pub fn status() -> MemoryStatus {
        let mut status = MEMORYSTATUSEX {
            dwLength: size_of::<MEMORYSTATUSEX>() as u32,
            ..Default::default()
        };
        unsafe {
            GlobalMemoryStatusEx(&mut status);
        }
        MemoryStatus::new(status.ullTotalPhys, status.ullAvailVirtual)
    }
}

#[cfg(all(not(windows), not(target_arch = "wasm32")))]
mod memory {
    use crate::MemoryStatus;

    const USER_ADDRESS_SPACE: u64 = 1 << 47;

    fn kilobytes(text: &str, key: &str) -> Option<u64> {
        let line = text.lines().find(|line| line.starts_with(key))?;
        line[key.len()..]
            .trim()
            .trim_end_matches("kB")
            .trim()
            .parse::<u64>()
            .ok()
            .map(|value| value * 1024)
    }

    fn total_physical() -> u64 {
        if let Some(total) = std::fs::read_to_string("/proc/meminfo")
            .ok()
            .and_then(|text| kilobytes(&text, "MemTotal:"))
        {
            return total;
        }
        std::process::Command::new("sysctl")
            .args(["-n", "hw.memsize"])
            .output()
            .ok()
            .and_then(|output| {
                String::from_utf8_lossy(&output.stdout)
                    .trim()
                    .parse::<u64>()
                    .ok()
            })
            .unwrap_or(0)
    }

    pub fn status() -> MemoryStatus {
        let used = std::fs::read_to_string("/proc/self/status")
            .ok()
            .and_then(|text| kilobytes(&text, "VmSize:"))
            .unwrap_or(0);
        MemoryStatus::new(total_physical(), USER_ADDRESS_SPACE.saturating_sub(used))
    }
}

#[cfg(target_arch = "wasm32")]
mod memory {
    use crate::MemoryStatus;

    const ADDRESS_SPACE: u64 = 1 << 32;

    pub fn status() -> MemoryStatus {
        let used = core::arch::wasm32::memory_size(0) as u64 * 65536;
        MemoryStatus::new(ADDRESS_SPACE, ADDRESS_SPACE.saturating_sub(used))
    }
}
