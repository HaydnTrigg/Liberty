use crate::common::ServerClock;
use crate::common::Timing;

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum RemoteTiming {
    Latest,
    Delayed,
}

impl RemoteTiming {
    pub fn sample_time(self) -> f64 {
        match self {
            RemoteTiming::Latest => Timing::get_global_time(),
            RemoteTiming::Delayed => ServerClock::batch_time(),
        }
    }

    pub fn view_time(self) -> f64 {
        match self {
            RemoteTiming::Latest => Timing::get_global_time(),
            RemoteTiming::Delayed => ServerClock::render_time(),
        }
    }
}
