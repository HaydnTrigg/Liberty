use crate::common::Csys;
use crate::common::ThornRenderType;
use liberty_files::DataFolder;
use liberty_files::ini::Numbers;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_thorn::ThornCompoundEntity;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEntityType;
use liberty_thorn::ThornPlayer;
use std::rc::Rc;

pub struct ThornScripts;

impl ThornScripts {
    pub fn load(file_name: Option<&str>) -> Option<Rc<ThornPlayer>> {
        let Some(file_name) = file_name.filter(|name| !name.is_empty()) else {
            Log::warning("Skipping null script filename...");
            return None;
        };

        let engine = Rc::new(ThornPlayer::new());

        let Some(bytes) = DataFolder::read_all_bytes(file_name) else {
            Log::error(&format!("Cannot load script file {file_name}"));
            return None;
        };
        engine.read(Some(&bytes), file_name);
        Some(engine)
    }
    pub fn get_actor_csys(script: Option<&Rc<ThornPlayer>>, entity: Option<&str>) -> Rc<Csys> {
        let csys = Csys::new();
        csys.set_identity();
        let Some(script) = script else {
            return csys;
        };

        for candidate in script.entities() {
            let Some(data) = candidate.downcast_ref::<ThornCompoundEntity>() else {
                continue;
            };
            let base = data.base();
            if base.entity_type.get() != ThornEntityType::Deformable {
                continue;
            }
            let actor = base.user_string("actor");
            let found = match entity {
                None => actor
                    .as_deref()
                    .is_none_or(|actor| !eq_ignore_case(actor, "player")),
                Some(entity) => actor
                    .as_deref()
                    .is_some_and(|actor| eq_ignore_case(actor, entity)),
            };
            if found {
                csys.initialize(base.position.get(), base.orientation.get());
                let mut position = csys.position.get();
                position.y = data.floor_height.get();
                csys.position.set(position);
                return csys;
            }
        }
        csys
    }
    pub fn require_label(entity: &Rc<dyn ThornEntity>) -> String {
        entity
            .base()
            .label
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The entity has no label."))
    }
    pub fn get_user_float(entity: &Rc<dyn ThornEntity>, name: &str, value: &mut f32) -> bool {
        let Some(text) = entity.base().user_string(name) else {
            return false;
        };
        *value = Numbers::parse_double(&text) as f32;
        true
    }
    pub fn get_user_int(entity: &Rc<dyn ThornEntity>, name: &str, value: &mut i32) -> bool {
        let Some(text) = entity.base().user_string(name) else {
            return false;
        };
        *value = Numbers::parse_clamped_int(&text);
        true
    }
    pub fn get_render_type(entity: &Rc<dyn ThornEntity>) -> ThornRenderType {
        let base = entity.base();
        if base.is_backdrop.get() {
            return ThornRenderType::Backdrop;
        }
        if base.is_star_sphere.get() {
            return ThornRenderType::StarSphere;
        }
        ThornRenderType::Model
    }
}
