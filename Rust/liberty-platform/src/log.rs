use std::collections::HashSet;
use std::fs::{File, OpenOptions};
use std::io::Write;
use std::panic::Location;
use std::sync::atomic::{AtomicI32, Ordering};
use std::sync::{LazyLock, Mutex, MutexGuard};

use crate::LogSeverity;

#[cfg(windows)]
const NEW_LINE: &str = "\r\n";

#[cfg(not(windows))]
const NEW_LINE: &str = "\n";

static SYNC: Mutex<LogState> = Mutex::new(LogState {
    files: Vec::new(),
    once_keys: None,
});

static MAX_SEVERITY: AtomicI32 = AtomicI32::new(LogSeverity::Trace5.0);

static CONSOLE_COLORS: LazyLock<bool> = LazyLock::new(console::colors_available);

struct LogState {
    files: Vec<LogFile>,
    once_keys: Option<HashSet<String>>,
}

pub struct Log;

impl Log {
    pub fn max_severity() -> LogSeverity {
        LogSeverity(MAX_SEVERITY.load(Ordering::Relaxed))
    }

    pub fn set_max_severity(severity: LogSeverity) {
        MAX_SEVERITY.store(severity.0, Ordering::Relaxed);
    }

    pub fn write(severity: LogSeverity, text: &str) {
        if severity > Self::max_severity() {
            return;
        }
        let text = text.trim_end_matches([' ', '\t', '\n', '\u{b}', '\u{c}', '\r']);
        let mut state = lock();
        write_console(severity, text);
        for file in &mut state.files {
            file.write(severity, text);
        }
    }

    pub fn once(severity: LogSeverity, key: &str, text: &str) {
        {
            let mut state = lock();
            if !state
                .once_keys
                .get_or_insert_with(HashSet::new)
                .insert(key.to_string())
            {
                return;
            }
        }
        Self::write(severity, text);
    }

    #[track_caller]
    pub fn fatal(text: &str) {
        report(LogSeverity::Fatal, text, Location::caller());
    }

    #[track_caller]
    pub fn error(text: &str) {
        report(LogSeverity::Error, text, Location::caller());
    }

    #[track_caller]
    pub fn warning(text: &str) {
        report(LogSeverity::Warning, text, Location::caller());
    }

    #[track_caller]
    pub fn notice(text: &str) {
        report(LogSeverity::Notice, text, Location::caller());
    }

    #[track_caller]
    pub fn trace(text: &str) {
        report(LogSeverity::Trace1, text, Location::caller());
    }

    pub fn error_at(text: &str, file: &str, line: i32) {
        Self::write(
            LogSeverity::Error,
            &Self::report_text(LogSeverity::Error, text, file, line),
        );
    }

    #[track_caller]
    pub fn open_file(
        path: &str,
        max_severity: LogSeverity,
        append: bool,
        header: Option<&str>,
    ) -> bool {
        let mut options = OpenOptions::new();
        options.write(true);
        if append {
            options.append(true).create(true);
        } else {
            options.create(true).truncate(true);
        }
        let writer = match options.open(path) {
            Ok(writer) => writer,
            Err(error) => {
                Self::warning(&format!("Could not open the log file {path}: {error}"));
                return false;
            }
        };
        lock().files.push(LogFile {
            writer,
            max_severity,
            header: header.map(str::to_string),
            line_count: 0,
        });
        true
    }

    pub(crate) fn close_files() {
        lock().files.clear();
    }

    pub fn report_text(severity: LogSeverity, text: &str, file: &str, line: i32) -> String {
        format!("{}({line}) : {}: {text}", file_name(file), label(severity))
    }
}

fn lock() -> MutexGuard<'static, LogState> {
    SYNC.lock().unwrap_or_else(|poisoned| poisoned.into_inner())
}

fn report(severity: LogSeverity, text: &str, location: &Location<'_>) {
    Log::write(
        severity,
        &Log::report_text(severity, text, location.file(), location.line() as i32),
    );
}

fn file_name(path: &str) -> &str {
    match path.rfind(['/', '\\']) {
        Some(index) => &path[index + 1..],
        None => path,
    }
}

fn label(severity: LogSeverity) -> String {
    match severity {
        LogSeverity::Fatal => "FATAL".to_string(),
        LogSeverity::Error => "ERROR".to_string(),
        LogSeverity::Warning => "WARNING".to_string(),
        LogSeverity::Notice => "NOTICE".to_string(),
        _ => format!("TRACE_{}", severity.0 - LogSeverity::Trace1.0 + 1),
    }
}

