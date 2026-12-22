use crate::common::IdString;
use crate::content::ContentModule;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct PhantomLoot {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub min_toughness: Cell<i32>,
    pub max_toughness: Cell<i32>,
    pub chance: Cell<f32>,
    pub min_drop: Cell<i32>,
    pub max_drop: Cell<i32>,
}

impl PhantomLoot {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(Default::default()),
            min_toughness: Cell::new(Default::default()),
            max_toughness: Cell::new(Default::default()),
            chance: Cell::new(Default::default()),
            min_drop: Cell::new(Default::default()),
            max_drop: Cell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_all(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("PhantomLoot") {
                continue;
            }
            let loot = PhantomLoot::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    loot.nickname.set(IdString::from(ini.value().as_str()));
                } else if ini.is_value("toughness_range") {
                    loot.min_toughness.set(ini.get_int(0));
                    loot.max_toughness.set(ini.get_int(1));
                    if loot.max_toughness.get() == -1 {
                        loot.max_toughness.set(i32::MAX);
                    }
                } else if ini.is_value("percent_chance") {
                    loot.chance.set(ini.get_float(0) * 0.01);
                } else if ini.is_value("num_to_drop") {
                    loot.min_drop.set(ini.get_int(0));
                    loot.max_drop.set(ini.get_int(1));
                }
            }
            ContentModule::current()
                .phantom_loot
                .borrow_mut()
                .push(loot);
        }
    }
    pub fn get(toughness: i32, loot: &mut Vec<Rc<PhantomLoot>>) {
        for entry in ContentModule::current().phantom_loot.borrow().iter() {
            if entry.min_toughness.get() <= toughness && entry.max_toughness.get() >= toughness {
                loot.push(entry.clone());
            }
        }
    }
}
