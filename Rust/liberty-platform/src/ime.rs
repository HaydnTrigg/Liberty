use crate::GameWindow;
use crate::game_window::with_live_state;

pub struct Ime;

impl Ime {
    pub fn enable(enable: bool) {
        if let Some(window) = GameWindow::main() {
            with_live_state(window.handle(), |state| {
                state.backend.set_ime_allowed(enable)
            });
        }
    }

    pub fn set_caret(x: i32, y: i32, height: i32) {
        let Some(window) = GameWindow::main() else {
            return;
        };
        if window.render_width() <= 0 || window.render_height() <= 0 {
            return;
        }
        let area = window.render_rectangle();
        let scale_x = area.width as f64 / window.render_width() as f64;
        let scale_y = area.height as f64 / window.render_height() as f64;
        let caret_x = area.x + (x as f64 * scale_x) as i32;
        let caret_y = area.y + (y as f64 * scale_y) as i32;
        let bottom = area.y + ((y + height) as f64 * scale_y) as i32;
        with_live_state(window.handle(), |state| {
            state
                .backend
                .set_ime_cursor_area(caret_x, caret_y, 1, bottom - caret_y)
        });
    }
}
