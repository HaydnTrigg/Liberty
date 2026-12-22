use crate::common::IniReaderExtensionsTrait;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::f64::consts::PI;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct DetailSwitchTable {
    pub this: Weak<Self>,
    pub table: RefCell<Vec<(f32, f32)>>,
    pub fov: Cell<f32>,
}

impl DetailSwitchTable {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            table: RefCell::new(Vec::with_capacity(16)),
            fov: Cell::new(20.0),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_switch_distance(&self, distance: f32) -> f32 {
        let table = self.table.borrow();
        let count = table.len() as i32;
        if count == 0 {
            return 1.0;
        }
        if distance >= table[0].0 {
            return table[0].1;
        }
        if distance <= table[(count - 1) as usize].0 {
            return table[(count - 1) as usize].1;
        }
        for entry_index in 0..(count - 1) as usize {
            if table[entry_index].0 >= distance && table[entry_index + 1].0 <= distance {
                let far_distance = table[entry_index].0;
                let far_value = table[entry_index].1;
                return far_value
                    + (table[entry_index + 1].1 - far_value) * (distance - far_distance)
                        / (table[entry_index + 1].0 - far_distance);
            }
        }
        1.0
    }
    pub fn adjust_distance(&self, distance: f32, new_fov: f32) -> f32 {
        const DEGREES_TO_RADIANS: f32 = (PI / 180.0) as f32;
        let new_tangent = ((new_fov * DEGREES_TO_RADIANS) as f64).tan() as f32;
        let tangent = ((self.fov.get() * DEGREES_TO_RADIANS) as f64).tan() as f32;
        distance * (new_tangent / tangent)
    }
    fn add_table_entry(&self, distance: f32, value: f32) {
        self.table.borrow_mut().push((distance, value));
    }
    pub fn read_from_ini(&self, ini: &mut IniReader) {
        while ini.read_value() {
            if ini.is_value("switch") {
                let distance = ini.get_number(0) as f32;
                let value = ini.get_number(1) as f32;
                self.add_table_entry(distance, value);
            } else if ini.is_value("fovx") {
                self.fov.set((ini.get_number(0) * 0.5) as f32);
            }
        }
    }
}
