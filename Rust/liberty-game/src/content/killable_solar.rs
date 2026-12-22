use crate::GameRandom;
use crate::common::Archetype;
use crate::common::ArchetypeId;
use crate::common::ArchetypeNameValue;
use crate::common::IdString;
use crate::common::IniFields;
use crate::common::ReputationGroupId;
use crate::common::ZoneProperties;
use crate::content::ContentModule;
use crate::content::Difficulty;
use crate::content::SolarFormation;
use crate::content::SolarKind;
use crate::content::VectorSet;
use crate::server::GameApi;
use crate::server::Reputations;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static KILLABLE_SOLAR_SOLAR_FIELDS: Rc<IniFields<Rc<KillableSolar>>> = KillableSolar::initial_solar_fields();
    static KILLABLE_SOLAR_ZONE_TYPE_NAMES: RefCell<Vec<Rc<ArchetypeNameValue<ZoneProperties>>>> = RefCell::new(vec![
        ArchetypeNameValue::new_value(Some("rock"), ZoneProperties::Rock),
        ArchetypeNameValue::new_value(Some("debris"), ZoneProperties::Debris),
        ArchetypeNameValue::new_value(Some("ice"), ZoneProperties::Ice),
        ArchetypeNameValue::new_value(Some("lava"), ZoneProperties::Lava),
        ArchetypeNameValue::new_value(Some("crystal"), ZoneProperties::Crystal),
    ]);
}

pub struct KillableSolar {
    pub this: Weak<Self>,
    pub nickname: Cell<IdString>,
    pub kind: Cell<SolarKind>,
    pub description_index: Cell<i32>,
    pub all_factions: Cell<bool>,
    pub factions: Rc<VectorSet<ReputationGroupId>>,
    pub archetype: Cell<ArchetypeId>,
    pub loadout: Cell<u32>,
    pub min_hit_points: Cell<f32>,
    pub max_hit_points: Cell<f32>,
    pub min_difficulty: Cell<f32>,
    pub max_difficulty: Cell<f32>,
    pub zone_types: Cell<ZoneProperties>,
    pub pilot_choices: Cell<i32>,
}

