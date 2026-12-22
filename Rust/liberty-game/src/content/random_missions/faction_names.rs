use crate::GameRandom;
use crate::common::FormattedStringIds;
use crate::common::Gender;
use crate::common::ReputationGroupId;
use crate::common::StringId;
use crate::content::ContentModule;
use crate::content::CountedSet;
use crate::content::random_missions::NameRange;
use crate::server::GameApi;
use crate::server::Reputations;
use crate::server::messages::TimerExpiredMessage;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::VecDeque;
use std::rc::Rc;
use std::rc::Weak;

pub struct FactionNames {
    pub this: Weak<Self>,
    pub group: Cell<ReputationGroupId>,
    pub female_names: Rc<NameRange>,
    pub male_names: Rc<NameRange>,
    pub last_names: Rc<NameRange>,
    pub formation_designations: Rc<NameRange>,
    pub large_ship_names: Rc<NameRange>,
    pub large_ship_designation: Cell<StringId>,
    pub short_name: Cell<StringId>,
    pub rank_designations: RefCell<Vec<StringId>>,
    pub texts: RefCell<Vec<StringId>>,
    pub first_middle_rank: Cell<i32>,
    pub first_high_rank: Cell<i32>,
    pub large_ships_used: Rc<CountedSet<StringId>>,
    pub names_used: Rc<CountedSet<(StringId, StringId)>>,
    pub formations_used: Rc<CountedSet<(StringId, u32)>>,
    pub names_released: RefCell<VecDeque<(StringId, StringId)>>,
    pub large_ships_released: RefCell<VecDeque<StringId>>,
    pub formations_released: RefCell<VecDeque<(StringId, i32)>>,
}

