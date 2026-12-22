use crate::common::RdlEntry;
use crate::common::RdlNode;
use crate::common::RenderDisplayList;
use crate::common::RenderDisplayListBase;
use crate::common::TextAttributesNode;
use crate::common::TextRenderAttributes;
use crate::common::TextStyle;
use indexmap::IndexMap;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static STYLE_COLLECTION_STYLES: RefCell<IndexMap<TextStyle, Rc<StyleCollectionStyle>>> = RefCell::new(Default::default());
    static STYLE_COLLECTION_EMPTY_STYLE: RefCell<Rc<dyn RenderDisplayList>> = RefCell::new(StyleCollection::initial_empty_style());
}

#[derive(Clone, Copy, Default)]
pub struct StyleCollection;

impl StyleCollection {
    pub fn with_styles<R>(
        f: impl FnOnce(&RefCell<IndexMap<TextStyle, Rc<StyleCollectionStyle>>>) -> R,
    ) -> R {
        STYLE_COLLECTION_STYLES.with(f)
    }
    fn initial_empty_style() -> Rc<dyn RenderDisplayList> {
        RenderDisplayListBase::new_rc()
    }
    fn with_empty_style<R>(f: impl FnOnce(&RefCell<Rc<dyn RenderDisplayList>>) -> R) -> R {
        STYLE_COLLECTION_EMPTY_STYLE.with(f)
    }
    pub fn set_style(id: TextStyle, style: &Rc<dyn RenderDisplayList>) {
        let nodes = style.render_display_list_base().nodes.borrow().clone();
        let target = StyleCollection::get_or_add_style(id);
        if std::ptr::eq(
            target.render_display_list_base(),
            style.render_display_list_base(),
        ) {
            return;
        }
        target.copy_nodes(&nodes);
    }
    pub fn set_style_attributes(id: TextStyle, attributes: &Rc<TextRenderAttributes>) {
        StyleCollection::get_or_add_style(id).set(attributes);
    }
    fn get_or_add_style(id: TextStyle) -> Rc<StyleCollectionStyle> {
        let found = StyleCollection::with_styles(|styles| styles.borrow().get(&id).cloned());
        match found {
            Some(style) => style,
            None => {
                let style = StyleCollectionStyle::new();
                StyleCollection::with_styles(|styles| {
                    styles.borrow_mut().insert(id, style.clone())
                });
                style
            }
        }
    }
    pub fn get_style(id: TextStyle) -> Rc<dyn RenderDisplayList> {
        match StyleCollection::with_styles(|styles| styles.borrow().get(&id).cloned()) {
            Some(style) => style,
            None => StyleCollection::with_empty_style(|style| style.borrow().clone()),
        }
    }
}

#[derive(Default)]
pub struct StyleCollectionStyle {
    pub this: Weak<Self>,
    pub base: RenderDisplayListBase,
}

impl StyleCollectionStyle {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: RenderDisplayListBase::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set(&self, attributes: &Rc<TextRenderAttributes>) {
        self.base.nodes.borrow_mut().clear();
        let node = TextAttributesNode::new_new_attributes_new_mask_new_default_mask(
            attributes, 0xFFFFFFFF, 0,
        );
        let node: Rc<dyn RdlNode> = node;
        self.base.nodes.borrow_mut().push(RdlEntry::new(&node));
    }
}

impl RenderDisplayList for StyleCollectionStyle {
    fn render_display_list_base(&self) -> &RenderDisplayListBase {
        &self.base
    }
    fn render_display_list_rc(&self) -> Rc<dyn RenderDisplayList> {
        self.rc()
    }
}
