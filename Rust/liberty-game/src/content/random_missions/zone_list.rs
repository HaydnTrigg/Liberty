use crate::server::space::StarSystemsZoneEnumerator;
use crate::server::space::StarSystemsZoneEnumeratorBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct ZoneList {
    pub this: Weak<Self>,
    pub base: StarSystemsZoneEnumeratorBase,
    pub zones: RefCell<Vec<u32>>,
}

impl ZoneList {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StarSystemsZoneEnumeratorBase::new(),
            zones: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StarSystemsZoneEnumerator for ZoneList {
    fn star_systems_zone_enumerator_base(&self) -> &StarSystemsZoneEnumeratorBase {
        &self.base
    }
    fn star_systems_zone_enumerator_rc(&self) -> Rc<dyn StarSystemsZoneEnumerator> {
        self.rc()
    }
    fn zone(&self, id: u32, _ini: &mut IniReader) {
        self.zones.borrow_mut().push(id);
    }
}
