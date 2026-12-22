use crate::common::FormattedText;
use crate::common::ObjectId;
use crate::common::StringId;
use crate::common::SystemId;
use crate::content::encounters::EncounterObjectList;
use crate::content::encounters::EncounterObjectState;
use crate::content::encounters::EncounterObjective;
use crate::content::encounters::EncounterObjectiveBase;
use crate::content::encounters::EncounterObjectiveBaseBase;
use crate::content::encounters::EncounterObjectiveClass;
use crate::content::encounters::EncounterObjectiveFields;
use crate::content::encounters::EncounterText;
use crate::content::encounters::EncounterTextBase;
use crate::content::encounters::IEncounterTextParameters;
use crate::content::players::ContentPlayer;
use crate::server::players::Player;
use liberty_engine::mathematics::Vector;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct EncounterObjectsObjective {
    pub this: Weak<Self>,
    pub base: EncounterObjectiveFields,
    pub marked_object_ids: RefCell<Vec<ObjectId>>,
    pub players: RefCell<Vec<Rc<ContentPlayer>>>,
}

impl EncounterObjectsObjective {
    pub fn new(text: &Rc<dyn EncounterText>) -> Rc<Self> {
        let base = EncounterObjectiveFields::new();
        let other = text.encounter_text_base();
        let own = &base.base.base;
        own.string_id.set(other.string_id.get());
        let parameters = other.parameters.borrow().clone();
        own.parameters.borrow_mut().clear();
        own.parameters.borrow_mut().extend(parameters);
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            marked_object_ids: RefCell::new(Vec::new()),
            players: RefCell::new(Vec::new()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set_objects(
        &self,
        objects: &Rc<EncounterObjectList>,
        players: &mut [Rc<ContentPlayer>],
        system: SystemId,
        position: Vector,
    ) {
        let mut alive = Vec::new();
        for encounter_object in objects.base.borrow().iter() {
            let base = encounter_object.encounter_object_base();
            if base.is_target.get() && base.state.get() == EncounterObjectState::Alive {
                alive.push(encounter_object.get_object());
            }
        }
        self.set_object_ids(&mut alive, players.to_owned(), system, position);
    }
    pub fn set_object_ids(
        &self,
        ids: &mut [ObjectId],
        players: Vec<Rc<ContentPlayer>>,
        system: SystemId,
        position: Vector,
    ) {
        let marker = &self.base.marker;
        marker.system.set(system);
        marker.position.set(position);
        marker.ids_name.set(StringId::None);
        *self.players.borrow_mut() = players.clone();
        self.encounter_text_base().text.clear();
        let marked = self.marked_object_ids.borrow().clone();
        for id in marked {
            for player in players.iter() {
                Player::mark_object(player.client, id, false);
            }
        }
        *self.marked_object_ids.borrow_mut() = ids.to_owned();
        for id in ids.iter() {
            for player in players.iter() {
                Player::mark_object(player.client, *id, true);
            }
        }
    }
}

impl EncounterText for EncounterObjectsObjective {
    fn encounter_text_base(&self) -> &EncounterTextBase {
        &self.base.base.base
    }
    fn encounter_text_rc(&self) -> Rc<dyn EncounterText> {
        self.rc()
    }
    fn destruct(&self) {
        let marked = self.marked_object_ids.borrow().clone();
        let players = self.players.borrow().clone();
        for id in marked {
            for player in players.iter() {
                Player::mark_object(player.client, id, false);
            }
        }
        crate::content::encounters::encounter_text_destruct(self);
    }
    fn get_text(&self, text_parameters: &Rc<dyn IEncounterTextParameters>) -> Rc<FormattedText> {
        self.get_text_own(text_parameters)
    }
}

impl EncounterObjectiveBase for EncounterObjectsObjective {
    fn encounter_objective_base_base(&self) -> &EncounterObjectiveBaseBase {
        &self.base.base
    }
    fn encounter_objective_base_rc(&self) -> Rc<dyn EncounterObjectiveBase> {
        self.rc()
    }
}

impl EncounterObjective for EncounterObjectsObjective {
    fn encounter_objective_base(&self) -> &EncounterObjectiveFields {
        &self.base
    }
    fn encounter_objective_rc(&self) -> Rc<dyn EncounterObjective> {
        self.rc()
    }
    fn get_kind(&self) -> EncounterObjectiveClass {
        EncounterObjectiveClass::Objects
    }
}
