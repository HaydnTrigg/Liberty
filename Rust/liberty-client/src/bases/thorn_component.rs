use crate::bases::CharacterObject;
use crate::bases::ThornScene;
use crate::bases::ThornScript;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointConnectResult;
use liberty_engine::scene::PartName;
use liberty_game::common::Csys;
use liberty_game::common::HardpointSummary;
use liberty_platform::Log;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEntityType;
use std::any::Any;
use std::cell::RefCell;
use std::rc::Rc;

pub struct ThornComponentBase {
    pub scene_frame: Rc<Csys>,
    pub script: Rc<ThornScript>,
    pub r#type: ThornEntityType,
    pub label: RefCell<Option<String>>,
    pub is_reference: bool,
}

impl ThornComponentBase {
    pub fn new(csys: &Rc<Csys>, script: Rc<ThornScript>, entity: &Rc<dyn ThornEntity>) -> Self {
        let scene_frame = Csys::new();
        scene_frame.copy_from(csys);
        let base = entity.base();
        ThornComponentBase {
            scene_frame,
            script,
            r#type: base.entity_type.get(),
            label: RefCell::new(base.label.borrow().clone()),
            is_reference: base.is_reference.get(),
        }
    }
}

pub trait ThornComponent: Any + ThornControl {
    fn thorn_component_base(&self) -> &ThornComponentBase;
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent>;
    fn set_attenuation(&self, attenuation: f32) {
        thorn_component_set_attenuation(self, attenuation)
    }
    fn stop(&self) {
        thorn_component_stop(self)
    }
    fn link(&self, components: &mut [Option<Rc<dyn ThornComponent>>], count: i32) {
        thorn_component_link(self, components, count)
    }
    fn get_speaker(
        &self,
        name: Option<&str>,
        voice: &mut u32,
        character: &mut Option<Rc<CharacterObject>>,
    ) -> bool {
        thorn_component_get_speaker(self, name, voice, character)
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>>;
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        thorn_component_draw(self, camera)
    }
    fn set_scene(&self, scene: Option<Rc<ThornScene>>) {
        thorn_component_set_scene(self, scene)
    }
    fn set_lighting(&self, lit_ambient: bool, lit_dynamic: bool, fog: bool, running_lights: bool) {
        thorn_component_set_lighting(self, lit_ambient, lit_dynamic, fog, running_lights)
    }
    fn update_sound(&self) {
        thorn_component_update_sound(self)
    }
    fn is_background(&self) -> bool {
        thorn_component_is_background(self)
    }
    fn delete(&self) {
        thorn_component_delete(self)
    }
    fn connect(
        &self,
        child_index: i32,
        child_hardpoint: Option<&str>,
        parent_index: i32,
        parent_hardpoint: Option<&str>,
    ) {
        let script = &self.thorn_component_base().script;
        let child_entity = script.components.borrow()[child_index as usize].clone();
        let parent_entity = script.components.borrow()[parent_index as usize].clone();
        let (Some(child_entity), Some(parent_entity)) = (child_entity, parent_entity) else {
            return;
        };

        let child_hardpoints = HardpointSummary::new();
        let parent_hardpoints = HardpointSummary::new();
        child_hardpoints.analyze_instance(child_entity.get_instance().as_ref());
        parent_hardpoints.analyze_instance(parent_entity.get_instance().as_ref());

        if EngineHost::engine().hardpoints().connect(
            parent_hardpoints
                .find_name_instance(parent_hardpoint)
                .as_ref(),
            &PartName::from_optional_name(parent_hardpoint),
            child_hardpoints
                .find_name_instance(child_hardpoint)
                .as_ref(),
            &PartName::from_optional_name(child_hardpoint),
        ) != HardpointConnectResult::Ok
        {
            Log::error(&format!(
                "Cannot connect hardpoint {} on entity {} to hardpoint {} on entity {}",
                parent_hardpoint.unwrap_or(""),
                parent_entity
                    .thorn_component_base()
                    .label
                    .borrow()
                    .as_deref()
                    .unwrap_or(""),
                child_hardpoint.unwrap_or(""),
                child_entity
                    .thorn_component_base()
                    .label
                    .borrow()
                    .as_deref()
                    .unwrap_or("")
            ));
        }

        child_hardpoints.destroy();
        parent_hardpoints.destroy();
        parent_hardpoints.delete();
        child_hardpoints.delete();
    }
    fn disconnect(
        &self,
        child_index: i32,
        child_hardpoint: Option<&str>,
        parent_index: i32,
        parent_hardpoint: Option<&str>,
    ) {
        let script = &self.thorn_component_base().script;
        let child_entity = script.components.borrow()[child_index as usize].clone();
        let parent_entity = script.components.borrow()[parent_index as usize].clone();
        let (Some(child_entity), Some(parent_entity)) = (child_entity, parent_entity) else {
            return;
        };

        let child_hardpoints = HardpointSummary::new();
        let parent_hardpoints = HardpointSummary::new();
        child_hardpoints.analyze_instance(child_entity.get_instance().as_ref());
        parent_hardpoints.analyze_instance(parent_entity.get_instance().as_ref());

        if child_hardpoints
            .find_name_instance(child_hardpoint)
            .map(|instance| instance.detach())
            != Some(true)
        {
            Log::error(&format!(
                "Cannot disconnect hardpoint {} on entity {} from hardpoint {} on entity {}",
                parent_hardpoint.unwrap_or(""),
                parent_entity
                    .thorn_component_base()
                    .label
                    .borrow()
                    .as_deref()
                    .unwrap_or(""),
                child_hardpoint.unwrap_or(""),
                child_entity
                    .thorn_component_base()
                    .label
                    .borrow()
                    .as_deref()
                    .unwrap_or("")
            ));
        }

        child_hardpoints.destroy();
        parent_hardpoints.destroy();
        parent_hardpoints.delete();
        child_hardpoints.delete();
    }
    fn matches(&self, r#type: ThornEntityType, name: Option<&str>) -> bool {
        let base = self.thorn_component_base();
        !base.is_reference && base.r#type == r#type && base.label.borrow().as_deref() == name
    }
}

