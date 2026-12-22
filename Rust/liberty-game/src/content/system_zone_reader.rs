use crate::content::SystemPathLabel;
use crate::content::SystemZone;
use crate::content::systems::SystemInfo;
use crate::server::space::StarSystemsZoneEnumerator;
use crate::server::space::StarSystemsZoneEnumeratorBase;
use liberty_files::ini::IniReader;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct SystemZoneReader {
    pub this: Weak<Self>,
    pub base: StarSystemsZoneEnumeratorBase,
    pub system: Rc<SystemInfo>,
    pub read_population: bool,
    pub zones: RefCell<Vec<Rc<SystemZone>>>,
    pub path_labels: RefCell<Option<Vec<Rc<SystemPathLabel>>>>,
}

impl SystemZoneReader {
    pub fn new(
        system: Rc<SystemInfo>,
        read_population: bool,
        zones: Vec<Rc<SystemZone>>,
        path_labels: Vec<Rc<SystemPathLabel>>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: StarSystemsZoneEnumeratorBase::new(),
            system,
            read_population,
            zones: RefCell::new(zones),
            path_labels: RefCell::new(Some(path_labels)),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

impl StarSystemsZoneEnumerator for SystemZoneReader {
    fn star_systems_zone_enumerator_base(&self) -> &StarSystemsZoneEnumeratorBase {
        &self.base
    }
    fn star_systems_zone_enumerator_rc(&self) -> Rc<dyn StarSystemsZoneEnumerator> {
        self.rc()
    }
    fn zone(&self, id: u32, ini: &mut IniReader) {
        let zone = SystemZone::new(id, self.system.clone());
        let path_label = SystemPathLabel::new();
        if zone.read(ini, &path_label, self.read_population) {
            self.zones.borrow_mut().push(zone);
            if let Some(path_labels) = self.path_labels.borrow_mut().as_mut()
                && path_label.zone.get() != 0
            {
                path_labels.push(path_label);
            }
        }
    }
}
