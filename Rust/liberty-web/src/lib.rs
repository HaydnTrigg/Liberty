#![cfg(target_arch = "wasm32")]

mod data;
mod game;
mod page;

#[cfg(feature = "testing")]
mod audio_probe;
#[cfg(feature = "testing")]
mod client_probe;
#[cfg(feature = "testing")]
mod network_probe;

use liberty_platform::web;
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::spawn_local;

#[wasm_bindgen(start)]
pub fn load() {
    std::panic::set_hook(Box::new(page::show_panic));
}

#[wasm_bindgen]
pub fn receive(message: JsValue) {
    match page::text(&message, "kind").unwrap_or_default().as_str() {
        "prepare" => spawn_local(data::prepare(message)),
        "download" => spawn_local(data::download()),
        "replace" => spawn_local(data::offer()),
        "play" => spawn_local(game::play(message)),
        #[cfg(feature = "testing")]
        "probeAudio" => {
            game::attach_audio(&message);
            if let Err(error) = audio_probe::run(page::number(&message, "seconds")) {
                page::report(&page::describe(&error));
            }
        }
        #[cfg(feature = "testing")]
        "probeNetwork" => network_probe::start(
            page::text(&message, "server").unwrap_or_default(),
            page::text(&message, "list"),
        ),
        _ => {
            web::handle_page_event(&message);
        }
    }
}