fn write_console(severity: LogSeverity, text: &str) {
    let colored = *CONSOLE_COLORS && severity <= LogSeverity::Warning;
    console::write_line(severity, text, colored);
}

struct LogFile {
    writer: File,
    max_severity: LogSeverity,
    header: Option<String>,
    line_count: i32,
}

impl LogFile {
    fn write(&mut self, severity: LogSeverity, text: &str) {
        if severity > self.max_severity {
            return;
        }
        let Some(header) = &self.header else {
            let _ = self
                .writer
                .write_all(format!("{text}{NEW_LINE}").as_bytes());
            return;
        };
        if self.line_count == 0 {
            let _ = self
                .writer
                .write_all(format!("{header}{NEW_LINE}").as_bytes());
        }
        self.line_count += 1;
        let _ = self
            .writer
            .write_all(format!("{:>6x}: {text}{NEW_LINE}", self.line_count).as_bytes());
    }
}

#[cfg(windows)]
mod console {
    use std::io::{IsTerminal, Write};
    use std::sync::LazyLock;

    use windows_sys::Win32::System::Console::{
        CONSOLE_SCREEN_BUFFER_INFO, FOREGROUND_GREEN, FOREGROUND_INTENSITY, FOREGROUND_RED,
        GetConsoleScreenBufferInfo, GetStdHandle, STD_OUTPUT_HANDLE, SetConsoleTextAttribute,
    };

    use super::NEW_LINE;
    use crate::LogSeverity;

    static ORIGINAL_ATTRIBUTES: LazyLock<u16> = LazyLock::new(|| {
        let mut info = CONSOLE_SCREEN_BUFFER_INFO::default();
        unsafe {
            if GetConsoleScreenBufferInfo(GetStdHandle(STD_OUTPUT_HANDLE), &mut info) != 0 {
                return info.wAttributes;
            }
        }
        FOREGROUND_RED | FOREGROUND_GREEN | windows_sys::Win32::System::Console::FOREGROUND_BLUE
    });

    pub fn colors_available() -> bool {
        std::io::stdout().is_terminal()
    }

    pub fn write_line(severity: LogSeverity, text: &str, colored: bool) {
        let mut out = std::io::stdout().lock();
        if colored {
            let _ = out.flush();
            let foreground = if severity == LogSeverity::Warning {
                FOREGROUND_RED | FOREGROUND_GREEN | FOREGROUND_INTENSITY
            } else {
                FOREGROUND_RED | FOREGROUND_INTENSITY
            };
            let background = *ORIGINAL_ATTRIBUTES & 0xF0;
            unsafe {
                SetConsoleTextAttribute(GetStdHandle(STD_OUTPUT_HANDLE), background | foreground);
            }
        }
        let _ = out.write_all(format!("{text}{NEW_LINE}").as_bytes());
        if colored {
            let _ = out.flush();
            unsafe {
                SetConsoleTextAttribute(GetStdHandle(STD_OUTPUT_HANDLE), *ORIGINAL_ATTRIBUTES);
            }
        }
    }
}

#[cfg(all(not(windows), not(target_arch = "wasm32")))]
mod console {
    use std::io::{IsTerminal, Write};

    use super::NEW_LINE;
    use crate::LogSeverity;

    pub fn colors_available() -> bool {
        std::io::stdout().is_terminal()
    }

    pub fn write_line(severity: LogSeverity, text: &str, colored: bool) {
        let mut out = std::io::stdout().lock();
        let line = if !colored {
            format!("{text}{NEW_LINE}")
        } else if severity == LogSeverity::Warning {
            format!("\x1b[93m{text}{NEW_LINE}\x1b[0m")
        } else {
            format!("\x1b[91m{text}{NEW_LINE}\x1b[0m")
        };
        let _ = out.write_all(line.as_bytes());
    }
}

#[cfg(target_arch = "wasm32")]
mod console {
    use wasm_bindgen::JsValue;

    use crate::LogSeverity;

    pub fn colors_available() -> bool {
        true
    }

    pub fn write_line(severity: LogSeverity, text: &str, colored: bool) {
        let text = JsValue::from_str(text);
        if !colored {
            web_sys::console::log_1(&text);
        } else if severity == LogSeverity::Warning {
            web_sys::console::warn_1(&text);
        } else {
            web_sys::console::error_1(&text);
        }
    }
}
