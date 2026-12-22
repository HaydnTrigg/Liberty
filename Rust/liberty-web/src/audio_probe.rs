use std::cell::RefCell;
use std::rc::Rc;

use liberty_audio::{AudioEngine, PcmStream};
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use web_sys::WorkerGlobalScope;

use crate::page::report;

pub fn run(seconds: f64) -> Result<(), JsValue> {
    if !AudioEngine::start(false) {
        return Err(JsValue::from_str("the audio engine did not start"));
    }
    const RATE: i32 = 22050;
    const TONE_HERTZ: f64 = 440.0;
    let stream = PcmStream::new(1, RATE).map_err(|error| JsValue::from_str(&error))?;
    let mut phase = 0u64;
    let mut write_tone = move |stream: &PcmStream| {
        while stream.queued().as_secs_f64() < 0.25 {
            let mut bytes = Vec::with_capacity(1024 * 2);
            for _ in 0..1024 {
                let value =
                    (phase as f64 * TONE_HERTZ * std::f64::consts::TAU / RATE as f64).sin() * 0.2;
                bytes.extend_from_slice(&((value * 32767.0) as i16).to_le_bytes());
                phase += 1;
            }
            stream.write(&bytes);
        }
    };
    write_tone(&stream);
    stream.start();
    report("audio test started");
    let started = js_sys::Date::now();
    let mut last_report = 0.0;
    let interval: Rc<RefCell<Option<i32>>> = Rc::new(RefCell::new(None));
    let handle = interval.clone();
    let tick = Closure::<dyn FnMut()>::new(move || {
        let elapsed = (js_sys::Date::now() - started) / 1000.0;
        if elapsed < seconds {
            write_tone(&stream);
        }
        liberty_audio::web::pump();
        let finished = elapsed >= seconds + 1.0;
        if elapsed - last_report >= 0.5 || finished {
            last_report = elapsed;
            let counters = liberty_audio::web::counters();
            report(&format!(
                "audio-worker t={elapsed:.1}s blocks={} sent={} consumed={} underruns={} played={}",
                counters.blocks,
                counters.sent,
                counters.consumed,
                counters.underruns,
                stream.played()
            ));
        }
        if finished {
            stream.dispose();
            AudioEngine::stop();
            report("audio test done");
            if let Some(id) = handle.borrow_mut().take() {
                let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
                scope.clear_interval_with_handle(id);
            }
        }
    });
    let scope: WorkerGlobalScope = js_sys::global().unchecked_into();
    let id = scope.set_interval_with_callback_and_timeout_and_arguments_0(
        tick.as_ref().unchecked_ref(),
        10,
    )?;
    *interval.borrow_mut() = Some(id);
    tick.forget();
    Ok(())
}