pub fn thorn_component_set_attenuation<This: ThornComponent + ?Sized>(
    _this: &This,
    _attenuation: f32,
) {
}

pub fn thorn_component_stop<This: ThornComponent + ?Sized>(_this: &This) {}

pub fn thorn_component_link<This: ThornComponent + ?Sized>(
    _this: &This,
    _components: &mut [Option<Rc<dyn ThornComponent>>],
    _count: i32,
) {
}

pub fn thorn_component_get_speaker<This: ThornComponent + ?Sized>(
    _this: &This,
    _name: Option<&str>,
    _voice: &mut u32,
    _character: &mut Option<Rc<CharacterObject>>,
) -> bool {
    false
}

pub fn thorn_component_draw<This: ThornComponent + ?Sized>(
    _this: &This,
    _camera: &Rc<dyn IRenderCamera>,
) {
}

pub fn thorn_component_set_scene<This: ThornComponent + ?Sized>(
    _this: &This,
    _scene: Option<Rc<ThornScene>>,
) {
}

pub fn thorn_component_set_lighting<This: ThornComponent + ?Sized>(
    _this: &This,
    _lit_ambient: bool,
    _lit_dynamic: bool,
    _fog: bool,
    _running_lights: bool,
) {
}

pub fn thorn_component_update_sound<This: ThornComponent + ?Sized>(_this: &This) {}

pub fn thorn_component_is_background<This: ThornComponent + ?Sized>(_this: &This) -> bool {
    false
}

pub fn thorn_component_delete<This: ThornComponent + ?Sized>(this: &This) {
    *this.thorn_component_base().label.borrow_mut() = None;
}
