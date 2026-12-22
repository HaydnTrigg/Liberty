use liberty_game::common::TextRenderAttributes;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RichTextEditCharacter {
    pub this: Weak<Self>,
    pub character: Cell<u16>,
    pub attributes: Rc<TextRenderAttributes>,
}

impl RichTextEditCharacter {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            character: Cell::new(0),
            attributes: TextRenderAttributes::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<RichTextEditCharacter> {
        let copy = RichTextEditCharacter::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<RichTextEditCharacter>) {
        self.character.set(other.character.get());
        self.attributes.copy_from(&other.attributes);
    }
}
