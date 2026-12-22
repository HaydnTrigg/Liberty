use crate::common::DisplayManager;
use crate::common::GlCapability;
use crate::common::OpenGl;
use crate::common::PrimitiveMode;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::Vector;
use liberty_graphics::BlendFactor;
use std::cell::Cell;
use std::rc::Rc;

thread_local! {
    static SCREEN_FADE_DURATION: Cell<f32> = const { Cell::new(1.0) };
    static SCREEN_FADE_BLACK: Cell<Vector> = Cell::new(Default::default());
    static SCREEN_FADE_RATE: Cell<f32> = const { Cell::new(1.0) };
    static SCREEN_FADE_COLOR: Cell<Vector> = Cell::new(Default::default());
    static SCREEN_FADE_ALPHA: Cell<f32> = const { Cell::new(1.0) };
    static SCREEN_FADE_FADING: Cell<bool> = const { Cell::new(true) };
    static SCREEN_FADE_TARGET: Cell<f32> = Cell::new(Default::default());
    static SCREEN_FADE_FIRST_FRAME: Cell<bool> = Cell::new(Default::default());
}

pub struct ScreenFade;

impl ScreenFade {
    pub const DEFAULT_DURATION: f32 = 1.0;
    pub const COVERED_ALPHA: f32 = 0.999;
    pub const MAX_STEP: f32 = 0.1;
    pub fn duration() -> f32 {
        SCREEN_FADE_DURATION.with(Cell::get)
    }
    pub fn set_duration(value: f32) {
        SCREEN_FADE_DURATION.with(|cell| cell.set(value));
    }
    pub fn black() -> Vector {
        SCREEN_FADE_BLACK.with(Cell::get)
    }
    pub fn set_black(value: Vector) {
        SCREEN_FADE_BLACK.with(|cell| cell.set(value));
    }
    pub fn rate() -> f32 {
        SCREEN_FADE_RATE.with(Cell::get)
    }
    pub fn set_rate(value: f32) {
        SCREEN_FADE_RATE.with(|cell| cell.set(value));
    }
    pub fn color() -> Vector {
        SCREEN_FADE_COLOR.with(Cell::get)
    }
    pub fn set_color(value: Vector) {
        SCREEN_FADE_COLOR.with(|cell| cell.set(value));
    }
    pub fn fading() -> bool {
        SCREEN_FADE_FADING.with(Cell::get)
    }
    pub fn set_fading(value: bool) {
        SCREEN_FADE_FADING.with(|cell| cell.set(value));
    }
    pub fn first_frame() -> bool {
        SCREEN_FADE_FIRST_FRAME.with(Cell::get)
    }
    pub fn set_first_frame(value: bool) {
        SCREEN_FADE_FIRST_FRAME.with(|cell| cell.set(value));
    }
    pub fn alpha() -> f32 {
        SCREEN_FADE_ALPHA.with(Cell::get)
    }
    pub fn set_alpha(value: f32) {
        SCREEN_FADE_ALPHA.with(|cell| cell.set(value));
    }
    pub fn target() -> f32 {
        SCREEN_FADE_TARGET.with(Cell::get)
    }
    pub fn set_target(value: f32) {
        SCREEN_FADE_TARGET.with(|cell| cell.set(value));
    }
    pub fn reset() {
        ScreenFade::set_duration(ScreenFade::DEFAULT_DURATION);
        ScreenFade::set_fading(false);
        ScreenFade::set_color(ScreenFade::black());
        ScreenFade::set_rate(1.0 / ScreenFade::duration());
    }
    pub fn start(target: f32) {
        ScreenFade::set_target(target);
        ScreenFade::set_fading(true);
        ScreenFade::set_first_frame(true);
        ScreenFade::set_rate(1.0 / ScreenFade::duration());
    }
    pub fn is_covered() -> bool {
        ScreenFade::alpha() >= ScreenFade::COVERED_ALPHA
    }
    pub fn fade(target: f32, rate: f32) {
        ScreenFade::set_target(target);
        ScreenFade::set_fading(true);
        ScreenFade::set_rate(rate);
        ScreenFade::set_first_frame(true);
    }
    pub fn set_alpha_f32(alpha: f32) {
        ScreenFade::set_target(alpha);
        ScreenFade::set_alpha(alpha);
        ScreenFade::reset();
    }
    pub fn fade_in(from_black: bool) {
        if from_black {
            ScreenFade::set_alpha_f32(1.0);
        } else {
            ScreenFade::reset();
        }

        ScreenFade::start(0.0);
    }
    pub fn fade_out() {
        ScreenFade::set_alpha_f32(0.0);
        ScreenFade::start(1.0);
    }
    pub fn fade_in_from(color: Vector, time: f32, from_full: bool) {
        if from_full {
            ScreenFade::set_alpha_f32(1.0);
        }

        ScreenFade::set_color(color);
        if time > 0.0 {
            ScreenFade::set_duration(time);
        }

        ScreenFade::start(0.0);
    }
    pub fn fade_out_to(color: Vector, time: f32) {
        ScreenFade::set_alpha_f32(0.0);
        ScreenFade::set_color(color);
        if time > 0.0 {
            ScreenFade::set_duration(time);
        }

        ScreenFade::start(1.0);
    }
    pub fn update(seconds: f32) {
        let mut seconds = seconds;
        if ScreenFade::first_frame() {
            ScreenFade::set_first_frame(false);
            seconds = 0.0;
        } else if seconds > ScreenFade::MAX_STEP {
            seconds = ScreenFade::MAX_STEP;
        }

        if !ScreenFade::fading() {
            return;
        }

        let alpha = ScreenFade::alpha();
        let target = ScreenFade::target();
        if alpha < target {
            ScreenFade::set_alpha(alpha + ScreenFade::rate() * seconds);
            if ScreenFade::alpha() >= target {
                ScreenFade::set_alpha(target);
                ScreenFade::set_fading(false);
            }
        } else if alpha > target {
            ScreenFade::set_alpha(alpha - ScreenFade::rate() * seconds);
            if ScreenFade::alpha() <= target {
                ScreenFade::set_alpha(target);
                ScreenFade::set_fading(false);
            }
        } else {
            ScreenFade::set_fading(false);
        }
    }
    pub fn draw(camera: Option<&Rc<dyn IRenderCamera>>) {
        let alpha = ScreenFade::alpha();
        if alpha <= 0.0 {
            return;
        }

        OpenGl::ortho_screen();
        OpenGl::set_viewport_to_camera(None);
        if alpha >= ScreenFade::COVERED_ALPHA {
            OpenGl::disable(GlCapability::Blend);
        } else {
            OpenGl::enable(GlCapability::Blend);
            OpenGl::blend_function(BlendFactor::SourceAlpha, BlendFactor::InverseSourceAlpha);
        }

        OpenGl::disable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::DepthTest);
        OpenGl::depth_mask(false);

        let (pane_left, pane_top, pane_right, pane_bottom);
        if let Some(camera) = camera {
            let pane = camera.pane();
            pane_left = pane.left;
            pane_top = pane.top;
            pane_right = pane.right;
            pane_bottom = pane.bottom;
        } else {
            let pane = DisplayManager::window_pane();
            pane_left = pane.left;
            pane_top = pane.top;
            pane_right = pane.right + 1;
            pane_bottom = pane.bottom + 1;
        }

        let left = pane_left as f32 - 0.5;
        let right = pane_right as f32 + 0.5;
        let top = pane_top as f32 - 0.5;
        let bottom = pane_bottom as f32 + 0.5;

        let color = ScreenFade::color();
        OpenGl::color4f(color.x, color.y, color.z, alpha);
        OpenGl::begin(PrimitiveMode::Quads);
        OpenGl::vertex3f(left, top, 0.0);
        OpenGl::vertex3f(right, top, 0.0);
        OpenGl::vertex3f(right, bottom, 0.0);
        OpenGl::vertex3f(left, bottom, 0.0);
        OpenGl::end();

        OpenGl::enable(GlCapability::DepthTest);
        OpenGl::depth_mask(true);
    }
}
