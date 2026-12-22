use crate::common::registry_store::RegistryValue;
use crate::interface::RegistryKeyStack;
use crate::interface::UIFastTableBase;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct UITableState {
    pub this: Weak<Self>,
    pub rows: RefCell<Vec<f32>>,
    pub columns: RefCell<Vec<f32>>,
}

impl UITableState {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            rows: RefCell::new(Default::default()),
            columns: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn float_bytes(values: &[f32]) -> Vec<u8> {
        values
            .iter()
            .flat_map(|value| value.to_le_bytes())
            .collect()
    }
    pub fn save(&self, key: &Rc<RegistryKeyStack>) {
        if !self.columns.borrow().is_empty() {
            key.set_value(
                Some("Columns"),
                RegistryValue::Binary(Self::float_bytes(&self.columns.borrow())),
            );
        }
        if !self.rows.borrow().is_empty() {
            key.set_value(
                Some("Rows"),
                RegistryValue::Binary(Self::float_bytes(&self.rows.borrow())),
            );
        }
    }
    pub fn load(&self, key: &Rc<RegistryKeyStack>) -> bool {
        Self::read_floats(key, Some("Columns"), &mut self.columns.borrow_mut());
        Self::read_floats(key, Some("Rows"), &mut self.rows.borrow_mut());
        true
    }
    pub fn read_floats(key: &Rc<RegistryKeyStack>, name: Option<&str>, values: &mut Vec<f32>) {
        let size = UIFastTableBase::get_binary_size(key, name);
        if size == -1 {
            return;
        }

        let count = size as u32 / 4;
        let mut data = vec![0u8; ((count + 1) * 4) as usize];
        if UIFastTableBase::get_binary(key, name, &mut data, size as u32) == size {
            *values = data[..(count * 4) as usize]
                .as_chunks::<4>()
                .0
                .iter()
                .map(|bytes| f32::from_le_bytes([bytes[0], bytes[1], bytes[2], bytes[3]]))
                .collect();
        }
    }
}
