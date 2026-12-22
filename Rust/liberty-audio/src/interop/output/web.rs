use std::cell::{Cell, RefCell};
use std::rc::Rc;

use js_sys::{Array, Float32Array, Reflect};
use wasm_bindgen::JsCast;
use wasm_bindgen::prelude::*;
use web_sys::{MessageEvent, MessagePort};

use super::super::mixer::{MixerRef, lock};

const DEFAULT_CHANNELS: u32 = 2;
const DEFAULT_SAMPLE_RATE: u32 = 48000;
const BLOCK_FRAMES: u32 = 1024;
const TARGET_SECONDS: f64 = 0.12;

struct Page {
    port: MessagePort,
    channels: u32,
    sample_rate: u32,
    consumed: Rc<Cell<u64>>,
    underruns: Rc<Cell<u64>>,
    _receive: Closure<dyn FnMut(MessageEvent)>,
}

#[derive(Default)]
struct WebState {
    page: Option<Page>,
    mixer: Option<MixerRef>,
    mixer_channels: u32,
    sent: u64,
    blocks: u64,
}

thread_local! {
    static STATE: RefCell<WebState> = RefCell::new(WebState::default());
}

pub(crate) fn attach(port: MessagePort, sample_rate: u32, channels: u32) {
    let consumed = Rc::new(Cell::new(0u64));
    let underruns = Rc::new(Cell::new(0u64));
    let (consumed_by_page, underruns_by_page) = (consumed.clone(), underruns.clone());
    let receive = Closure::<dyn FnMut(MessageEvent)>::new(move |event: MessageEvent| {
        let data = event.data();
        if let Some(frames) = Reflect::get(&data, &"consumed".into())
            .ok()
            .and_then(|value| value.as_f64())
        {
            consumed_by_page.set(frames as u64);
        }
        if let Some(count) = Reflect::get(&data, &"underruns".into())
            .ok()
            .and_then(|value| value.as_f64())
        {
            underruns_by_page.set(count as u64);
        }
    });
    port.set_onmessage(Some(receive.as_ref().unchecked_ref()));
    port.start();
    STATE.with(|state| {
        let mut state = state.borrow_mut();
        state.page = Some(Page {
            port,
            channels: if channels == 0 {
                DEFAULT_CHANNELS
            } else {
                channels
            },
            sample_rate: if sample_rate == 0 {
                DEFAULT_SAMPLE_RATE
            } else {
                sample_rate
            },
            consumed,
            underruns,
            _receive: receive,
        });
        state.sent = 0;
    });
}

pub(crate) fn default_format() -> Option<(u32, u32)> {
    STATE.with(|state| {
        let state = state.borrow();
        Some(match &state.page {
            Some(page) => (page.channels, page.sample_rate),
            None => (DEFAULT_CHANNELS, DEFAULT_SAMPLE_RATE),
        })
    })
}

pub(crate) struct WebOutput;

impl WebOutput {
    pub(crate) fn open(
        mixer: MixerRef,
        _device_channels: u32,
        _sample_rate: u32,
    ) -> Option<WebOutput> {
        let channels = lock(&mixer).channels();
        STATE.with(|state| {
            let mut state = state.borrow_mut();
            state.mixer = Some(mixer);
            state.mixer_channels = channels;
        });
        Some(WebOutput)
    }
}

impl Drop for WebOutput {
    fn drop(&mut self) {
        STATE.with(|state| state.borrow_mut().mixer = None);
    }
}

#[derive(Clone, Copy, Default, Debug)]
pub struct WebAudioCounters {
    pub blocks: u64,
    pub sent: u64,
    pub consumed: u64,
    pub underruns: u64,
}

pub(crate) fn counters() -> WebAudioCounters {
    STATE.with(|state| {
        let state = state.borrow();
        WebAudioCounters {
            blocks: state.blocks,
            sent: state.sent,
            consumed: state.page.as_ref().map_or(0, |page| page.consumed.get()),
            underruns: state.page.as_ref().map_or(0, |page| page.underruns.get()),
        }
    })
}

pub(crate) fn pump() {
    STATE.with(|state| {
        let mut state = state.borrow_mut();
        let state = &mut *state;
        let (Some(page), Some(mixer)) = (&state.page, &state.mixer) else {
            return;
        };
        let target = (page.sample_rate as f64 * TARGET_SECONDS) as u64;
        let device_channels = page.channels as usize;
        let mixer_channels = state.mixer_channels as usize;
        let mut mixed = vec![0.0f32; BLOCK_FRAMES as usize * mixer_channels];
        while state.sent.saturating_sub(page.consumed.get()) < target {
            lock(mixer).render(&mut mixed);
            let block = Float32Array::new_with_length(BLOCK_FRAMES * page.channels);
            let mut samples = vec![0.0f32; BLOCK_FRAMES as usize * device_channels];
            for frame in 0..BLOCK_FRAMES as usize {
                for channel in 0..device_channels.min(mixer_channels) {
                    samples[frame * device_channels + channel] =
                        mixed[frame * mixer_channels + channel];
                }
            }
            block.copy_from(&samples);
            let transfer = Array::of1(&block.buffer());
            if page
                .port
                .post_message_with_transferable(&block, &transfer)
                .is_err()
            {
                break;
            }
            state.sent += BLOCK_FRAMES as u64;
            state.blocks += 1;
        }
    });
}
