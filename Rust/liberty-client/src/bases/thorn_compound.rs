use crate::bases::SupportObject;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScene;
use crate::bases::ThornScript;
use crate::bases::thorn_component_delete;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_engine::scene::animation::ScriptSet;
use liberty_engine::scene::animation::{AnimationOptions, ScriptStart};
use liberty_game::common::Csys;
use liberty_game::common::HardpointSummary;
use liberty_game::common::ThornRenderType;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_thorn::ThornConnectHardpointsEvent;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEvent;
use liberty_thorn::ThornMotionEvent;
use liberty_thorn::ThornTargetType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornCompound {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub model: RefCell<Option<Rc<dyn SupportObject>>>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub scripts: RefCell<Option<Rc<RefCell<ScriptSet>>>>,
    pub owned: Cell<bool>,
    pub origin: Rc<Csys>,
    pub frame: Rc<Csys>,
    pub motions: RefCell<Vec<Option<Rc<ScriptInstance>>>>,
    pub motion_events: RefCell<Vec<Option<Rc<ThornMotionEvent>>>>,
    pub motion_used: RefCell<Vec<bool>>,
    pub hardpoints: Rc<HardpointSummary>,
}

impl ThornCompound {
    pub const MAX_MOTIONS: i32 = 16;
    pub fn new(
        csys: &Rc<Csys>,
        origin: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
    ) -> Rc<Self> {
        let base = ThornComponentBase::new(csys, script.clone(), entity);
        let own_origin = Csys::new();
        own_origin.copy_from(origin);
        let frame = Csys::new();
        frame.set_identity();
        let compound = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base,
            model: RefCell::new(None),
            instance: RefCell::new(None),
            scripts: RefCell::new(None),
            owned: Cell::new(false),
            origin: own_origin,
            frame,
            motions: RefCell::new(vec![None; Self::MAX_MOTIONS as usize]),
            motion_events: RefCell::new(vec![None; Self::MAX_MOTIONS as usize]),
            motion_used: RefCell::new(vec![false; Self::MAX_MOTIONS as usize]),
            hardpoints: HardpointSummary::new(),
        });
        compound.reset_motions();
        compound.hardpoints.clear();
        compound
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn add_motion(&self, motion: &Rc<ThornMotionEvent>) -> i32 {
        for motion_index in 0..Self::MAX_MOTIONS as usize {
            if !self.motion_used.borrow()[motion_index] {
                self.motion_events.borrow_mut()[motion_index] = Some(motion.clone());
                self.motion_used.borrow_mut()[motion_index] = true;
                return motion_index as i32;
            }
        }
        -1
    }
    pub fn get_root_transform(&self, transform: &mut Transform) {
        let Some(instance) = self.instance.borrow().clone() else {
            return;
        };
        let position = instance.position();
        let orientation = instance.orientation();
        transform.translation = position;
        transform.orientation = orientation;
    }
    pub fn remove_motion(&self, slot: i32) {
        let slot = slot as usize;
        let motion = self.motions.borrow()[slot].clone();
        if let Some(motion) = motion {
            motion.stop();
            motion.dispose();
        }
        self.motions.borrow_mut()[slot] = None;
        self.motion_events.borrow_mut()[slot] = None;
        self.motion_used.borrow_mut()[slot] = false;
    }
    pub fn set_instance(&self, instance: Option<Rc<EngineInstance>>) {
        *self.instance.borrow_mut() = instance.clone();
        self.hardpoints.destroy();
        self.hardpoints.analyze_instance(instance.as_ref());
    }
    pub fn reset_motions(&self) {
        for motion_index in 0..Self::MAX_MOTIONS as usize {
            self.motions.borrow_mut()[motion_index] = None;
            self.motion_events.borrow_mut()[motion_index] = None;
            self.motion_used.borrow_mut()[motion_index] = false;
        }
    }
}

impl ThornComponent for ThornCompound {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn stop(&self) {
        self.hardpoints.destroy();

        for motion_index in 0..Self::MAX_MOTIONS {
            if self.motion_used.borrow()[motion_index as usize] {
                self.remove_motion(motion_index);
            }
        }
        self.reset_motions();

