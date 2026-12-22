use crate::common::IdString;
use crate::common::IniReaderExtensionsTrait;
use crate::content::ContentModule;
use crate::content::FormationPosition;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Formation {
    pub this: Weak<Self>,
    pub id: Cell<IdString>,
    pub position: Vector,
    pub orientation: Matrix3,
    pub positions: RefCell<Vec<Rc<FormationPosition>>>,
}

impl Formation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(IdString::new()),
            position: Vector::default(),
            orientation: Matrix3::identity(),
            positions: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_position(&self, index: u32) -> Vector {
        let positions = self.positions.borrow();
        if index < positions.len() as u32 {
            return self.orientation * positions[index as usize].position + self.position;
        }
        Vector::new(0.0, 0.0, 0.0)
    }
    pub fn get_placement(&self, index: u32, position: &mut Vector, orientation: &mut Matrix3) {
        let positions = self.positions.borrow();
        if index >= positions.len() as u32 {
            return;
        }
        *position = self.orientation * positions[index as usize].position + self.position;
        *orientation = self.orientation * positions[index as usize].orientation;
    }
    pub fn is_player_position(&self, index: u32) -> bool {
        let positions = self.positions.borrow();
        index < positions.len() as u32 && positions[index as usize].player
    }
    pub fn read(ini: &mut IniReader) {
        let formation = Formation::new();
        let mut nickname = IdString::new();
        let orientation = Matrix3::identity();

        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = IdString::new_name(Some(&ini.value()));
                formation.id.set(nickname);
            } else if ini.is_value("pos") || ini.is_value("pl_pos") {
                let is_player_position = ini.is_value("pl_pos");
                let position = ini.get_vector();
                formation
                    .positions
                    .borrow_mut()
                    .push(FormationPosition::new(
                        position,
                        orientation,
                        is_player_position,
                    ));
            }
        }

        ContentModule::current()
            .formations
            .borrow_mut()
            .entry(nickname.get_id())
            .or_insert(formation);
    }
    pub fn clear_all() {
        ContentModule::current().formations.borrow_mut().clear();
    }
    pub fn find(id: u32) -> Option<Rc<Formation>> {
        ContentModule::current()
            .formations
            .borrow()
            .get(&id)
            .cloned()
    }
    pub fn require(id: u32) -> Rc<Formation> {
        Self::find(id).unwrap_or_else(|| panic!("There is no formation {id}."))
    }
    pub fn census() -> BTreeMap<u32, Rc<Formation>> {
        ContentModule::current().formations.borrow().clone()
    }
}
