use std::sync::atomic::{AtomicI32, Ordering};

static SEED: AtomicI32 = AtomicI32::new(1);

pub struct PhysicsRandom;

impl PhysicsRandom {
    pub fn next_float() -> f32 {
        let seed = SEED.load(Ordering::Relaxed).wrapping_mul(75);
        SEED.store(seed, Ordering::Relaxed);
        ((seed & 0xffff) as f32) / (0x10000 as f32)
    }

    pub fn set_seed(seed: i32) {
        let seed = if seed == 0 { 1 } else { seed };
        SEED.store(seed, Ordering::Relaxed);
    }

    pub fn get_seed() -> i32 {
        SEED.load(Ordering::Relaxed)
    }
}
