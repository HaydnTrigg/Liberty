use crate::ClientMain;
use crate::common::DisplayManager;
use crate::common::TextLook;
use crate::common::TextMesh;
use crate::common::text_atlas_generation;
use crate::common::text_color;
use crate::remote_server::RemoteGameServer;
use epaint::Color32;
use liberty_engine::cameras::ViewPane;
use liberty_network::ConnectionStatistics;
use liberty_platform::clock;
use liberty_platform::fonts;
use liberty_platform::fonts::FontStyle;
use liberty_platform::interop::Rect;
use liberty_rendering::interop::RenderHost;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;

const UPDATE_SECONDS: f64 = 0.25;
const FRAME_SECONDS: f64 = 1.0;
const LATENCY_SECONDS: f64 = 60.0;
const TRAFFIC_SECONDS: f64 = 1.0;
const FONT_FACE: &str = "Arial Unicode MS";
const FONT_HEIGHT: f32 = 0.018;
const SMALLEST_FONT_HEIGHT: i32 = 12;
const TEXT_COLOR: Color32 = Color32::from_rgb(220, 235, 255);
const BACKGROUND_ALPHA: u8 = 200;
const RATE_UNITS: [&str; 3] = ["KB/s", "MB/s", "GB/s"];

thread_local! {
    static PERFORMANCE_METRICS: Cell<PerformanceMetrics> = const { Cell::new(PerformanceMetrics::Off) };
    static METRICS_OVERLAY: RefCell<MetricsOverlay> = RefCell::new(MetricsOverlay::default());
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
        METRICS_OVERLAY.with(|overlay| *overlay.borrow_mut() = MetricsOverlay::default());
    }

    pub fn record_frame(seconds: f64) {
        if Self::current() != PerformanceMetrics::Off && seconds > 0.0 {
            METRICS_OVERLAY.with(|overlay| overlay.borrow_mut().record_frame(seconds));
        }
    }

    pub fn draw() {
        let metrics = Self::current();
        if metrics != PerformanceMetrics::Off {
            METRICS_OVERLAY.with(|overlay| overlay.borrow_mut().draw(metrics));
        }
    }
}

#[derive(Default)]
struct MetricsOverlay {
    frames: VecDeque<f64>,
    frame_seconds: f64,
    update_frames: u32,
    update_seconds: f64,
    latencies: VecDeque<(f64, u32)>,
    traffic: VecDeque<(f64, ConnectionStatistics)>,
    rows: Vec<Vec<String>>,
    mesh: TextMesh,
    built: (ViewPane, u32),
    stale: bool,
}

fn connected_server() -> Option<Rc<RemoteGameServer>> {
    if !ClientMain::has_server() {
        return None;
    }
    let server: Rc<dyn Any> = ClientMain::server();
    server
        .downcast::<RemoteGameServer>()
        .ok()
        .filter(|server| server.is_connected())
}

fn spread(values: impl Iterator<Item = f64> + Clone) -> (f64, f64, f64) {
    let count = values.clone().count().max(1) as f64;
    let low = values.clone().fold(f64::INFINITY, f64::min);
    let high = values.clone().fold(0.0, f64::max);
    (low, high, values.sum::<f64>() / count)
}

fn bytes_per_second(bytes: i64, seconds: f64) -> String {
    let rate = bytes as f64 / seconds;
    if rate.round() < 1000.0 {
        return format!("{rate:.0} B/s");
    }
    let mut value = rate / 1000.0;
    let mut unit = 0;
    while value >= 999.5 && unit + 1 < RATE_UNITS.len() {
        value /= 1000.0;
        unit += 1;
    }
    let decimals = if value < 9.995 {
        2
    } else if value < 99.95 {
        1
    } else {
        0
    };
    format!("{value:.decimals$} {}", RATE_UNITS[unit])
}

fn packets_per_second(packets: i64, seconds: f64) -> String {
    format!("{:.0} packets/s", packets as f64 / seconds)
}

impl MetricsOverlay {
    fn record_frame(&mut self, seconds: f64) {
        self.frames.push_back(seconds);
        self.frame_seconds += seconds;
        while self.frames.len() > 1 && self.frame_seconds > FRAME_SECONDS {
            self.frame_seconds -= self.frames.pop_front().unwrap_or_default();
        }
        self.update_frames += 1;
        self.update_seconds += seconds;
    }

    fn update(&mut self, metrics: PerformanceMetrics) {
        let frame_rate = f64::from(self.update_frames) / self.update_seconds;
        self.update_frames = 0;
        self.update_seconds = 0.0;
        let mut rows = vec![vec!["FPS".to_string(), format!("{frame_rate:.0}")]];
        if metrics == PerformanceMetrics::Detailed {
            let (shortest, longest, _) = spread(self.frames.iter().copied());
            let average = self.frames.len() as f64 / self.frame_seconds;
            rows[0].extend([
                format!("min {:.0}", 1.0 / longest),
                format!("max {:.0}", 1.0 / shortest),
                format!("avg {average:.0}"),
            ]);
        }
        match connected_server() {
            Some(server) => self.update_network(&server, metrics, &mut rows),
            None => {
                self.latencies.clear();
                self.traffic.clear();
            }
        }
        if rows != self.rows {
            self.rows = rows;
            self.stale = true;
        }
    }

