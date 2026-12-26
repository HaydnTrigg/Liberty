use std::cell::Cell;

thread_local! {
    static PERFORMANCE_METRICS: Cell<PerformanceMetrics> = const { Cell::new(PerformanceMetrics::Off) };
}

#[derive(Clone, Copy, PartialEq, Eq, Debug, Default)]
pub enum PerformanceMetrics {
    #[default]
    Off,
    Simple,
    Detailed,
}

impl PerformanceMetrics {
    pub const ALL: [PerformanceMetrics; 3] = [
        PerformanceMetrics::Off,
        PerformanceMetrics::Simple,
        PerformanceMetrics::Detailed,
    ];

    pub fn current() -> PerformanceMetrics {
        PERFORMANCE_METRICS.with(Cell::get)
    }

    pub fn index(self) -> usize {
        self as usize
    }

    pub fn value(self) -> f32 {
        self.index() as f32
    }

    pub fn set_value(value: f32) {
        let metrics = Self::ALL
            .get(value.round() as usize)
            .copied()
            .unwrap_or_default();
        PERFORMANCE_METRICS.with(|cell| cell.set(metrics));
    }
}
