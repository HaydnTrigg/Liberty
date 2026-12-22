use crate::Arrays;
use crate::common::NicknameId;
use crate::common::PetalCategory;
use crate::common::UniqueCacheString;
use liberty_files::DataFolder;
use liberty_files::ini::IniReader;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static PETAL_INTERFACE_DATABASE_CATEGORY_NAMES: RefCell<Vec<Option<String>>> = RefCell::new(PetalInterfaceDatabase::initial_category_names());
}

#[derive(Default)]
pub struct PetalInterfaceDatabase {
    pub this: Weak<Self>,
    records: Vec<RefCell<BTreeMap<u32, Rc<PetalInterfaceDatabasePetalRecord>>>>,
}

impl PetalInterfaceDatabase {
    fn initial_category_names() -> Vec<Option<String>> {
        [
            "Room",
            "Spaceship",
            "Solar",
            "Asteroid",
            "Equipment",
            "Equipment Cart",
            "Prop",
        ]
        .iter()
        .map(|name| Some(name.to_string()))
        .collect()
    }
    fn with_category_names<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        PETAL_INTERFACE_DATABASE_CATEGORY_NAMES.with(f)
    }
    pub const MAX_HARDPOINTS: i32 = 16;
    const CATEGORY_COUNT: i32 = 7;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            records: (0..Self::CATEGORY_COUNT)
                .map(|_| RefCell::new(BTreeMap::new()))
                .collect(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn get_records(
        &self,
        category: PetalCategory,
    ) -> BTreeMap<u32, Rc<PetalInterfaceDatabasePetalRecord>> {
        self.records[category.0 as usize].borrow().clone()
    }
    pub fn destroy(&self) {
        for category in &self.records {
            category.borrow_mut().clear();
        }
    }
    pub fn load_from_ini(&self, file: Option<&str>) {
        let path = DataFolder::path(file.unwrap_or(""));

        let mut hardpoints = Arrays::text(Self::MAX_HARDPOINTS);

        let mut ini = IniReader::new();
        if !ini.open(&path) {
            Log::error(&format!("Cannot open petal database file {path}"));
            return;
        }

        while ini.read_header() {
            if !ini.is_header("ObjectTable") {
                continue;
            }
            while ini.read_value() {
                let name = ini.name().to_string();
                let mut category = PetalCategory::None;
                if eq_ignore_case(&name, "room") {
                    category = PetalCategory::Room;
                } else if eq_ignore_case(&name, "cart") {
                    category = PetalCategory::EquipmentCart;
                } else if eq_ignore_case(&name, "prop") {
                    category = PetalCategory::Prop;
                } else {
                    Log::error(&format!(
                        "Invalid category '{name}' in petal database file {path}"
                    ));
                }

                if ini.is_empty(0) || ini.is_empty(1) {
                    Log::error(&format!(
                        "Invalid PetalDB entry {} in .ini file {path}, cannot find nickname and mesh",
                        ini.value()
                    ));
                }

                let nickname = ini.get_string(0);
                let mesh = ini.get_string(1);

                let mut count: i32 = 0;
                let mut index: i32 = 2;
                while count < Self::MAX_HARDPOINTS && !ini.is_empty(index as u32) {
                    hardpoints[count as usize] = ini.get_string(index as u32);
                    count += 1;
                    index += 1;
                }
                if category != PetalCategory::None {
                    self.add_record(category, Some(&nickname), mesh, &hardpoints, count);
                }
            }
        }
        ini.close();
    }
    pub fn get_category(name: Option<&str>) -> PetalCategory {
        let Some(name) = name.filter(|name| !name.is_empty()) else {
            return PetalCategory::None;
        };
        let names = Self::with_category_names(|names| names.borrow().clone());
        for category in 0..Self::CATEGORY_COUNT {
            if names[category as usize].as_deref() == Some(name) {
                return PetalCategory(category);
            }
        }
        Log::warning(&format!("Unknown Petal category name {name}"));
        PetalCategory::None
    }
    fn add_record(
        &self,
        category: PetalCategory,
        nickname: Option<&str>,
        name: String,
        hardpoints: &[String],
        count: i32,
    ) {
        let record = PetalInterfaceDatabasePetalRecord::new();
        record.id.set(NicknameId::create(nickname));
        *record.name.borrow_mut() = name;
        for hardpoint in hardpoints.iter().take(count.max(0) as usize) {
            record
                .hardpoints
                .borrow_mut()
                .push(UniqueCacheString::new_text(Some(hardpoint)));
        }
        self.records[category.0 as usize]
            .borrow_mut()
            .entry(record.id.get())
            .or_insert(record);
    }
    pub fn find_record(
        &self,
        category: PetalCategory,
        id: u32,
    ) -> Option<Rc<PetalInterfaceDatabasePetalRecord>> {
        self.records[category.0 as usize].borrow().get(&id).cloned()
    }
}

#[derive(Default)]
pub struct PetalInterfaceDatabasePetalRecord {
    pub this: Weak<Self>,
    pub id: Cell<u32>,
    pub name: RefCell<String>,
    pub hardpoints: RefCell<Vec<UniqueCacheString>>,
}

impl PetalInterfaceDatabasePetalRecord {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            id: Cell::new(Default::default()),
            name: RefCell::new("".to_string()),
            hardpoints: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}