impl FactionNames {
    pub const NAME_TIMER: u32 = 2;
    pub const LARGE_SHIP_TIMER: u32 = 3;
    pub const FORMATION_TIMER: u32 = 4;
    pub const RELEASE_DELAY: f32 = 30.0;
    pub const FORMATION_NUMBERS: i32 = 20;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            group: Cell::new(ReputationGroupId::default()),
            female_names: NameRange::new(),
            male_names: NameRange::new(),
            last_names: NameRange::new(),
            formation_designations: NameRange::new(),
            large_ship_names: NameRange::new(),
            large_ship_designation: Cell::new(StringId::default()),
            short_name: Cell::new(StringId::default()),
            rank_designations: RefCell::new(vec![StringId::default(); 3]),
            texts: RefCell::new(vec![StringId::default(); 8]),
            first_middle_rank: Cell::new(0),
            first_high_rank: Cell::new(0),
            large_ships_used: CountedSet::new(),
            names_used: CountedSet::new(),
            formations_used: CountedSet::new(),
            names_released: RefCell::new(VecDeque::new()),
            large_ships_released: RefCell::new(VecDeque::new()),
            formations_released: RefCell::new(VecDeque::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(&self, ini: &mut IniReader) -> bool {
        let add_range = |ini: &IniReader, range: &Rc<NameRange>| {
            let first = StringId(ini.get_int(0) as u32);
            let last = if ini.is_empty(1) {
                first
            } else {
                StringId(ini.get_int(1) as u32)
            };
            range.add(first, last);
        };
        if ini.is_value("affiliation") {
            let mut group = self.group.get();
            Reputations::get_reputation_group(&mut group, Some(&ini.value()));
            self.group.set(group);
            let mut short_name = self.short_name.get();
            Reputations::get_short_group_name(group, &mut short_name);
            self.short_name.set(short_name);
        } else if ini.is_value("firstname") {
        } else if ini.is_value("firstname_male") {
            add_range(ini, &self.male_names);
            return true;
        } else if ini.is_value("firstname_female") {
            add_range(ini, &self.female_names);
            return true;
        } else if ini.is_value("lastname") {
            add_range(ini, &self.last_names);
            return true;
        } else if ini.is_value("formation_desig") {
            add_range(ini, &self.formation_designations);
            return true;
        } else if ini.is_value("large_ship_names") {
            add_range(ini, &self.large_ship_names);
            return true;
        } else if ini.is_value("large_ship_desig") {
            self.large_ship_designation
                .set(StringId(ini.get_int(0) as u32));
        } else if ini.is_value("rank_desig") {
            for value_index in 0..3 {
                self.rank_designations.borrow_mut()[value_index] =
                    StringId(ini.get_int(value_index as u32) as u32);
            }
            self.first_middle_rank.set(ini.get_int(3));
            self.first_high_rank.set(ini.get_int(4));
        }
        false
    }
    pub fn get_short_name(&self) -> StringId {
        self.short_name.get()
    }
    pub fn get_text(&self, index: i32) -> StringId {
        self.texts.borrow()[index as usize]
    }
    pub fn get_rank_designation(&self, rank: i32) -> StringId {
        let designations = self.rank_designations.borrow();
        if rank < self.first_middle_rank.get() {
            return designations[0];
        }
        if rank < self.first_high_rank.get() {
            return designations[1];
        }
        designations[2]
    }
    pub fn pick_name(&self, gender: Gender, r#use: bool) -> (StringId, StringId) {
        self.pick_names(true, gender, r#use)
    }
    pub fn pick_last_name(&self, gender: Gender, r#use: bool) -> StringId {
        self.pick_names(false, gender, r#use).1
    }
    fn pick_names(&self, with_first: bool, gender: Gender, r#use: bool) -> (StringId, StringId) {
        let firsts = if gender == Gender::Male {
            &self.male_names
        } else {
            &self.female_names
        };
        let first_count = firsts.count.get();
        let last_count = self.last_names.count.get();
        let pairs = first_count.wrapping_mul(last_count) as u32;
        let mut first_name = StringId::None;
        let mut last_name = StringId::None;
        if (self.names_used.count() as u32) < pairs {
            if with_first {
                let start = GameRandom::index(first_count);
                for first_index in 0..first_count {
                    first_name = firsts.get((start.wrapping_add(first_index) % first_count) as u32);
                    let candidate = first_name;
                    if Self::search_free(last_count, &mut |index| {
                        last_name = self.last_names.get(index as u32);
                        !self.names_used.contains(&(candidate, last_name))
                    }) {
                        break;
                    }
                }
            } else {
                first_name = FormattedStringIds::IDS_SPACE;
                let candidate = first_name;
                Self::search_free(last_count, &mut |index| {
                    last_name = self.last_names.get(index as u32);
                    !self.names_used.contains(&(candidate, last_name))
                });
            }
        } else {
            first_name = if with_first {
                firsts.get(GameRandom::index(first_count) as u32)
            } else {
                FormattedStringIds::IDS_SPACE
            };
            last_name = self.last_names.get(GameRandom::index(last_count) as u32);
        }
        if r#use {
            self.names_used.r#use(&(first_name, last_name));
        }
        (first_name, last_name)
    }
    pub fn pick_formation(&self, designation: &mut StringId, number: &mut i32, r#use: bool) {
        let count = self.formation_designations.count.get();
        let pairs = Self::FORMATION_NUMBERS.wrapping_mul(count) as u32;
        if (self.formations_used.count() as u32) < pairs {
            let mut candidate_designation = *designation;
            let mut candidate_number = *number;
            let start = GameRandom::index(count);
            let mut designation_index = 0;
            while designation_index < count {
                candidate_designation = self
                    .formation_designations
                    .get((start.wrapping_add(designation_index) % count) as u32);
                let checked = candidate_designation;
                if Self::search_free(Self::FORMATION_NUMBERS, &mut |index| {
                    candidate_number = index;
                    !self
                        .formations_used
                        .contains(&(checked, candidate_number as u32))
                }) {
                    break;
                }
                designation_index += 1;
            }
            *designation = candidate_designation;
            *number = candidate_number;
            if r#use {
                self.formations_used.r#use(&(*designation, *number as u32));
            }
            return;
        }
        *designation = self
            .formation_designations
            .get(GameRandom::index(count) as u32);
        *number = GameRandom::index(Self::FORMATION_NUMBERS);
        if r#use {
            self.use_formation(*designation, *number);
        }
    }
    pub fn pick_large_ship_name(&self, name: &mut StringId, r#use: bool) {
        let count = self.large_ship_names.count.get();
        if (self.large_ships_used.count() as u32) < count as u32 {
            let mut name_index = GameRandom::index(count);
            let mut pick;
            loop {
                pick = self.large_ship_names.get((name_index % count) as u32);
                name_index = name_index.wrapping_add(1);
                if !self.large_ships_used.contains(&pick) {
                    break;
                }
            }
            if r#use {
                self.large_ships_used.r#use(&pick);
            }
            *name = pick;
            return;
        }
        let random_name = self.large_ship_names.get(GameRandom::index(count) as u32);
        if r#use {
            self.large_ships_used.r#use(&random_name);
        }
        *name = random_name;
    }
    pub fn use_formation(&self, designation: StringId, number: i32) {
        self.formations_used.r#use(&(designation, number as u32));
    }
    pub fn release_name(&self, first: StringId, last: StringId, now: bool) {
        if now {
            self.names_used.release(&(first, last));
        } else {
            self.names_released.borrow_mut().push_back((first, last));
            Self::start_release_timer(Self::NAME_TIMER, self.group.get());
        }
    }
    pub fn release_large_ship_name(&self, name: StringId, now: bool) {
        if now {
            self.large_ships_used.release(&name);
        } else {
            self.large_ships_released.borrow_mut().push_back(name);
            Self::start_release_timer(Self::LARGE_SHIP_TIMER, self.group.get());
        }
    }
    pub fn release_formation(&self, designation: StringId, number: i32, now: bool) {
        if now {
            self.formations_used.release(&(designation, number as u32));
        } else {
            self.formations_released
                .borrow_mut()
                .push_back((designation, number));
            Self::start_release_timer(Self::FORMATION_TIMER, self.group.get());
        }
    }
    pub fn release_names(timer: &Rc<TimerExpiredMessage>) {
        if timer.id.get() == Self::NAME_TIMER {
            let names = Self::require(timer.group.get());
            let (first, last) = *names.names_released.borrow().front().expect("Queue empty.");
            names.release_name(first, last, true);
            names.names_released.borrow_mut().pop_front();
        } else if timer.id.get() == Self::LARGE_SHIP_TIMER {
            let names = Self::require(timer.group.get());
            let name = *names
                .large_ships_released
                .borrow()
                .front()
                .expect("Queue empty.");
            names.release_large_ship_name(name, true);
            names.large_ships_released.borrow_mut().pop_front();
        } else if timer.id.get() == Self::FORMATION_TIMER {
            let names = Self::require(timer.group.get());
            let (designation, number) = *names
                .formations_released
                .borrow()
                .front()
                .expect("Queue empty.");
            names.release_formation(designation, number, true);
            names.formations_released.borrow_mut().pop_front();
        }
    }
    pub fn search_free(count: i32, is_free: &mut dyn FnMut(i32) -> bool) -> bool {
        let start = GameRandom::index(count);
        for tried in 0..count {
            if is_free(start.wrapping_add(tried) % count) {
                return true;
            }
        }
        false
    }
    pub fn start_release_timer(timer_id: u32, group: ReputationGroupId) {
        let timer = TimerExpiredMessage::new();
        timer.id.set(timer_id);
        timer.group.set(group);
        GameApi::set_timer(
            ContentModule::current().space_support_id.get(),
            &timer,
            Self::RELEASE_DELAY,
        );
    }
    pub fn find(group: ReputationGroupId) -> Option<Rc<FactionNames>> {
        ContentModule::current()
            .faction_names
            .borrow()
            .get(&group)
            .cloned()
    }
    pub fn require(group: ReputationGroupId) -> Rc<FactionNames> {
        Self::find(group).unwrap_or_else(|| panic!("The faction {} has no names.", group))
    }
}
