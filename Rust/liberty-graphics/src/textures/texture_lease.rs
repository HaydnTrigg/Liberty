use std::cell::RefCell;
use std::rc::{Rc, Weak};

use crate::textures::{TextureLibrary, TextureObject};

struct TextureLeaseData {
    library: RefCell<Option<Weak<RefCell<TextureLibrary>>>>,
    texture: TextureObject,
}

#[derive(Clone)]
pub struct TextureLease(Rc<TextureLeaseData>);

thread_local! {
    static NONE: TextureLease = TextureLease::new(None, TextureObject::none());
}

impl TextureLease {
    pub fn none() -> TextureLease {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(
        library: Option<Weak<RefCell<TextureLibrary>>>,
        texture: TextureObject,
    ) -> TextureLease {
        TextureLease(Rc::new(TextureLeaseData {
            library: RefCell::new(library),
            texture,
        }))
    }

    pub fn texture(&self) -> TextureObject {
        self.0.texture.clone()
    }

    pub fn dispose(&self) {
        let library = self.0.library.borrow_mut().take();
        if let Some(library) = library.and_then(|library| library.upgrade()) {
            library.borrow_mut().release_object(&self.0.texture);
        }
    }
}

impl PartialEq for TextureLease {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for TextureLease {}
