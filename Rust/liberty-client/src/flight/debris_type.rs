use crate::flight::DebrisDeath;
use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;
use liberty_game::common::CensusScope;
use liberty_game::common::CensusWriter;
use liberty_game::common::IdString;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static DEBRIS_TYPE_TYPES: RefCell<BTreeMap<u32, Rc<DebrisType>>> = RefCell::new(Default::default());
    static DEBRIS_TYPE_DEFAULT: Rc<DebrisType> = DebrisType::initial_default();
}

#[derive(Default)]
pub struct DebrisType {
    pub this: Weak<Self>,
    pub lifetime_min: Cell<f32>,
    pub lifetime_max: Cell<f32>,
    pub death_method: Cell<DebrisDeath>,
    pub explosion: Cell<IdString>,
    pub trail: Cell<IdString>,
    pub linear_drag: Cell<f32>,
    pub angular_drag: Cell<Vector>,
}

impl DebrisType {
    pub fn with_types<R>(f: impl FnOnce(&RefCell<BTreeMap<u32, Rc<DebrisType>>>) -> R) -> R {
        DEBRIS_TYPE_TYPES.with(f)
    }
    fn initial_default() -> Rc<DebrisType> {
        Self::new()
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            lifetime_min: Cell::new(0.0),
            lifetime_max: Cell::new(f32::MAX),
            death_method: Cell::new(DebrisDeath::Vanishing),
            explosion: Cell::new(IdString::new()),
            trail: Cell::new(IdString::new()),
            linear_drag: Cell::new(0.0),
            angular_drag: Cell::new(Vector::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find(id: u32) -> Option<Rc<DebrisType>> {
        Self::with_types(|types| types.borrow().get(&id).cloned())
    }
    pub fn get_default() -> Rc<DebrisType> {
        DEBRIS_TYPE_DEFAULT.with(Clone::clone)
    }
    pub fn load(file: &str, quiet: bool) {
        let mut ini = IniReader::new();
        if ini.open(file) {
            while ini.read_header() {
                if ini.is_header("Debris") {
                    Self::read_section(&mut ini, quiet);
                }
            }
        } else {
            Log::warning(&format!("Failed to open debris file[{file}]."));
        }
    }
    pub fn shutdown() {
        Self::with_types(|types| types.borrow_mut().clear());
    }
    pub fn write_census(census: &Rc<CensusWriter>) {
        census.section(Some("client.debris"));
        let types = Self::with_types(|types| types.borrow().clone());
        for (id, r#type) in &types {
            let _scope = CensusScope::new(census.clone(), &format!("debris 0x{id:08x}"));
            census.real(Some("lifetime_min"), r#type.lifetime_min.get());
            census.real(Some("lifetime_max"), r#type.lifetime_max.get());
            census.integer(Some("death_method"), r#type.death_method.get() as i64);
            census.hex(Some("explosion"), r#type.explosion.get().id);
            census.hex(Some("trail"), r#type.trail.get().id);
            census.real(Some("linear_drag"), r#type.linear_drag.get());
            census.vector(Some("angular_drag"), r#type.angular_drag.get());
        }
        let _total_scope = CensusScope::new(census.clone(), "debris");
        census.integer(Some("count"), types.len() as i64);
    }
    pub fn read_section(ini: &mut IniReader, quiet: bool) {
        let r#type = Self::new();
        let mut nickname = IdString::new();

        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = IdString::new_name(Some(&ini.value()));
            } else if ini.is_value("trail") {
                r#type.trail.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("lifetime") {
                r#type.lifetime_min.set(ini.get_float(0));
                if !ini.is_empty(1) {
                    let lifetime_max = ini.get_float(1);
                    r#type
                        .lifetime_max
                        .set(if r#type.lifetime_min.get() < lifetime_max {
                            lifetime_max
                        } else {
                            r#type.lifetime_min.get()
                        });
                } else {
                    r#type.lifetime_max.set(r#type.lifetime_min.get());
                }
            } else if ini.is_value("explosion") {
                r#type.explosion.set(IdString::new_name(Some(&ini.value())));
            } else if ini.is_value("death_method") {
                let method = ini.value();
                if eq_ignore_case(&method, "exploding") {
                    r#type.death_method.set(DebrisDeath::Exploding);
                } else if eq_ignore_case(&method, "vanishing") {
                    r#type.death_method.set(DebrisDeath::Vanishing);
                }
            } else if ini.is_value("linear_drag") {
                r#type.linear_drag.set(ini.get_float(0));
            } else if ini.is_value("angular_drag") {
                r#type.angular_drag.set(Vector::new(
                    ini.get_float(0),
                    ini.get_float(1),
                    ini.get_float(2),
                ));
            }
        }

        if nickname.is_empty() {
            return;
        }

        let added = Self::with_types(|types| {
            let mut types = types.borrow_mut();
            let added = !types.contains_key(&nickname.id);
            if added {
                types.insert(nickname.id, r#type);
            }
            added
        });
        if !added && !quiet {
            Log::warning(&format!(
                "Duplicate [Debris] name({}).  First kept, second ignored!",
                nickname.get_string()
            ));
        }
    }
}
