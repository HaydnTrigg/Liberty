pub(crate) struct CrashDumps;

#[cfg(windows)]
mod backend {
    use std::os::windows::io::AsRawHandle;
    use std::sync::Mutex;
    use std::sync::atomic::{AtomicBool, Ordering};

    use windows_sys::Win32::Foundation::SYSTEMTIME;
    use windows_sys::Win32::System::Diagnostics::Debug::{
        EXCEPTION_POINTERS, MINIDUMP_EXCEPTION_INFORMATION, MINIDUMP_TYPE, MiniDumpWriteDump,
        SetUnhandledExceptionFilter,
    };
    use windows_sys::Win32::System::SystemInformation::GetLocalTime;
    use windows_sys::Win32::System::Threading::{
        GetCurrentProcess, GetCurrentProcessId, GetCurrentThreadId,
    };

    const CRASH_DUMP_TYPE: MINIDUMP_TYPE = 0x1 | 0x4 | 0x40 | 0x1000 | 0x20;

    static PROGRAM: Mutex<String> = Mutex::new(String::new());

    static WRITTEN: AtomicBool = AtomicBool::new(false);

    pub fn install(program: &str) {
        *PROGRAM
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = program.to_string();
        let previous = std::panic::take_hook();
        std::panic::set_hook(Box::new(move |info| {
            previous(info);
            write(std::ptr::null_mut());
        }));
        unsafe {
            SetUnhandledExceptionFilter(Some(filter));
        }
    }

    unsafe extern "system" fn filter(exception: *const EXCEPTION_POINTERS) -> i32 {
        write(exception as *mut EXCEPTION_POINTERS);
        0
    }

    fn write(pointers: *mut EXCEPTION_POINTERS) {
        if WRITTEN.swap(true, Ordering::SeqCst) {
            return;
        }
        let program = PROGRAM
            .lock()
            .map(|program| program.clone())
            .unwrap_or_else(|_| "Liberty".to_string());
        let program = if program.is_empty() {
            "Liberty".to_string()
        } else {
            program
        };
        let folder = crate::host::base_directory().join("crashes");
        if std::fs::create_dir_all(&folder).is_err() {
            return;
        }
        let mut time = SYSTEMTIME::default();
        unsafe {
            GetLocalTime(&mut time);
        }
        let path = folder.join(format!(
            "{program}_{:04}{:02}{:02}_{:02}{:02}{:02}.dmp",
            time.wYear, time.wMonth, time.wDay, time.wHour, time.wMinute, time.wSecond
        ));
        let Ok(file) = std::fs::File::create(&path) else {
            return;
        };
        let exception = MINIDUMP_EXCEPTION_INFORMATION {
            ThreadId: unsafe { GetCurrentThreadId() },
            ExceptionPointers: pointers,
            ClientPointers: 0,
        };
        unsafe {
            MiniDumpWriteDump(
                GetCurrentProcess(),
                GetCurrentProcessId(),
                file.as_raw_handle(),
                CRASH_DUMP_TYPE,
                if pointers.is_null() {
                    std::ptr::null()
                } else {
                    &exception
                },
                std::ptr::null(),
                std::ptr::null(),
            );
        }
        eprintln!("Crash: dump written to {}", path.display());
    }
}

#[cfg(not(windows))]
mod backend {
    pub fn install(_program: &str) {}
}

impl CrashDumps {
    pub fn install(program: &str) {
        backend::install(program);
    }
}
