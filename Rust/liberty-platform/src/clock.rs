#[cfg(not(target_arch = "wasm32"))]
mod backend {
    use std::sync::LazyLock;
    use std::time::Instant;

    static START: LazyLock<Instant> = LazyLock::new(Instant::now);

    pub fn seconds() -> f64 {
        START.elapsed().as_secs_f64()
    }
}

#[cfg(target_arch = "wasm32")]
mod backend {
    use wasm_bindgen::JsCast;

    pub fn seconds() -> f64 {
        let scope: web_sys::WorkerGlobalScope = js_sys::global().unchecked_into();
        scope
            .performance()
            .map(|performance| performance.now() / 1000.0)
            .unwrap_or(0.0)
    }
}

pub fn timestamp() -> f64 {
    backend::seconds()
}

pub fn elapsed_seconds(start: f64) -> f64 {
    backend::seconds() - start
}

pub fn tick_count() -> u32 {
    (backend::seconds() * 1000.0) as u64 as u32
}
