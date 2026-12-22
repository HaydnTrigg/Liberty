use std::cell::{Cell, RefCell};

use web_sys::OffscreenCanvas;

use super::{VideoMode, WindowIcon, WindowMode};
use crate::web::post_to_page;

const STANDARD_SIZES: [(u32, u32); 5] = [
    (800, 600),
    (1024, 768),
    (1152, 864),
    (1280, 960),
    (1600, 1200),
];

pub enum SurfaceTarget {
    OffscreenCanvas(OffscreenCanvas),
}

thread_local! {
    static CANVAS: RefCell<Option<OffscreenCanvas>> = const { RefCell::new(None) };
    static SCREEN: RefCell<(i32, i32)> = const { RefCell::new((0, 0)) };
    static FULLSCREEN_CHANGE: Cell<Option<bool>> = const { Cell::new(None) };
}

pub(crate) fn fullscreen_changed(active: bool) {
    FULLSCREEN_CHANGE.set(Some(active));
}

pub fn take_fullscreen_change() -> Option<bool> {
    FULLSCREEN_CHANGE.take()
}

pub(crate) fn attach_canvas(canvas: OffscreenCanvas) {
    CANVAS.with(|slot| *slot.borrow_mut() = Some(canvas));
}

pub(crate) fn set_screen(width: i32, height: i32) {
    SCREEN.with(|screen| *screen.borrow_mut() = (width, height));
}

pub(crate) fn resize_canvas(width: u32, height: u32) {
    CANVAS.with(|canvas| {
        if let Some(canvas) = canvas.borrow().as_ref() {
            canvas.set_width(width.max(1));
            canvas.set_height(height.max(1));
        }
    });
}

pub struct Backend {
    canvas: OffscreenCanvas,
}

impl Backend {
    pub fn create(
        _icon: Option<WindowIcon>,
        _mode: WindowMode,
        width: i32,
        height: i32,
    ) -> Result<Backend, String> {
        let canvas = CANVAS
            .with(|canvas| canvas.borrow().clone())
            .ok_or("no canvas was attached")?;
        if canvas.width() == 0 || canvas.height() == 0 {
            canvas.set_width(width.max(1) as u32);
            canvas.set_height(height.max(1) as u32);
        }
        Ok(Backend { canvas })
    }

    pub fn pump_events() {}

    pub fn has_focus(&self) -> bool {
        false
    }

    pub fn surface_target(&self) -> SurfaceTarget {
        SurfaceTarget::OffscreenCanvas(self.canvas.clone())
    }

    pub fn client_size(&self) -> (i32, i32) {
        (self.canvas.width() as i32, self.canvas.height() as i32)
    }

    pub fn client_origin(&self) -> (i32, i32) {
        (0, 0)
    }

    pub fn set_mode(
        &self,
        mode: WindowMode,
        _width: i32,
        _height: i32,
        _hidden: bool,
        _show_command: i32,
        _active: bool,
    ) {
        post_to_page(
            "mode",
            &[("fullscreen", (mode == WindowMode::Fullscreen).into())],
        );
    }

    pub fn set_topmost(&self, _topmost: bool) {}

    pub fn set_title(&self, title: &str) {
        post_to_page("title", &[("text", title.into())]);
    }

    pub fn set_cursor_visible(&self, visible: bool) {
        post_to_page("cursor", &[("visible", visible.into())]);
    }

    pub fn set_cursor_clip(&self, _clip: bool) -> bool {
        true
    }

    pub fn set_cursor_position(&self, _x: i32, _y: i32) -> bool {
        false
    }

    pub fn set_ime_allowed(&self, allowed: bool) {
        post_to_page("ime", &[("allowed", allowed.into())]);
    }

    pub fn set_ime_cursor_area(&self, _x: i32, _y: i32, _width: i32, _height: i32) {}

    pub fn screen_size(&self) -> (i32, i32) {
        let (width, height) = SCREEN.with(|screen| *screen.borrow());
        if width > 0 && height > 0 {
            (width, height)
        } else {
            self.client_size()
        }
    }

    pub fn virtual_screen(&self) -> (i32, i32, i32, i32) {
        let (width, height) = self.screen_size();
        (0, 0, width, height)
    }

    pub fn video_modes(&self) -> Vec<VideoMode> {
        let (width, height) = self.screen_size();
        let screen = (width as u32, height as u32);
        STANDARD_SIZES
            .into_iter()
            .filter(|size| size.0 <= screen.0 && size.1 <= screen.1 && *size != screen)
            .chain([screen])
            .map(|(width, height)| VideoMode {
                width,
                height,
                refresh_rate: 60,
            })
            .collect()
    }

    pub fn destroy(&self) {
        post_to_page("destroy", &[]);
    }
}

pub fn startup_show_command() -> i32 {
    crate::interop::user32::SHOW_NORMAL
}
