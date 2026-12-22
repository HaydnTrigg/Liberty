use crate::common::Archetype;
use crate::content::NameLimits;
use crate::content::encounters::EncounterCommEvent;
use crate::content::encounters::EncounterCommEventNames;
use crate::content::encounters::EncounterCommReceiver;
use crate::content::encounters::EncounterCommReceiverNames;
use liberty_files::ini::IniReader;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct VignetteCommLine {
    pub this: Weak<Self>,
    pub event: Cell<EncounterCommEvent>,
    pub audience: Cell<EncounterCommReceiver>,
    pub min_delay: Cell<f32>,
    pub max_delay: Cell<f32>,
    pub lines: RefCell<Vec<(EncounterCommReceiver, String)>>,
}

impl VignetteCommLine {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            event: Cell::new(EncounterCommEvent::default()),
            audience: Cell::new(EncounterCommReceiver::Base),
            min_delay: Cell::new(0.0),
            max_delay: Cell::new(0.0),
            lines: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read(&self, ini: &mut IniReader) {
        let mut event = self.event.get();
        EncounterCommEventNames::with_all(|all| {
            Archetype::find_name(&all.borrow(), Some(&ini.get_string(0)), &mut event)
        });
        self.event.set(event);
        let mut audience = self.audience.get();
        EncounterCommReceiverNames::with_all(|all| {
            Archetype::find_name(&all.borrow(), Some(&ini.get_string(1)), &mut audience)
        });
        self.audience.set(audience);
        self.min_delay.set(ini.get_float(3));
        self.max_delay.set(ini.get_float(4));
        if (event == EncounterCommEvent::GlobalSuccess
            || event == EncounterCommEvent::GlobalFailCombatRange
            || event == EncounterCommEvent::GlobalFailDestroyedCriticalLoot
            || event == EncounterCommEvent::GlobalFailOther)
            && self.max_delay.get() > 5.0
        {
            self.max_delay.set(5.0);
            let min_delay = self.min_delay.get();
            self.min_delay
                .set(if 5.0 < min_delay { 5.0 } else { min_delay });
        }
        let mut value_index: u32 = 5;
        while !ini.is_empty(value_index) {
            let mut receiver = EncounterCommReceiver::Base;
            let name = ini.get_string(value_index);
            value_index += 1;
            EncounterCommReceiverNames::with_all(|all| {
                Archetype::find_name(&all.borrow(), Some(&name), &mut receiver)
            });
            let text = ini.get_string(value_index);
            value_index += 1;
            let text = NameLimits::cut(Some(&text), NameLimits::LONG_NAME).unwrap_or_default();
            self.lines.borrow_mut().push((receiver, text));
        }
    }
}
