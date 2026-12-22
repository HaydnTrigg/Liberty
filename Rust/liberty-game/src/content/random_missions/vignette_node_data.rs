use crate::common::ReputationGroupId;
use crate::content::VectorSet;
use crate::content::VignetteZoneTypes;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::random_missions::VignetteCommLine;
use crate::content::random_missions::VignetteNode;
use crate::content::random_missions::VignetteObjectiveTexts;
use crate::content::random_missions::VignetteOfferText;
use crate::content::random_missions::VignetteRange;
use liberty_files::ini::IniReader;
use liberty_platform::eq_ignore_case;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct VignetteNodeData {
    pub this: Weak<Self>,
    pub weight: Cell<f32>,
    pub offer_texts: RefCell<Vec<Rc<VignetteOfferText>>>,
    pub objective_texts: Rc<VignetteObjectiveTexts>,
    pub failure_text: Rc<dyn EncounterText>,
    pub reward_text: Rc<dyn EncounterText>,
    pub difficulty: Cell<VignetteRange>,
    pub offer_groups: Rc<VectorSet<ReputationGroupId>>,
    pub hostile_groups: Rc<VectorSet<ReputationGroupId>>,
    pub comm_sequence: RefCell<Vec<Rc<VignetteCommLine>>>,
    pub zone_types: Cell<VignetteZoneTypes>,
}

impl VignetteNodeData {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            weight: Cell::new(0.0),
            offer_texts: RefCell::new(Vec::new()),
            objective_texts: VignetteObjectiveTexts::new(),
            failure_text: EncounterTextBase::new_rc(),
            reward_text: EncounterTextBase::new_rc(),
            difficulty: Cell::new(VignetteRange::new()),
            offer_groups: VectorSet::new(),
            hostile_groups: VectorSet::new(),
            comm_sequence: RefCell::new(Vec::new()),
            zone_types: Cell::new(VignetteZoneTypes::All),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn read_value(&self, ini: &mut IniReader) {
        if ini.is_value("weight") {
            self.weight.set(ini.get_float(0));
        } else if ini.is_value("offer_text") {
            let text = VignetteOfferText::new();
            self.offer_texts.borrow_mut().push(text.clone());
            text.read(ini);
        } else if ini.is_value("objective_text") {
            self.objective_texts.read(ini, 0);
        } else if ini.is_value("failure_text") {
            self.failure_text.read(ini, 0);
        } else if ini.is_value("reward_text") {
            self.reward_text.read(ini, 0);
        } else if ini.is_value("difficulty") {
            let mut difficulty = self.difficulty.get();
            difficulty.read(ini);
            self.difficulty.set(difficulty);
        } else if ini.is_value("offer_group") {
            VignetteNode::read_vignette_groups(ini, &self.offer_groups);
        } else if ini.is_value("hostile_group") {
            VignetteNode::read_vignette_groups(ini, &self.hostile_groups);
        } else if ini.is_value("comm_sequence") {
            let line = VignetteCommLine::new();
            self.comm_sequence.borrow_mut().push(line.clone());
            line.read(ini);
        } else if ini.is_value("allowable_zone_types") {
            let mut zone_types = VignetteZoneTypes::None;
            let mut value_index: u32 = 0;
            while !ini.is_empty(value_index) {
                let r#type = ini.get_string(value_index);
                if eq_ignore_case(&r#type, "open") {
                    zone_types |= VignetteZoneTypes::Open;
                } else if eq_ignore_case(&r#type, "field") {
                    zone_types |= VignetteZoneTypes::Field;
                } else if eq_ignore_case(&r#type, "exclusion") {
                    zone_types |= VignetteZoneTypes::Exclusion;
                }
                value_index += 1;
            }
            self.zone_types.set(zone_types);
        }
    }
}
