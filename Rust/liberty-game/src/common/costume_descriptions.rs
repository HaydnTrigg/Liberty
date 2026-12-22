use crate::common::AccessoryDescription;
use crate::common::Bodypart;
use crate::common::Costume;
use crate::common::CostumeDescription;
use crate::common::CostumePart;
use crate::common::DetailSwitchTable;
use crate::common::Gender;
use crate::common::NicknameId;
use liberty_files::ini::IniReader;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static COSTUME_DESCRIPTIONS_DESCRIPTIONS: RefCell<Option<Rc<CostumeDescriptions>>> = RefCell::new(Default::default());
    static COSTUME_DESCRIPTIONS_PART_TYPE_NAMES: RefCell<Vec<Option<String>>> = RefCell::new(["Body", "Head", "LeftHand", "RightHand"].iter().map(|name| Some(name.to_string())).collect());
}

#[derive(Default)]
pub struct CostumeDescriptions {
    pub this: Weak<Self>,
    pub animations: RefCell<Vec<String>>,
    pub preloads: RefCell<Vec<String>>,
    pub switch_tables: RefCell<Vec<Rc<DetailSwitchTable>>>,
    pub bodyparts: RefCell<Vec<BTreeMap<u32, Rc<Bodypart>>>>,
    pub accessories: RefCell<BTreeMap<u32, Rc<AccessoryDescription>>>,
    pub costumes: RefCell<BTreeMap<u32, Rc<CostumeDescription>>>,
}

