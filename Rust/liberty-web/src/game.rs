use std::rc::Rc;

use liberty_client::ClientEntry;
use liberty_files::file_systems::web::pending_writes;
use liberty_platform::Host;
use liberty_platform::web::{self, post_to_page};
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use wasm_bindgen_futures::{JsFuture, spawn_local};
use web_sys::{MessagePort, WorkerGlobalScope};

use crate::page;

pub fn attach_audio(message: &JsValue) {
    if let Ok(port) = page::value(message, "audioPort").dyn_into::<MessagePort>() {
        liberty_audio::web::attach_port(
            port,
            page::number(message, "sampleRate") as u32,
            page::number(message, "channels") as u32,
        );
    }
}

pub async fn play(message: JsValue) {
    attach_audio(&message);
    web::attach_canvas(page::value(&message, "canvas").unchecked_into());
    let Some(pipeline) = ClientEntry::create_pipeline().await else {
        return page::show_error(
            "This browser gave Liberty no WebGPU device. Update the browser and the graphics driver, then reload this page.",
        );
    };
    let device = Rc::downgrade(&pipeline);
    if !ClientEntry::start(
        &page::text(&message, "arguments").unwrap_or_default(),
        Some(pipeline),
    ) {
        return end();
    }
    post_to_page("running", &[]);
    web::run_frames(move || {
        if device
            .upgrade()
            .is_some_and(|pipeline| pipeline.borrow().is_device_lost())
        {
            page::show_error(
                "The browser took the graphics device away, which happens when the graphics driver restarts. Reload this page to play on.",
            );
            return false;
        }
        let running = ClientEntry::frame();
        liberty_audio::web::pump();
        if !running {
            end();
        }
        running
    });
}

fn end() {
    let code = ClientEntry::stop();
    Host::stop();
    spawn_local(async move {
        while pending_writes() > 0 {
            next_turn().await;
        }
        post_to_page("ended", &[("code", code.into())]);
    });
}

async fn next_turn() {
    let promise = js_sys::Promise::new(&mut |resolve, _| {
        let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
        let _ = scope.set_timeout_with_callback_and_timeout_and_arguments_0(&resolve, 10);
    });
    let _ = JsFuture::from(promise).await;
}
