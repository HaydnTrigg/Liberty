use crate::common::RdlEntry;
use crate::common::TextRenderContext;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RenderDisplayListBase {
    pub this: Weak<Self>,
    pub nodes: RefCell<Vec<Rc<RdlEntry>>>,
}

impl RenderDisplayListBase {
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            nodes: RefCell::new(Default::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

pub trait RenderDisplayList: Any {
    fn render_display_list_base(&self) -> &RenderDisplayListBase;
    fn render_display_list_rc(&self) -> Rc<dyn RenderDisplayList>;
    fn destruct(&self) {
        render_display_list_destruct(self)
    }
    fn delete(&self) {
        self.destruct()
    }
    fn copy_from(&self, other: &Rc<dyn RenderDisplayList>) {
        let others = other.render_display_list_base().nodes.borrow().clone();
        if std::ptr::eq(
            other.render_display_list_base(),
            self.render_display_list_base(),
        ) {
            return;
        }
        self.copy_nodes(&others);
    }
    fn copy_nodes(&self, others: &[Rc<RdlEntry>]) {
        if std::ptr::eq(
            self.render_display_list_base().nodes.borrow().as_ptr(),
            others.as_ptr(),
        ) {
            return;
        }
        let copies: Vec<Rc<RdlEntry>> = others
            .iter()
            .map(|entry| RdlEntry::duplicate(entry))
            .collect();
        let mut nodes = self.render_display_list_base().nodes.borrow_mut();
        nodes.clear();
        nodes.extend(copies);
    }
    fn execute(&self, context: &Rc<dyn TextRenderContext>, render: bool) {
        let nodes = self.render_display_list_base().nodes.borrow().clone();
        for entry in nodes {
            entry.required_node().execute(context, render);
        }
    }
    fn update(&self, delta: f32) {
        let nodes = self.render_display_list_base().nodes.borrow().clone();
        for entry in nodes {
            entry.required_node().update(delta);
        }
    }
    fn get_element_count(&self) -> i32 {
        let mut count = 0;
        let nodes = self.render_display_list_base().nodes.borrow().clone();
        for entry in nodes {
            let mut size = 0;
            entry.required_node().get_element_size(&mut size);
            count += size;
        }
        count
    }
    fn get_element_position(
        &self,
        context: &Rc<dyn TextRenderContext>,
        element: i32,
        x: &mut f32,
        y: &mut f32,
        height: &mut f32,
    ) -> bool {
        let mut element = element;
        let mut offset = 0;
        let nodes = self.render_display_list_base().nodes.borrow().clone();
        for entry in nodes {
            let mut size = 0;
            entry.required_node().get_element_size(&mut size);
            if element < size {
                entry
                    .required_node()
                    .get_element_position(element, context, &mut offset);
                break;
            }
            entry.required_node().execute(context, false);
            element -= size;
        }
        *x = (context.get_position_x() + offset) as f32;
        *y = context.get_position_y() as f32;
        *height = context.get_cell_height() as f32;
        true
    }
}

pub fn render_display_list_destruct<This: RenderDisplayList + ?Sized>(this: &This) {
    let nodes = this.render_display_list_base().nodes.borrow().clone();
    for entry in nodes {
        entry.delete();
    }
}

impl RenderDisplayList for RenderDisplayListBase {
    fn render_display_list_base(&self) -> &RenderDisplayListBase {
        self
    }
    fn render_display_list_rc(&self) -> Rc<dyn RenderDisplayList> {
        self.rc()
    }
}
