#[cfg(not(target_arch = "wasm32"))]
mod native;
#[cfg(target_arch = "wasm32")]
pub(crate) mod web;

use super::mixer::MixerRef;

#[cfg(feature = "testing")]
static OFFLINE: std::sync::Mutex<Option<(u32, u32)>> = std::sync::Mutex::new(None);

pub(crate) enum Output {
    #[cfg(not(target_arch = "wasm32"))]
    Native { _output: native::NativeOutput },
    #[cfg(target_arch = "wasm32")]
    Web { _output: web::WebOutput },
    #[cfg(feature = "testing")]
    Offline,
}

#[cfg(feature = "testing")]
pub(crate) fn set_offline(format: Option<(u32, u32)>) {
    *OFFLINE
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner()) = format;
}

#[cfg(feature = "testing")]
fn offline() -> Option<(u32, u32)> {
    *OFFLINE
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
}

pub(crate) fn default_format() -> Option<(u32, u32)> {
    #[cfg(feature = "testing")]
    if let Some(format) = offline() {
        return Some(format);
    }
    #[cfg(not(target_arch = "wasm32"))]
    return native::default_format();
    #[cfg(target_arch = "wasm32")]
    return web::default_format();
}

pub(crate) fn open(mixer: &MixerRef, device_channels: u32, sample_rate: u32) -> Option<Output> {
    #[cfg(feature = "testing")]
    if offline().is_some() {
        return Some(Output::Offline);
    }
    #[cfg(not(target_arch = "wasm32"))]
    return native::NativeOutput::open(mixer.clone(), device_channels, sample_rate)
        .map(|output| Output::Native { _output: output });
    #[cfg(target_arch = "wasm32")]
    return web::WebOutput::open(mixer.clone(), device_channels, sample_rate)
        .map(|output| Output::Web { _output: output });
}
