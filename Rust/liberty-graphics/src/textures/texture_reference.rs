use std::cell::{Cell, RefCell};
use std::hash::{Hash, Hasher};
use std::rc::{Rc, Weak};

use crate::textures::{TextureFrame, TextureLibrary, TextureObject, TexturePlayMode};

struct TextureReferenceData {
    library: RefCell<Option<Weak<RefCell<TextureLibrary>>>>,
    total_time: Cell<f64>,
    texture: TextureObject,
    frame_number: Cell<u32>,
    frame_time: Cell<f64>,
    play_mode: Cell<TexturePlayMode>,
}

#[derive(Clone)]
pub struct TextureReference(Rc<TextureReferenceData>);

thread_local! {
    static NONE: TextureReference = TextureReference::new(None, TextureObject::none());
}

impl TextureReference {
    pub fn none() -> TextureReference {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(
        library: Option<Weak<RefCell<TextureLibrary>>>,
        texture: TextureObject,
    ) -> TextureReference {
        let created = TextureReference(Rc::new(TextureReferenceData {
            library: RefCell::new(library),
            total_time: Cell::new(0.0),
            texture,
            frame_number: Cell::new(0),
            frame_time: Cell::new(0.0),
            play_mode: Cell::new(TexturePlayMode::Looped),
        }));
        let frames_per_second = created.frames_per_second();
        if (frames_per_second as f64).abs() > 0.00001 {
            created.0.total_time.set(
                (created.0.texture.frames_count() as f32 / frames_per_second) as f64 - 0.000001,
            );
        }
        created
    }

    pub(crate) fn texture(&self) -> &TextureObject {
        &self.0.texture
    }

    pub fn frame_count(&self) -> u32 {
        self.0.texture.frames_count() as u32
    }

    pub(crate) fn frame_number(&self) -> u32 {
        self.0.frame_number.get()
    }

    pub fn play_mode(&self) -> TexturePlayMode {
        self.0.play_mode.get()
    }

    pub fn set_play_mode(&self, value: TexturePlayMode) {
        self.0.play_mode.set(value);
    }

    pub(crate) fn frames_per_second(&self) -> f32 {
        self.0.texture.frames_per_second()
    }

    pub fn update(&self, milliseconds: f32) {
        if self.0.texture.frames_count() <= 1 {
            return;
        }
        let seconds = (milliseconds * 0.001f32) as f64;
        let mut time = 0.0;
        match self.play_mode() {
            TexturePlayMode::Looped => {
                self.0.frame_time.set(self.0.frame_time.get() + seconds);
                time = self.0.frame_time.get() % self.0.total_time.get();
            }
            TexturePlayMode::OneTime => {
                self.0.frame_time.set(self.0.frame_time.get() + seconds);
                time = self
                    .0
                    .frame_time
                    .get()
                    .min(self.0.total_time.get())
                    .max(0.0);
            }
            _ => {}
        }
        self.set_frame_time(time as f32);
    }

    pub fn current_frame(&self) -> TextureFrame {
        self.frame(self.frame_number())
    }

    pub fn frame(&self, frame: u32) -> TextureFrame {
        self.0
            .texture
            .frame(frame.min((self.0.texture.frames_count() as u32).wrapping_sub(1)))
    }

    pub(crate) fn set_frame_time(&self, time: f32) {
        self.0.frame_time.set(time as f64);
        let count = self.0.texture.frames_count() as f64;
        let number = ((self.0.frame_time.get() * self.frames_per_second() as f64) % count).floor()
            as i32 as u32;
        self.0.frame_number.set(number);
        self.set_frame_number(number);
    }

    pub fn dispose(&self) {
        let library = self.0.library.borrow_mut().take();
        if let Some(library) = library.and_then(|library| library.upgrade()) {
            library.borrow_mut().release_reference(self);
        }
    }

    pub(crate) fn set_frame_number(&self, frame: u32) {
        if frame < self.0.texture.frames_count() as u32 {
            self.0.frame_number.set(frame);
        }
    }
}

impl PartialEq for TextureReference {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for TextureReference {}

impl Hash for TextureReference {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (Rc::as_ptr(&self.0) as usize).hash(state);
    }
}
