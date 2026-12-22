use std::cell::Cell;

thread_local! {
    static STATE: Cell<u32> = const { Cell::new(0) };
    static SEQUENCE: Cell<u32> = const { Cell::new(0) };
}

pub struct FxRandom;

impl FxRandom {
    pub fn next() -> f32 {
        let state = STATE.get();
        let sequence = SEQUENCE.get();
        let mixed = (((state & 0xFF) << 8) ^ (state & 0xFF00)) | ((state ^ sequence) & 0xFF);
        let feedback = ((state >> 14) & 1) ^ (state & 1);
        let state = feedback.wrapping_add(mixed.wrapping_mul(2));
        STATE.set(state);
        SEQUENCE.set(sequence.wrapping_add(1));
        (((state >> 8) & 0xFF) ^ (state & 0xFF)) as f32 * 0.003_921_569
    }

    pub fn reset() {
        STATE.set(0);
        SEQUENCE.set(0);
    }
}