        let model = self.model.borrow().clone();
        if let Some(model) = model {
            let model = model.support_object_base();
            model.light_group.set(3);
            model.sort_group.set(0);
            model.render_type.set(ThornRenderType::Model);
            model.running_lights.set(false);
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    fn set_scene(&self, scene: Option<Rc<ThornScene>>) {
        let model = self.model.borrow().clone();
        if let Some(model) = model
            && self.owned.get()
        {
            *model.support_object_base().scene.borrow_mut() = scene;
        }
    }
    fn set_lighting(&self, lit_ambient: bool, lit_dynamic: bool, fog: bool, running_lights: bool) {
        let model = self.model.borrow().clone();
        if let Some(model) = model {
            let model = model.support_object_base();
            model.ambient_lit.set(lit_ambient);
            model.lit.set(lit_dynamic);
            model.fog.set(fog);
            model.running_lights.set(running_lights);
        }
    }
    fn delete(&self) {
        self.hardpoints.delete();
        thorn_component_delete(self);
    }
}

impl ThornControl for ThornCompound {
    fn set_position(&self, position: Vector) {
        self.frame.position.set(position);
        let instance_position =
            self.frame.position.get() + self.frame.orientation.get() * self.origin.position.get();
        let instance = self.instance.borrow().clone();
        if let Some(instance) = instance {
            instance.set_position(
                self.base
                    .scene_frame
                    .transform_from_frame(instance_position),
            );
            instance.update_joints();
        }
    }
    fn set_orientation(&self, orientation: Matrix3) {
        self.frame.orientation.set(orientation);
        let instance_orientation = self.frame.orientation.get() * self.origin.orientation.get();
        let instance = self.instance.borrow().clone();
        if let Some(instance) = instance {
            instance.set_orientation(
                self.base
                    .scene_frame
                    .transform_from_frame_orientation(instance_orientation),
            );
            instance.update_joints();
        }
    }
    fn get_position(&self, _position: Vector) -> Vector {
        let instance = self.instance.borrow().clone();
        let instance_position = self.base.scene_frame.transform_to_frame(
            instance
                .as_ref()
                .map(|instance| instance.position())
                .unwrap_or_default(),
        );
        let instance_orientation = self.base.scene_frame.transform_to_frame_orientation(
            instance
                .as_ref()
                .map(|instance| instance.orientation())
                .unwrap_or(Matrix3::identity()),
        );
        let frame_orientation = instance_orientation * self.origin.orientation.get().transpose();
        instance_position - frame_orientation * self.origin.position.get()
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        let instance = self.instance.borrow().clone();
        let instance_orientation = self.base.scene_frame.transform_to_frame_orientation(
            instance
                .map(|instance| instance.orientation())
                .unwrap_or(Matrix3::identity()),
        );
        instance_orientation * self.origin.orientation.get().transpose()
    }
    fn start_motion(&self, motion: &Rc<ThornMotionEvent>) -> bool {
        let scripts = self.scripts.borrow().clone();
        if let Some(scripts) = scripts {
            let slot = self.add_motion(motion);
            if slot == -1 {
                return false;
            }
            let instance = self.instance.borrow().clone();
            let script_name = motion.script_name.borrow().clone();
            let script =
                scripts
                    .borrow()
                    .create_instance(instance.as_ref(), script_name.as_deref(), None);
            self.motions.borrow_mut()[slot as usize] = script.clone();
            if let Some(script) = script {
                script.start(ScriptStart {
                    options: AnimationOptions::from_event_flags(motion.base().event_flags.get()),
                    time: motion.start_time.get(),
                    scale: motion.time_scale.get(),
                    transition_duration: motion.transition_duration.get(),
                    weight: motion.weight.get(),
                    translation_scale: motion.translation_scale.get(),
                    transform: None,
                });
            }
        }
        true
    }
    fn stop_motion(&self, motion: &Rc<ThornMotionEvent>) {
        if self.scripts.borrow().is_some() {
            let mut slot = -1;
            for motion_index in 0..Self::MAX_MOTIONS as usize {
                if self.motion_used.borrow()[motion_index]
                    && self.motion_events.borrow()[motion_index]
                        .as_ref()
                        .is_some_and(|event| Rc::ptr_eq(event, motion))
                {
                    slot = motion_index as i32;
                    break;
                }
            }

            if slot != -1 {
                self.remove_motion(slot);
            }
        }
    }
    fn connect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) -> bool {
        let entity_index = connect.base().entity_index();
        let hardpoint = connect.hardpoint.borrow().clone();
        let parent_hardpoint = connect.parent_hardpoint.borrow().clone();
        self.connect(
            entity_index,
            hardpoint.as_deref(),
            connect.base().target_entity_index(),
            parent_hardpoint.as_deref(),
        );
        self.base.script.set_connected(entity_index, true);
        true
    }
    fn disconnect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) {
        let entity_index = connect.base().entity_index();
        let hardpoint = connect.hardpoint.borrow().clone();
        let parent_hardpoint = connect.parent_hardpoint.borrow().clone();
        self.disconnect(
            entity_index,
            hardpoint.as_deref(),
            connect.base().target_entity_index(),
            parent_hardpoint.as_deref(),
        );
        self.base.script.set_connected(entity_index, false);
    }
    fn get_part_transform(
        &self,
        target_type: ThornTargetType,
        target_part: Option<&str>,
        mut transform: Transform,
    ) -> Transform {
        let part = target_part.unwrap_or("");
        if target_type == ThornTargetType::Root
            || (target_type == ThornTargetType::Part
                && (part.is_empty() || eq_ignore_case(part, "root")))
        {
            self.get_root_transform(&mut transform);
            return transform;
        }

        if target_type == ThornTargetType::Hardpoint {
            let index = self.hardpoints.find_name(target_part);
            if index == -1 {
                return transform;
            }

            let part_instance = self.hardpoints.get_instance(index);
            let placement = self.hardpoints.get_info(index);
            let part_position = part_instance
                .as_ref()
                .map(|instance| instance.position())
                .unwrap_or_default();
            let part_orientation = part_instance
                .as_ref()
                .map(|instance| instance.orientation())
                .unwrap_or(Matrix3::identity());
            transform.translation = part_position + part_orientation * placement.point;
            transform.orientation = part_orientation * placement.orientation;
            return transform;
        }

        Log::error("Thorn requested a sub_part for which the implementation is not written");
        transform
    }
}
