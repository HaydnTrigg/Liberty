use std::cell::RefCell;
use std::hash::{Hash, Hasher};
use std::rc::{Rc, Weak};

use crate::textures::{TextureLibrary, TextureReference};

struct TextureSetData {
    library: RefCell<Option<Weak<RefCell<TextureLibrary>>>>,
    references: Vec<TextureReference>,
}

#[derive(Clone)]
pub struct TextureSet(Rc<TextureSetData>);

thread_local! {
    static NONE: TextureSet = TextureSet::new(None, Vec::new());
}

impl TextureSet {
    pub fn none() -> TextureSet {
        NONE.with(|none| none.clone())
    }

    pub(crate) fn new(
        library: Option<Weak<RefCell<TextureLibrary>>>,
        references: Vec<TextureReference>,
    ) -> TextureSet {
        TextureSet(Rc::new(TextureSetData {
            library: RefCell::new(library),
            references,
        }))
    }

    pub(crate) fn references(&self) -> &[TextureReference] {
        &self.0.references
    }

    pub fn dispose(&self) {
        let library = self.0.library.borrow_mut().take();
        if let Some(library) = library.and_then(|library| library.upgrade()) {
            library.borrow_mut().release_set(self);
        }
    }
}

impl PartialEq for TextureSet {
    fn eq(&self, other: &Self) -> bool {
        Rc::ptr_eq(&self.0, &other.0)
    }
}

impl Eq for TextureSet {}

impl Hash for TextureSet {
    fn hash<H: Hasher>(&self, state: &mut H) {
        (Rc::as_ptr(&self.0) as usize).hash(state);
    }
}
