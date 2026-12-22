use std::panic::PanicHookInfo;

use js_sys::Reflect;
use liberty_platform::web::post_to_page;
use wasm_bindgen::prelude::*;

pub fn value(message: &JsValue, name: &str) -> JsValue {
    Reflect::get(message, &name.into()).unwrap_or(JsValue::UNDEFINED)
}

pub fn text(message: &JsValue, name: &str) -> Option<String> {
    value(message, name).as_string()
}

pub fn number(message: &JsValue, name: &str) -> f64 {
    value(message, name).as_f64().unwrap_or(0.0)
}

pub fn describe(error: &JsValue) -> String {
    let message = value(error, "message");
    error
        .as_string()
        .or_else(|| message.as_string())
        .unwrap_or_else(|| format!("{error:?}"))
}

pub fn show_error(text: &str) {
    post_to_page("error", &[("text", text.into())]);
}

pub fn show_panic(panic: &PanicHookInfo) {
    console_error_panic_hook::hook(panic);
    show_error(&panic.to_string());
}

#[cfg(feature = "testing")]
pub fn report(text: &str) {
    post_to_page("report", &[("text", text.into())]);
}
