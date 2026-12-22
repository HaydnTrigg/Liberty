crate::open_flags! {
    pub struct MessageBoxStyle(u32) {
        Ok = 0x0,
        YesNo = 0x4,
        IconQuestion = 0x20,
        IconExclamation = 0x30,
        SetForeground = 0x10000,
    }
}

crate::open_enum! {
    pub struct DialogResult(i32) {
        None = 0,
        Ok = 1,
        Cancel = 2,
        Yes = 6,
        No = 7,
    }
}

pub struct MessageBox;

impl MessageBox {
    pub fn show(
        owner: isize,
        text: Option<&str>,
        caption: Option<&str>,
        style: MessageBoxStyle,
    ) -> DialogResult {
        backend::show(owner, text.unwrap_or(""), caption.unwrap_or("Error"), style)
    }
}

#[cfg(not(windows))]
fn is_yes_no(style: MessageBoxStyle) -> bool {
    (style.0 & 0xF) == MessageBoxStyle::YesNo.0
}

#[cfg(windows)]
mod backend {
    use windows_sys::Win32::UI::WindowsAndMessaging::MessageBoxW;

    use super::{DialogResult, MessageBoxStyle};

    pub fn show(owner: isize, text: &str, caption: &str, style: MessageBoxStyle) -> DialogResult {
        let text: Vec<u16> = text.encode_utf16().chain(std::iter::once(0)).collect();
        let caption: Vec<u16> = caption.encode_utf16().chain(std::iter::once(0)).collect();
        let window = crate::interop::user32::native_window(owner);
        DialogResult(unsafe { MessageBoxW(window as _, text.as_ptr(), caption.as_ptr(), style.0) })
    }
}

#[cfg(target_os = "macos")]
mod backend {
    use super::{DialogResult, MessageBoxStyle, is_yes_no};

    fn quoted(text: &str) -> String {
        format!("\"{}\"", text.replace('\\', "\\\\").replace('"', "\\\""))
    }

    pub fn show(_owner: isize, text: &str, caption: &str, style: MessageBoxStyle) -> DialogResult {
        let yes_no = is_yes_no(style);
        let buttons = if yes_no {
            "buttons {\"No\", \"Yes\"} default button \"Yes\""
        } else {
            "buttons {\"OK\"} default button \"OK\""
        };
        let script = format!(
            "display dialog {} with title {} {buttons}",
            quoted(text),
            quoted(caption)
        );
        match std::process::Command::new("osascript")
            .args(["-e", &script])
            .output()
        {
            Ok(output) => {
                let answer = String::from_utf8_lossy(&output.stdout);
                if !yes_no {
                    DialogResult::Ok
                } else if answer.contains("Yes") {
                    DialogResult::Yes
                } else {
                    DialogResult::No
                }
            }
            Err(_) => super::fallback(text, caption, yes_no),
        }
    }
}

#[cfg(all(unix, not(target_os = "macos")))]
mod backend {
    use super::{DialogResult, MessageBoxStyle, is_yes_no};

    pub fn show(_owner: isize, text: &str, caption: &str, style: MessageBoxStyle) -> DialogResult {
        let yes_no = is_yes_no(style);
        let zenity = std::process::Command::new("zenity")
            .args([
                if yes_no { "--question" } else { "--warning" },
                "--no-markup",
                "--title",
                caption,
                "--text",
                text,
            ])
            .status();
        let status = match zenity {
            Ok(status) => Some(status),
            Err(_) => std::process::Command::new("kdialog")
                .args([
                    "--title",
                    caption,
                    if yes_no { "--yesno" } else { "--sorry" },
                    text,
                ])
                .status()
                .ok(),
        };
        match status {
            Some(status) if !yes_no => {
                let _ = status;
                DialogResult::Ok
            }
            Some(status) => {
                if status.success() {
                    DialogResult::Yes
                } else {
                    DialogResult::No
                }
            }
            None => super::fallback(text, caption, yes_no),
        }
    }
}

#[cfg(target_arch = "wasm32")]
mod backend {
    use super::{DialogResult, MessageBoxStyle, is_yes_no};

    pub fn show(_owner: isize, text: &str, caption: &str, style: MessageBoxStyle) -> DialogResult {
        let yes_no = is_yes_no(style);
        crate::web::post_to_page(
            "messageBox",
            &[
                ("caption", caption.into()),
                ("text", text.into()),
                ("yesNo", yes_no.into()),
            ],
        );
        super::fallback(text, caption, yes_no)
    }
}

#[cfg(not(windows))]
fn fallback(text: &str, caption: &str, yes_no: bool) -> DialogResult {
    crate::Log::write(crate::LogSeverity::Warning, &format!("{caption}: {text}"));
    if yes_no {
        DialogResult::Yes
    } else {
        DialogResult::Ok
    }
}
