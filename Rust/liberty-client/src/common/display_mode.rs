use crate::CommandLine;
use crate::common::InterfaceLayout;
use liberty_files::ini::Numbers;
use liberty_graphics::AntiAliasing;
use liberty_platform::WindowMode;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DisplayMode {
    pub this: Weak<Self>,
    pub width: Cell<u32>,
    pub height: Cell<u32>,
    pub color_bpp: Cell<i32>,
    pub depth_bpp: Cell<i32>,
    pub stencil_bpp: Cell<i32>,
    pub present_interval: Cell<i32>,
    pub buffer_count: Cell<i32>,
    pub flip: Cell<bool>,
    pub window_mode: Cell<WindowMode>,
    pub anti_aliasing: Cell<AntiAliasing>,
    pub interface_layout: Cell<InterfaceLayout>,
}

impl DisplayMode {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            width: Cell::new(0),
            height: Cell::new(0),
            color_bpp: Cell::new(-1),
            depth_bpp: Cell::new(-1),
            stencil_bpp: Cell::new(0),
            present_interval: Cell::new(1),
            buffer_count: Cell::new(2),
            flip: Cell::new(true),
            window_mode: Cell::new(WindowMode::default()),
            anti_aliasing: Cell::new(AntiAliasing::default()),
            interface_layout: Cell::new(InterfaceLayout::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<DisplayMode> {
        let copy = DisplayMode::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<DisplayMode>) {
        self.width.set(other.width.get());
        self.height.set(other.height.get());
        self.color_bpp.set(other.color_bpp.get());
        self.depth_bpp.set(other.depth_bpp.get());
        self.stencil_bpp.set(other.stencil_bpp.get());
        self.present_interval.set(other.present_interval.get());
        self.buffer_count.set(other.buffer_count.get());
        self.flip.set(other.flip.get());
        self.window_mode.set(other.window_mode.get());
        self.anti_aliasing.set(other.anti_aliasing.get());
        self.interface_layout.set(other.interface_layout.get());
    }
    pub fn parse(&self, command_line: &Rc<CommandLine>) {
        let mut word_index = 0u32;
        while word_index < command_line.count() {
            let word: Vec<u16> = command_line.words.borrow()[word_index as usize]
                .encode_utf16()
                .collect();
            word_index += 1;
            if word.first() != Some(&u16::from(b'+')) && word.first() != Some(&u16::from(b'-')) {
                continue;
            }

            let positive = word[0] != u16::from(b'-');
            let option = if word.len() > 1 && word[1] < 0x80 {
                (word[1] as u8).to_ascii_uppercase()
            } else {
                0
            };
            let word = String::from_utf16_lossy(&word[word.len().min(2)..]);

            match option {
                b'F' => self.window_mode.set(if positive {
                    WindowMode::Windowed
                } else {
                    WindowMode::Fullscreen
                }),
                b'W' => self.window_mode.set(WindowMode::Windowed),
                b'B' => self.flip.set(!positive),
                b'M' => {
                    let (width, height) = match Numbers::parse_clamped_int(&word) {
                        320 => (320, 240),
                        512 => (512, 384),
                        800 => (800, 600),
                        1024 => (1024, 768),
                        _ => (640, 480),
                    };
                    self.width.set(width);
                    self.height.set(height);
                }
                _ => {}
            }
        }
    }
}
