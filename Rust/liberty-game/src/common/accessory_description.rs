use crate::common::CostumeDescriptions;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct AccessoryDescription {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub mesh: RefCell<String>,
    pub accessory_hardpoint: RefCell<String>,
    pub character_hardpoint: RefCell<String>,
    pub materials: RefCell<Vec<String>>,
}

impl AccessoryDescription {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            mesh: RefCell::new("".to_string()),
            accessory_hardpoint: RefCell::new("".to_string()),
            character_hardpoint: RefCell::new("".to_string()),
            materials: RefCell::new(Default::default()),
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
    pub fn initialize(
        &self,
        name: Option<&str>,
        mesh_name: String,
        accessory_hardpoint_name: String,
        character_hardpoint_name: String,
        material_list: &[String],
    ) {
        self.id.set(CostumeDescriptions::name_to_id(name));
        *self.mesh.borrow_mut() = mesh_name;
        *self.accessory_hardpoint.borrow_mut() = accessory_hardpoint_name;
        *self.character_hardpoint.borrow_mut() = character_hardpoint_name;
        *self.materials.borrow_mut() = material_list.to_vec();
    }
}