    fn update_network(
        &mut self,
        server: &RemoteGameServer,
        metrics: PerformanceMetrics,
        rows: &mut Vec<Vec<String>>,
    ) {
        let now = clock::timestamp();
        if server.pings_answered() > 0 {
            let latency = server.ping_delay();
            self.latencies.push_back((now, latency));
            while self
                .latencies
                .front()
                .is_some_and(|&(time, _)| now - time > LATENCY_SECONDS)
            {
                self.latencies.pop_front();
            }
            let mut row = vec!["Latency".to_string(), format!("{latency} ms")];
            if metrics == PerformanceMetrics::Detailed {
                let (low, high, average) =
                    spread(self.latencies.iter().map(|&(_, delay)| f64::from(delay)));
                row.extend([
                    format!("min {low:.0}"),
                    format!("max {high:.0}"),
                    format!("avg {average:.0}"),
                ]);
            }
            rows.push(row);
        }
        if metrics == PerformanceMetrics::Simple {
            return;
        }
        self.traffic.push_back((now, server.statistics()));
        while self
            .traffic
            .get(1)
            .is_some_and(|&(time, _)| now - time >= TRAFFIC_SECONDS)
        {
            self.traffic.pop_front();
        }
        let (first_time, first) = self.traffic[0];
        let (last_time, last) = self.traffic[self.traffic.len() - 1];
        let seconds = (last_time - first_time).max(UPDATE_SECONDS);
        rows.push(vec![
            "In".to_string(),
            bytes_per_second(last.bytes_received - first.bytes_received, seconds),
            packets_per_second(last.frames_received - first.frames_received, seconds),
        ]);
        rows.push(vec![
            "Out".to_string(),
            bytes_per_second(last.bytes_sent - first.bytes_sent, seconds),
            packets_per_second(last.frames_sent - first.frames_sent, seconds),
        ]);
    }

    fn build(&mut self, pane: ViewPane) {
        self.mesh.clear();
        let height = ((DisplayManager::layout_height() as f32 * FONT_HEIGHT).round() as i32)
            .max(SMALLEST_FONT_HEIGHT);
        let font = fonts::Font::get(&FontStyle {
            face: FONT_FACE.to_string(),
            height: -height,
            ..FontStyle::default()
        });
        let units: Vec<Vec<Vec<u16>>> = self
            .rows
            .iter()
            .map(|row| {
                row.iter()
                    .map(|cell| cell.encode_utf16().collect())
                    .collect()
            })
            .collect();
        let gap = height / 2;
        let mut widths: Vec<i32> = Vec::new();
        for row in &units {
            for (column, cell) in row.iter().enumerate() {
                let width = font.extent(cell) + gap;
                match widths.get_mut(column) {
                    Some(widest) => *widest = (*widest).max(width),
                    None => widths.push(width),
                }
            }
        }
        let line = font.metrics().height;
        let area = Rect {
            left: pane.left,
            top: pane.top,
            right: pane.left + gap + widths.iter().sum::<i32>(),
            bottom: pane.top + gap + line * units.len() as i32,
        };
        self.mesh
            .rect(area, TextLook::Tile, text_color(0, 0, 0, BACKGROUND_ALPHA));
        for (index, row) in units.iter().enumerate() {
            let mut x = area.left + gap;
            let y = area.top + gap / 2 + line * index as i32;
            for (cell, width) in row.iter().zip(&widths) {
                self.mesh
                    .text(&font, [x, y], cell, TextLook::Tile, TEXT_COLOR, area);
                x += width;
            }
        }
        self.built = (pane, text_atlas_generation());
        self.stale = false;
    }

    fn draw(&mut self, metrics: PerformanceMetrics) {
        if self.update_seconds >= UPDATE_SECONDS {
            self.update(metrics);
        }
        if self.rows.is_empty() || !RenderHost::started() {
            return;
        }
        let pane = DisplayManager::window_pane();
        if self.stale || self.built != (pane, text_atlas_generation()) {
            self.build(pane);
        }
        let pipeline = RenderHost::pipeline();
        let (mut x, mut y, mut width, mut height) = (0, 0, 0, 0);
        pipeline
            .borrow()
            .get_viewport(&mut x, &mut y, &mut width, &mut height);
        pipeline.borrow_mut().set_viewport(
            pane.left,
            pane.top,
            pane.right - pane.left + 1,
            pane.bottom - pane.top + 1,
        );
        self.mesh.draw();
        pipeline.borrow_mut().set_viewport(x, y, width, height);
    }
}