impl CostumeDescriptions {
    pub fn with_descriptions<R>(
        f: impl FnOnce(&RefCell<Option<Rc<CostumeDescriptions>>>) -> R,
    ) -> R {
        COSTUME_DESCRIPTIONS_DESCRIPTIONS.with(f)
    }
    pub fn with_part_type_names<R>(f: impl FnOnce(&RefCell<Vec<Option<String>>>) -> R) -> R {
        COSTUME_DESCRIPTIONS_PART_TYPE_NAMES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            animations: RefCell::new(Vec::new()),
            preloads: RefCell::new(Vec::new()),
            switch_tables: RefCell::new(Vec::new()),
            bodyparts: RefCell::new(vec![
                BTreeMap::new(),
                BTreeMap::new(),
                BTreeMap::new(),
                BTreeMap::new(),
            ]),
            accessories: RefCell::new(BTreeMap::new()),
            costumes: RefCell::new(BTreeMap::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find_costume_id(&self, name: Option<&str>) -> u32 {
        let mut id = 0;
        if let Some(found) = self.find_costume_name(name) {
            id = found.id.get();
        }
        id
    }
    pub fn get_part_mesh(&self, r#type: CostumePart, id: u32) -> Option<String> {
        let mut mesh = None;
        if let Some(found) = self.find_bodypart(r#type, id) {
            mesh = found.get_mesh();
        }
        mesh
    }
    pub fn destruct(&self) {}
    pub fn delete(&self) {
        self.destruct()
    }
    pub fn find_bodypart(&self, r#type: CostumePart, id: u32) -> Option<Rc<Bodypart>> {
        self.bodyparts.borrow()[r#type as usize].get(&id).cloned()
    }
    pub fn find_bodypart_name(
        &self,
        r#type: CostumePart,
        name: Option<&str>,
    ) -> Option<Rc<Bodypart>> {
        self.find_bodypart(r#type, CostumeDescriptions::name_to_id(name))
    }
    pub fn find_accessory(&self, id: u32) -> Option<Rc<AccessoryDescription>> {
        self.accessories.borrow().get(&id).cloned()
    }
    pub fn find_accessory_name(&self, name: Option<&str>) -> Option<Rc<AccessoryDescription>> {
        self.find_accessory(CostumeDescriptions::name_to_id(name))
    }
    pub fn find_costume(&self, id: u32) -> Option<Rc<CostumeDescription>> {
        self.costumes.borrow().get(&id).cloned()
    }
    pub fn find_costume_name(&self, name: Option<&str>) -> Option<Rc<CostumeDescription>> {
        self.find_costume(CostumeDescriptions::name_to_id(name))
    }
    pub fn get_costume(&self, name: Option<&str>, result: &mut Costume) {
        self.get_costume_id(CostumeDescriptions::name_to_id(name) as i32, result);
    }
    pub fn get_costume_id(&self, id: i32, result: &mut Costume) {
        let Some(found) = self.find_costume(id as u32) else {
            Log::error(&format!("Costume id {id:x} does not exist"));
            *result = Costume::new();
            return;
        };

        result.head = found.head().map_or(0, |part| part.get_name_crc());
        result.body = found.body().map_or(0, |part| part.get_name_crc());
        result.left_hand = found.left_hand().map_or(0, |part| part.get_name_crc());
        result.right_hand = found.right_hand().map_or(0, |part| part.get_name_crc());
        let accessories: Vec<u32> = (0..found.accessory_count.get())
            .map(|accessory_index| found.accessory(accessory_index).get_name_crc())
            .collect();
        result.set_accessories(&accessories);
    }
    pub fn get_costume_gender(&self, costume: &Costume) -> Gender {
        let mut gender = Gender::None;
        let parts = [
            costume.body,
            costume.head,
            costume.left_hand,
            costume.right_hand,
        ];
        for r#type in [
            CostumePart::Body,
            CostumePart::Head,
            CostumePart::LeftHand,
            CostumePart::RightHand,
        ] {
            if parts[r#type as usize] == 0 {
                continue;
            }
            let Some(part) = self.find_bodypart(r#type, parts[r#type as usize]) else {
                continue;
            };
            if !CostumeDescriptions::adjust_gender(&mut gender, part.gender.get()) {
                Log::error(&format!(
                    "Costume body/head/lhand/rhand values {}/{}/{}/{} have inconsistent gender",
                    costume.body, costume.head, costume.left_hand, costume.right_hand
                ));
            }
        }
        gender
    }
    fn load_bodypart(
        &self,
        r#type: CostumePart,
        gender: Gender,
        table: Option<&Rc<DetailSwitchTable>>,
        ini: &mut IniReader,
    ) {
        let mut nickname = String::new();
        let mut mesh = String::new();
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = ini.value();
            } else if ini.is_value("mesh") {
                mesh = ini.value();
            } else if ini.is_value("multilevel") {
                Log::warning("multilevel is obsolete");
            }
        }

        if nickname.is_empty() || mesh.is_empty() {
            return;
        }

        let part = Bodypart::new();
        part.initialize(Some(&nickname), mesh, gender, table.cloned());
        self.bodyparts.borrow_mut()[r#type as usize]
            .entry(part.id.get())
            .or_insert(part);
    }
    fn load_accessory(&self, ini: &mut IniReader) {
        let mut nickname = String::new();
        let mut mesh = String::new();
        let mut hardpoint = String::new();
        let mut body_hardpoint = String::new();
        let mut materials: Vec<String> = Vec::new();
        while ini.read_value() {
            if ini.is_value("nickname") {
                nickname = ini.value();
            } else if ini.is_value("mesh") {
                mesh = ini.value();
            } else if ini.is_value("hardpoint") {
                hardpoint = ini.value();
            } else if ini.is_value("body_hardpoint") {
                body_hardpoint = ini.value();
            } else if ini.is_value("material_library") {
                materials.push(ini.value());
            }
        }

        let item = AccessoryDescription::new();
        item.initialize(Some(&nickname), mesh, hardpoint, body_hardpoint, &materials);
        self.accessories
            .borrow_mut()
            .entry(item.id.get())
            .or_insert(item);
    }
    pub fn load_bodyparts(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            Log::error(&format!("Cannot open bodyparts ini file: {file}"));
            return;
        }

        let mut table: Option<Rc<DetailSwitchTable>> = None;
        let mut gender = Gender::None;
        while ini.read_header() {
            if ini.is_header("Skeleton") {
                gender = Gender::None;
                while ini.read_value() {
                    if ini.is_value("nomotion") {
                        Log::warning("nomotion is obsolete");
                    } else if ini.is_value("sex") {
                        let sex = ini.value();
                        if eq_ignore_case(&sex, "none") {
                            gender = Gender::None;
                        } else if eq_ignore_case(&sex, "male") {
                            gender = Gender::Male;
                        } else if eq_ignore_case(&sex, "female") {
                            gender = Gender::Female;
                        }
                    }
                }
            } else if ini.is_header("Animations") {
                while ini.read_value() {
                    if ini.is_value("anim") {
                        CostumeDescriptions::add_name(
                            &mut self.animations.borrow_mut(),
                            &ini.value(),
                        );
                    } else if ini.is_value("preload") {
                        CostumeDescriptions::add_name(
                            &mut self.preloads.borrow_mut(),
                            &ini.value(),
                        );
                    }
                }
            } else if ini.is_header("PetalAnimations") {
            } else if ini.is_header("DetailSwitchTable") {
                let switch_table = DetailSwitchTable::new();
                switch_table.read_from_ini(&mut ini);
                self.switch_tables.borrow_mut().push(switch_table.clone());
                table = Some(switch_table);
            } else if ini.is_header("Accessory") {
                self.load_accessory(&mut ini);
            } else {
                let header = ini.header().to_string();
                match CostumeDescriptions::try_get_part(Some(&header)) {
                    Some(r#type) => self.load_bodypart(r#type, gender, table.as_ref(), &mut ini),
                    None => Log::error(&format!("Unknown header {header} in bodyparts.ini")),
                }
            }
        }
        ini.close();
    }
    pub fn load_costumes(&self, file: &str) {
        let mut ini = IniReader::new();
        if !ini.open(file) {
            Log::error(&format!("Cannot open costume ini file: {file}"));
            return;
        }

        while ini.read_header() {
            if !ini.is_header("Costume") {
                Log::warning(&format!("Unknown header {} in costumes.ini", ini.header()));
                continue;
            }

            let description = CostumeDescription::new();
            let mut nickname = String::new();
            while ini.read_value() {
                if ini.is_value("nickname") {
                    let name = ini.value();
                    description
                        .id
                        .set(CostumeDescriptions::name_to_id(Some(&name)));
                    nickname = name;
                } else if ini.is_value("accessory") {
                    let name = ini.value();
                    match self.find_accessory_name(Some(&name)) {
                        None => Log::warning(&format!(
                            "Cannot find accessory {name} for costume {nickname}"
                        )),
                        Some(_)
                            if description.accessory_count.get() >= Costume::MAX_ACCESSORIES =>
                        {
                            Log::warning(&format!(
                                "Too many accessories for costume {nickname}, {name} ignored"
                            ));
                        }
                        Some(found) => {
                            let count = description.accessory_count.get();
                            description.accessory_count.set(count + 1);
                            description.accessories.borrow_mut()[count as usize] = Some(found);
                        }
                    }
                } else {
                    let type_name = ini.name().to_string();
                    let Some(r#type) = CostumeDescriptions::try_get_part(Some(&type_name)) else {
                        Log::warning(&format!(
                            "Invalid part type {type_name} for costume {nickname}"
                        ));
                        continue;
                    };

                    let name = ini.value();
                    match self.find_bodypart_name(r#type, Some(&name)) {
                        Some(found) => description.set_part(r#type, &found),
                        None => Log::warning(&format!(
                            "Cannot find bodypart {name} (type {type_name}) for costume {nickname}"
                        )),
                    }
                }
            }
            let id = description.id.get();
            self.costumes.borrow_mut().entry(id).or_insert(description);
        }
        ini.close();
    }
    pub fn adjust_gender(gender: &mut Gender, part_gender: Gender) -> bool {
        if part_gender == Gender::None {
            return true;
        }
        if *gender == Gender::None {
            *gender = part_gender;
            return true;
        }
        *gender == part_gender
    }
    pub fn load_bodypart_file(file_name: &str) {
        CostumeDescriptions::ensure_descriptions().load_bodyparts(file_name);
    }
    fn ensure_descriptions() -> Rc<CostumeDescriptions> {
        CostumeDescriptions::with_descriptions(|descriptions| {
            descriptions
                .borrow_mut()
                .get_or_insert_with(CostumeDescriptions::new)
                .clone()
        })
    }
    pub fn load_costume_file(file_name: &str) {
        CostumeDescriptions::ensure_descriptions().load_costumes(file_name);
    }
    pub fn free() {
        let descriptions =
            CostumeDescriptions::with_descriptions(|descriptions| descriptions.borrow_mut().take());
        if let Some(descriptions) = descriptions {
            descriptions.delete();
        }
    }
    pub fn get() -> Option<Rc<CostumeDescriptions>> {
        CostumeDescriptions::with_descriptions(|descriptions| descriptions.borrow().clone())
    }
    pub fn required() -> Rc<CostumeDescriptions> {
        CostumeDescriptions::get().unwrap_or_else(|| panic!("No costume descriptions were read."))
    }
    pub fn name_to_id(name: Option<&str>) -> u32 {
        let id = Numbers::parse_int(name.unwrap_or("")) as u32;
        if id != 0 {
            return id;
        }
        NicknameId::create(name)
    }
    pub fn try_get_part(name: Option<&str>) -> Option<CostumePart> {
        let names = CostumeDescriptions::with_part_type_names(|names| names.borrow().clone());
        for r#type in [
            CostumePart::Body,
            CostumePart::Head,
            CostumePart::LeftHand,
            CostumePart::RightHand,
        ] {
            let equal = match (names[r#type as usize].as_deref(), name) {
                (Some(known), Some(name)) => eq_ignore_case(known, name),
                (None, None) => true,
                _ => false,
            };
            if equal {
                return Some(r#type);
            }
        }
        None
    }
    pub fn add_name(names: &mut Vec<String>, name: &str) {
        for known in names.iter() {
            if eq_ignore_case(name, known) {
                return;
            }
        }
        names.push(name.to_string());
    }
}
