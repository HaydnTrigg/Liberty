use crate::flight::ClientGameObject;
use crate::flight::ClientObjectCast;
use crate::flight::ClientSolar;
use crate::flight::ObjectDatabase;
use crate::flight::ObjectKind;
use crate::screens::Player;
use liberty_engine::mathematics::Vector;
use liberty_game::common::BaseId;
use liberty_game::common::FormattedArgumentType;
use liberty_game::common::FormattedText;
use liberty_game::common::SystemId;
use liberty_game::server::ObjectiveState;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

pub struct MissionObjective {
    pub this: Weak<Self>,
    pub text: Rc<FormattedText>,
    pub state: Cell<ObjectiveState>,
}

impl MissionObjective {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            text: FormattedText::new(),
            state: Cell::new(ObjectiveState::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.text.delete();
    }
    pub fn get_object(&self) -> Option<Rc<dyn ClientGameObject>> {
        let mut next = self.text.arguments.borrow().clone();
        while let Some(format_value) = next {
            let value = format_value.number.get();
            match format_value.r#type.get() {
                FormattedArgumentType::Base => {
                    let solar = Player::get_base_solar(BaseId::new(value))?;
                    return Some(solar.require_client::<ClientSolar>());
                }
                FormattedArgumentType::ReputationInstance => {
                    return ObjectDatabase::find_by_reputation(value, ObjectKind::Any);
                }
                _ => {}
            }
            next = format_value.next.borrow().clone();
        }
        None
    }
    pub fn get_location(&self, position: &mut Vector, system: &mut SystemId) -> bool {
        if let Some(object) = self.get_object() {
            *system = Player::system();
            *position = object.get_position();
            return true;
        }

        let mut next = self.text.arguments.borrow().clone();
        while let Some(format_value) = next {
            if format_value.r#type.get() == FormattedArgumentType::NavigationMarker {
                let marker = format_value.required_marker();
                *system = marker.system.get();
                *position = marker.position.get();
                return true;
            }
            next = format_value.next.borrow().clone();
        }
        false
    }
}
