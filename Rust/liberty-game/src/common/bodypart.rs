use crate::common::CostumeDescriptions;
use crate::common::DetailSwitchTable;
use crate::common::Gender;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Bodypart {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub mesh: RefCell<String>,
    pub gender: Cell<Gender>,
    pub switch_table: RefCell<Option<Rc<DetailSwitchTable>>>,
}

impl Bodypart {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            mesh: RefCell::new("".to_string()),
            gender: Cell::new(Default::default()),
            switch_table: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_mesh(&self) -> Option<String> {
        Some(self.mesh.borrow().clone())
    }
    pub fn get_name_crc(&self) -> u32 {
        self.id.get()
    }
    pub fn required_switch_table(&self) -> Rc<DetailSwitchTable> {
        self.switch_table
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The body part has no level of detail table."))
    }
    pub fn initialize(
        &self,
        name: Option<&str>,
        mesh_name: String,
        part_gender: Gender,
        table: Option<Rc<DetailSwitchTable>>,
    ) {
        self.id.set(CostumeDescriptions::name_to_id(name));
        *self.mesh.borrow_mut() = mesh_name;
        self.gender.set(part_gender);
        *self.switch_table.borrow_mut() = table;
    }
    pub fn get_name(&self) -> String {
        self.id.get().to_string()
    }
}