impl KillableSolar {
    fn initial_solar_fields() -> Rc<IniFields<Rc<KillableSolar>>> {
        IniFields::<Rc<KillableSolar>>::new()
            .with("nickname", |solar, ini| {
                solar.nickname.set(IdString::from(ini.value().as_str()))
            })
            .with("solar_type", |solar, ini| {
                let mut kind = solar.kind.get();
                SolarFormation::with_solar_kinds(|kinds| {
                    Archetype::find_name(&kinds.borrow(), Some(&ini.value()), &mut kind)
                });
                solar.kind.set(kind);
            })
            .with("string_id", |solar, ini| {
                solar.description_index.set(ini.get_int(0))
            })
            .with("faction", |solar, ini| {
                let mut all_factions = solar.all_factions.get();
                Self::read_factions(ini, &mut all_factions, &solar.factions);
                solar.all_factions.set(all_factions);
            })
            .with("archetype", |solar, ini| {
                solar
                    .archetype
                    .set(ArchetypeId::from_nickname(Some(&ini.value())))
            })
            .with("loadout", |solar, ini| {
                let mut loadout = solar.loadout.get();
                GameApi::get_loadout_id(&mut loadout, Some(&ini.value()));
                solar.loadout.set(loadout);
            })
            .with("hitpoints", |solar, ini| {
                solar.min_hit_points.set(ini.get_int(0) as f32);
                if ini.is_empty(1) {
                    solar.max_hit_points.set(solar.min_hit_points.get());
                } else {
                    solar.max_hit_points.set(ini.get_int(1) as f32);
                }
            })
            .with("difficulty", |solar, ini| {
                solar.min_difficulty.set(ini.get_float(0));
                solar.max_difficulty.set(ini.get_float(1));
            })
            .with("only_allowed_in_zone_type", |solar, ini| {
                solar.zone_types.set(ZoneProperties::None);
                let mut value_index: u32 = 0;
                while !ini.is_empty(value_index) {
                    let mut zone_type = ZoneProperties::None;
                    Self::with_zone_type_names(|names| {
                        Archetype::find_name(
                            &names.borrow(),
                            Some(&ini.get_string(value_index)),
                            &mut zone_type,
                        )
                    });
                    solar.zone_types.set(solar.zone_types.get() | zone_type);
                    value_index += 1;
                }
            })
            .with("pilot_choices", |solar, ini| {
                solar.pilot_choices.set(ini.get_int(0))
            })
    }
    fn solar_fields() -> Rc<IniFields<Rc<KillableSolar>>> {
        KILLABLE_SOLAR_SOLAR_FIELDS.with(Clone::clone)
    }
    fn with_zone_type_names<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<ZoneProperties>>>>) -> R,
    ) -> R {
        KILLABLE_SOLAR_ZONE_TYPE_NAMES.with(f)
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            nickname: Cell::new(IdString::new()),
            kind: Cell::new(SolarKind::None),
            description_index: Cell::new(0),
            all_factions: Cell::new(false),
            factions: VectorSet::new(),
            archetype: Cell::new(ArchetypeId::default()),
            loadout: Cell::new(0),
            min_hit_points: Cell::new(0.0),
            max_hit_points: Cell::new(0.0),
            min_difficulty: Cell::new(-1.0),
            max_difficulty: Cell::new(-1.0),
            zone_types: Cell::new(ZoneProperties::default()),
            pilot_choices: Cell::new(1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_all(ini: &mut IniReader) {
        while ini.read_header() {
            if !ini.is_header("KillableSolar") {
                continue;
            }
            let solar = KillableSolar::new();
            let fields = Self::solar_fields();
            while ini.read_value() {
                fields.read(ini, &solar);
            }
            if !solar.nickname.get().is_empty()
                && solar.kind.get() != SolarKind::None
                && (solar.all_factions.get() || !solar.factions.base.borrow().is_empty())
                && solar.archetype.get() != ArchetypeId::none()
                && solar.loadout.get() != 0
                && solar.min_hit_points.get() > 0.0
                && solar.max_hit_points.get() >= solar.min_hit_points.get()
                && solar.min_difficulty.get() >= Difficulty::MINIMUM
                && solar.min_difficulty.get() <= solar.max_difficulty.get()
                && solar.max_difficulty.get() <= Difficulty::MAXIMUM
            {
                let mut hit_points = 0;
                GameApi::get_max_hit_points(solar.archetype.get(), &mut hit_points);
                if solar.max_hit_points.get() > hit_points as f32 {
                    solar.min_hit_points.set(hit_points as f32);
                    solar.max_hit_points.set(solar.min_hit_points.get());
                }
                ContentModule::current()
                    .killable_solars
                    .borrow_mut()
                    .entry(solar.nickname.get().get_id())
                    .or_insert(solar);
            }
        }
    }
    pub fn pick(
        faction: ReputationGroupId,
        kind: SolarKind,
        properties: ZoneProperties,
        difficulty: f32,
    ) -> Option<Rc<KillableSolar>> {
        let mut solars = Vec::new();
        for solar in ContentModule::current().killable_solars.borrow().values() {
            if (solar.all_factions.get() || solar.factions.base.borrow().contains(&faction))
                && solar.kind.get() == kind
                && solar.min_difficulty.get() <= difficulty
                && difficulty <= solar.max_difficulty.get()
                && (properties | solar.zone_types.get()) == properties
            {
                solars.push(solar.clone());
            }
        }
        if !solars.is_empty() {
            Some(solars[GameRandom::element_index(&solars) as usize].clone())
        } else {
            None
        }
    }
    pub fn census() -> BTreeMap<u32, Rc<KillableSolar>> {
        ContentModule::current().killable_solars.borrow().clone()
    }
    pub fn read_factions(
        ini: &mut IniReader,
        all_factions: &mut bool,
        factions: &Rc<VectorSet<ReputationGroupId>>,
    ) {
        if eq_ignore_case(&ini.value(), "all") {
            *all_factions = true;
            return;
        }
        *all_factions = false;
        let mut value_index: u32 = 0;
        while !ini.is_empty(value_index) {
            let mut group = ReputationGroupId::default();
            Reputations::get_reputation_group(&mut group, Some(&ini.get_string(value_index)));
            factions.add_unique(&group);
            value_index += 1;
        }
    }
}
