use crate::test::TestDriver;
use liberty_platform::clock;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::VecDeque;

pub struct PacketDelay {
    delay: f64,
    spread: f64,
    seed: Cell<u32>,
    last: Cell<f64>,
    held: RefCell<VecDeque<(f64, Vec<u8>)>>,
}

impl PacketDelay {
    pub fn from_environment(seed: u32) -> Option<PacketDelay> {
        let text = TestDriver::variable("LIBERTY_TEST_LATENCY")?;
        let mut parts = text.split(',').map(|part| part.trim().parse::<f64>().ok());
        let delay = parts.next().flatten()?;
        let spread = parts.next().flatten().unwrap_or(0.0);
        Some(PacketDelay {
            delay: delay / 1000.0,
            spread: spread / 1000.0,
            seed: Cell::new(seed),
            last: Cell::new(0.0),
            held: RefCell::new(VecDeque::new()),
        })
    }
    fn random(&self) -> f64 {
        let seed = self
            .seed
            .get()
            .wrapping_mul(1664525)
            .wrapping_add(1013904223);
        self.seed.set(seed);
        f64::from(seed >> 8) / f64::from(1u32 << 24)
    }
    pub fn hold(&self, message: &[u8]) {
        let due =
            (clock::timestamp() + self.delay + self.spread * self.random()).max(self.last.get());
        self.last.set(due);
        self.held.borrow_mut().push_back((due, message.to_vec()));
    }
    pub fn release(&self) -> Option<Vec<u8>> {
        let mut held = self.held.borrow_mut();
        if held
            .front()
            .is_some_and(|(due, _)| *due <= clock::timestamp())
        {
            held.pop_front().map(|(_, message)| message)
        } else {
            None
        }
    }
}
