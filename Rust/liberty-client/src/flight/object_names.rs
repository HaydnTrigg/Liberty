use crate::common::WString;
use liberty_game::common::GameObject;
use liberty_game::common::Ship;
use liberty_game::common::SimpleObject;
use liberty_game::common::StringId;
use std::rc::Rc;

pub struct ObjectNames;

impl ObjectNames {
    pub fn get_name_resource_id(simple: Option<&Rc<dyn SimpleObject>>) -> StringId {
        let Some(simple) = simple else {
            return StringId::None;
        };
        let common: Rc<dyn GameObject> = simple.clone();
        if common.is::<Ship>() {
            return simple.get_archetype().archetype_root_base().ids_name.get();
        }
        simple.get_name()
    }
    pub fn get_pilot_name(simple: Option<&Rc<dyn SimpleObject>>, name: &Rc<WString>) -> u32 {
        name.assign(Some(""), u32::MAX);
        let ship =
            simple.and_then(|simple| (simple.clone() as Rc<dyn GameObject>).downcast::<Ship>());
        if let Some(ship) = ship {
            name.assign(ship.get_pilot_name().as_deref(), u32::MAX);
        }
        name.length()
    }
}
