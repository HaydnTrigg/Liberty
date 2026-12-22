use crate::common::Csys;
use crate::common::PetalCategory;
use crate::common::ThornRenderType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct RoomPropInfo {
    pub this: Weak<Self>,
    pub template_name: RefCell<Option<String>>,
    pub name: RefCell<Option<String>>,
    pub category: Cell<PetalCategory>,
    pub csys: Rc<Csys>,
    pub lit_ambient: Cell<bool>,
    pub lit_dynamic: Cell<bool>,
    pub fog: Cell<bool>,
    pub hardpoint: Cell<bool>,
    pub light_group: Cell<u8>,
    pub sort_group: Cell<i8>,
    pub render_type: Cell<ThornRenderType>,
    pub loadout: RefCell<Option<String>>,
    pub priority: Cell<u32>,
    pub running_lights: Cell<bool>,
}

impl RoomPropInfo {
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            template_name: RefCell::new(None),
            name: RefCell::new(None),
            category: Cell::new(PetalCategory::default()),
            csys: Csys::new(),
            lit_ambient: Cell::new(false),
            lit_dynamic: Cell::new(false),
            fog: Cell::new(false),
            hardpoint: Cell::new(false),
            light_group: Cell::new(0),
            sort_group: Cell::new(0),
            render_type: Cell::new(ThornRenderType::default()),
            loadout: RefCell::new(None),
            priority: Cell::new(0),
            running_lights: Cell::new(false),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        *self.template_name.borrow_mut() = None;
        *self.name.borrow_mut() = None;
        self.category.set(PetalCategory::None);
        self.csys.set_identity();
        self.lit_ambient.set(true);
        self.lit_dynamic.set(true);
        self.fog.set(true);
        self.hardpoint.set(false);
        self.light_group.set(0);
        self.sort_group.set(0);
        self.render_type.set(ThornRenderType::Model);
        *self.loadout.borrow_mut() = None;
        self.priority.set(0);
        self.running_lights.set(false);
    }
    pub fn destroy(&self) {
        *self.template_name.borrow_mut() = None;
        *self.name.borrow_mut() = None;
        *self.loadout.borrow_mut() = None;
    }
}
