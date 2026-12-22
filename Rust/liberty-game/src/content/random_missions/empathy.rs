use crate::common::Archetype;
use crate::common::ArchetypeNameValue;
use crate::common::CensusScope;
use crate::common::CensusWriter;
use crate::common::ReputationGroupId;
use crate::content::ContentData;
use crate::content::ContentModule;
use crate::content::EmpathyEvent;
use crate::content::random_missions::EmpathyRate;
use crate::content::random_missions::FactionEmpathy;
use crate::server::Reputations;
use liberty_files::ini::IniReader;
use liberty_platform::ListSort;
use std::cell::RefCell;
use std::cmp::Ordering;
use std::rc::Rc;

thread_local! {
    static EMPATHY_EMPATHY_EVENTS: RefCell<Vec<Rc<ArchetypeNameValue<EmpathyEvent>>>> = RefCell::new(Empathy::initial_empathy_events());
}

pub struct Empathy;

impl Empathy {
    fn initial_empathy_events() -> Vec<Rc<ArchetypeNameValue<EmpathyEvent>>> {
        vec![
            ArchetypeNameValue::new_value(
                Some("object_destruction"),
                EmpathyEvent::ObjectDestruction,
            ),
            ArchetypeNameValue::new_value(Some("random_mission_success"), EmpathyEvent::Success),
            ArchetypeNameValue::new_value(Some("random_mission_failure"), EmpathyEvent::Failure),
            ArchetypeNameValue::new_value(Some("random_mission_abortion"), EmpathyEvent::Abortion),
        ]
    }
    fn with_empathy_events<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<ArchetypeNameValue<EmpathyEvent>>>>) -> R,
    ) -> R {
        EMPATHY_EMPATHY_EVENTS.with(f)
    }
    pub fn load(file: Option<&str>) {
        let mut ini = IniReader::new();
        if !ContentData::open_ini(file, &mut ini) {
            return;
        }
        while ini.read_header() {
            if !ini.is_header("RepChangeEffects") {
                continue;
            }
            let entry = FactionEmpathy::new();
            let mut group = ReputationGroupId::none();
            while ini.read_value() {
                if ini.is_value("empathy_rate") {
                    let rate = EmpathyRate::new();
                    let mut rate_group = rate.group.get();
                    Reputations::get_reputation_group(&mut rate_group, Some(&ini.get_string(0)));
                    rate.group.set(rate_group);
                    rate.rate.set(ini.get_float(1));
                    entry.rates.borrow_mut().push(rate);
                } else if ini.is_value("group") {
                    Reputations::get_reputation_group(&mut group, Some(&ini.value()));
                } else if ini.is_value("event") {
                    let mut event = EmpathyEvent::default();
                    if Self::with_empathy_events(|events| {
                        Archetype::find_name(&events.borrow(), Some(&ini.get_string(0)), &mut event)
                    }) {
                        entry.events.borrow_mut()[event as usize] = ini.get_float(1);
                    }
                }
            }
            ListSort::sort_as_visual_cpp(&mut entry.rates.borrow_mut(), |left, right| {
                left.has_lower_rate_than(right)
            });
            ContentModule::current()
                .empathy
                .borrow_mut()
                .entry(group)
                .or_insert(entry);
        }
    }
    pub fn clear() {
        ContentModule::current().empathy.borrow_mut().clear();
    }
    pub fn apply_bribe(reputation: i32, amount: f32, group: ReputationGroupId, empathy: bool) {
        if amount == 0.0 || group == ReputationGroupId::none() {
            return;
        }
        let mut current: f32 = 0.0;
        Reputations::get_reputation_group_feelings(reputation, group, &mut current);
        Reputations::set_reputation(reputation, group, Self::clamp_reputation(current + amount));
        if !empathy {
            return;
        }
        let entry = ContentModule::current()
            .empathy
            .borrow()
            .get(&group)
            .cloned();
        let Some(entry) = entry else {
            return;
        };
        let rates = entry.rates.borrow().clone();
        for rate in rates {
            Reputations::get_reputation_group_feelings(reputation, rate.group.get(), &mut current);
            Reputations::set_reputation(
                reputation,
                rate.group.get(),
                Self::clamp_reputation(amount * rate.rate.get() + current),
            );
        }
    }
    pub fn get_resentful_groups(
        group: ReputationGroupId,
        names: &mut [ReputationGroupId],
        count: u32,
    ) {
        let entry = ContentModule::current()
            .empathy
            .borrow()
            .get(&group)
            .cloned();
        let Some(entry) = entry else {
            return;
        };
        let rates = entry.rates.borrow();
        let mut rate = 0usize;
        for event_index in 0..count {
            if rate == rates.len()
                || rates[rate]
                    .rate
                    .get()
                    .partial_cmp(&0.0)
                    .is_none_or(Ordering::is_ge)
            {
                names[event_index as usize] = ReputationGroupId::none();
            } else {
                names[event_index as usize] = rates[rate].group.get();
                rate += 1;
            }
        }
    }
    pub fn get_bribe_reputation(reputation: i32, group: ReputationGroupId, target: f32) -> f32 {
        let mut current: f32 = 0.0;
        Reputations::get_reputation_group_feelings(reputation, group, &mut current);
        target - current
    }
    pub fn get_for_event(group: ReputationGroupId, event: EmpathyEvent) -> f32 {
        match ContentModule::current().empathy.borrow().get(&group) {
            Some(entry) => entry.events.borrow()[event as usize],
            None => 0.0,
        }
    }
    pub fn census(census: &Rc<CensusWriter>) {
        let empathy = ContentModule::current().empathy.borrow().clone();
        for (group, entry) in empathy.iter() {
            let _scope =
                CensusScope::new(census.clone(), &format!("empathy 0x{:08x}", group.value));
            for event_index in 0..4 {
                let key = format!("event[{}]", event_index);
                census.real(Some(&key), entry.events.borrow()[event_index]);
            }
            let _rates = CensusScope::new(census.clone(), "rate");
            let rates = entry.rates.borrow();
            census.integer(Some("count"), rates.len() as i64);
            for (rate_index, rate) in rates.iter().enumerate() {
                let _element =
                    CensusScope::new(census.clone(), &format!("[{}]", rate_index as u32));
                census.hex(Some("group"), rate.group.get().value);
                census.real(Some("rate"), rate.rate.get());
            }
        }
        let _empathy_scope = CensusScope::new(census.clone(), "empathy");
        census.integer(Some("count"), empathy.len() as i64);
    }
    pub fn clamp_reputation(reputation: f32) -> f32 {
        const HIGH: f64 = 1.0 - 0.1;
        const LOW: f64 = -1.0 + 0.1;
        let value = if HIGH < reputation as f64 {
            HIGH
        } else {
            reputation as f64
        };
        (if value > LOW { value } else { LOW }) as f32
    }
}
