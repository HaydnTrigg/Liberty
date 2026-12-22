use crate::bases::CharacterObject;
use crate::bases::CharacterScripts;
use crate::bases::DeformAim;
use crate::bases::DeformMotion;
use crate::bases::SupportObject;
use crate::bases::ThornComponent;
use crate::bases::ThornComponentBase;
use crate::bases::ThornScene;
use crate::bases::ThornScript;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::AnimationOptions;
use liberty_game::common::Csys;
use liberty_game::common::NicknameId;
use liberty_game::common::ThornRenderType;
use liberty_platform::Log;
use liberty_platform::eq_ignore_case;
use liberty_rendering::characters::AimAxis;
use liberty_rendering::characters::AimDescription;
use liberty_rendering::characters::DeformableObject;
use liberty_thorn::ThornConnectHardpointsEvent;
use liberty_thorn::ThornControl;
use liberty_thorn::ThornEntity;
use liberty_thorn::ThornEvent;
use liberty_thorn::ThornIKEvent;
use liberty_thorn::ThornIKFlags;
use liberty_thorn::ThornMotionEvent;
use liberty_thorn::ThornTargetType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct ThornDeformable {
    pub this: Weak<Self>,
    pub base: ThornComponentBase,
    pub character: Rc<CharacterObject>,
    pub speaker_name: RefCell<Option<String>>,
    pub floor_height: Cell<f32>,
    pub motions: Vec<Rc<DeformMotion>>,
    pub aims: Vec<Rc<DeformAim>>,
}

impl ThornDeformable {
    pub const MAX_MOTIONS: i32 = 32;
    pub const MAX_AIMS: i32 = 32;
    pub fn new(
        csys: &Rc<Csys>,
        script: &Rc<ThornScript>,
        entity: &Rc<dyn ThornEntity>,
        character: Rc<CharacterObject>,
    ) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: ThornComponentBase::new(csys, script.clone(), entity),
            character,
            speaker_name: RefCell::new(None),
            floor_height: Cell::new(0.0),
            motions: (0..Self::MAX_MOTIONS)
                .map(|_| DeformMotion::new())
                .collect(),
            aims: (0..Self::MAX_AIMS).map(|_| DeformAim::new()).collect(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    fn release_motion(&self, motion: &Rc<DeformMotion>) {
        let instance = motion.instance.borrow().clone();
        if let Some(deformable) = self.get_deformable() {
            deformable.stop_single_motion(instance.as_ref());
        }
        CharacterScripts::get().release_scripts(motion.id.get());
        *motion.instance.borrow_mut() = None;
        motion.id.set(0);
        *motion.event.borrow_mut() = None;
        motion.active.set(false);
    }
    fn release_aim(&self, aim: &Rc<DeformAim>) {
        if aim.started.get()
            && let Some(deformable) = self.get_deformable()
        {
            let handle = aim.handle.borrow().clone();
            deformable.end_aim(handle.as_ref());
        }
        aim.active.set(false);
    }
    pub fn allocate_aim(
        &self,
        ik_event: Rc<ThornIKEvent>,
        position: Vector,
        orientation: Matrix3,
    ) -> i32 {
        let slot = self
            .aims
            .iter()
            .position(|aim| !aim.active.get())
            .map_or(-1, |slot| slot as i32);
        if slot != -1 {
            let aim = &self.aims[slot as usize];
            *aim.event.borrow_mut() = Some(ik_event);
            aim.target.position.set(position);
            aim.active.set(true);
            aim.target.orientation.set(orientation);
        }
        slot
    }
    pub fn get_frame(&self) -> Rc<Csys> {
        let instance = self.character.get_instance();
        let frame = Csys::new();
        frame.position.set(
            instance
                .as_ref()
                .map(|instance| instance.position())
                .unwrap_or_default(),
        );
        frame.orientation.set(
            instance
                .as_ref()
                .map_or(Matrix3::identity(), |instance| instance.orientation()),
        );
        frame
    }
    pub fn get_deformable(&self) -> Option<Rc<DeformableObject>> {
        self.character.model.deformable.borrow().clone()
    }
    pub fn get_ancestor(
        instance: Option<&Rc<EngineInstance>>,
        levels: i32,
    ) -> Option<Rc<EngineInstance>> {
        let mut instance = instance.cloned();
        for _ in 0..levels {
            instance = instance.and_then(|instance| instance.parent());
        }
        instance
    }
}

impl ThornComponent for ThornDeformable {
    fn thorn_component_base(&self) -> &ThornComponentBase {
        &self.base
    }
    fn thorn_component_rc(&self) -> Rc<dyn ThornComponent> {
        self.rc()
    }
    fn stop(&self) {
        *self.speaker_name.borrow_mut() = None;

        for motion in &self.motions {
            if motion.active.get() {
                self.release_motion(motion);
            }
        }

        for aim in &self.aims {
            if aim.active.get() {
                self.release_aim(aim);
            }
        }

        let character = self.character.support_object_base();
        character.light_group.set(0);
        character.sort_group.set(0);
        character.render_type.set(ThornRenderType::Model);
        self.character
            .end_scripted(self.base.script.keep_script.get());
    }
    fn get_speaker(
        &self,
        name: Option<&str>,
        voice: &mut u32,
        character: &mut Option<Rc<CharacterObject>>,
    ) -> bool {
        let Some(name) = name else {
            return false;
        };
        if !self
            .speaker_name
            .borrow()
            .as_deref()
            .is_some_and(|speaker_name| eq_ignore_case(speaker_name, name))
        {
            return false;
        }
        *voice = self.character.properties.voice.get();
        *character = Some(self.character.clone());
        true
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.character.get_instance()
    }
    fn set_scene(&self, scene: Option<Rc<ThornScene>>) {
        *self.character.support_object_base().scene.borrow_mut() = scene;
    }
    fn set_lighting(&self, lit_ambient: bool, lit_dynamic: bool, fog: bool, running_lights: bool) {
        let character = self.character.support_object_base();
        character.ambient_lit.set(lit_ambient);
        character.lit.set(lit_dynamic);
        character.fog.set(fog);
        character.running_lights.set(running_lights);
    }
}

impl ThornControl for ThornDeformable {
    fn set_position(&self, position: Vector) {
        if let Some(deformable) = self.get_deformable() {
            deformable.set_position(self.base.scene_frame.transform_from_frame(position));
        }
    }
    fn set_orientation(&self, orientation: Matrix3) {
        if let Some(deformable) = self.get_deformable() {
            deformable.set_orientation(
                self.base
                    .scene_frame
                    .transform_from_frame_orientation(orientation),
            );
        }
    }
    fn get_position(&self, _position: Vector) -> Vector {
        self.base.scene_frame.transform_to_frame(
            self.character
                .get_instance()
                .map(|instance| instance.position())
                .unwrap_or_default(),
        )
    }
    fn get_orientation(&self, _orientation: Matrix3) -> Matrix3 {
        self.base.scene_frame.transform_to_frame_orientation(
            self.character
                .get_instance()
                .map_or(Matrix3::identity(), |instance| instance.orientation()),
        )
    }
    fn start_motion(&self, motion: &Rc<ThornMotionEvent>) -> bool {
        let script_name = motion.script_name.borrow().clone();
        let id = NicknameId::create(script_name.as_deref());

        let Some(slot) = self.motions.iter().find(|slot| !slot.active.get()) else {
            return false;
        };
        *slot.event.borrow_mut() = Some(motion.clone());
        slot.id.set(id);
        slot.active.set(true);

        let Some(scripts) = CharacterScripts::get().load_scripts(id) else {
            Log::warning(&format!(
                "Animation ({}) does not exist, skipping",
                script_name.unwrap_or_default()
            ));
            return true;
        };

        let instance = self.get_deformable().and_then(|deformable| {
            deformable.start_motion(
                Some(&scripts.borrow()),
                script_name.as_deref().unwrap_or(""),
                motion.start_time.get(),
                motion.transition_duration.get(),
                motion.time_scale.get(),
                motion.weight.get(),
                AnimationOptions::from_event_flags(motion.base().event_flags.get()),
                motion.heading.get(),
            )
        });
        *slot.instance.borrow_mut() = instance.clone();
        let mut result = instance.is_some();
        self.character.add_motion(instance.as_ref());

        let locked_bone = motion.locked_bone.borrow().clone();
        if let Some(locked_bone) = locked_bone
            && let Some(bone) = self.character.find_part(Some(locked_bone.clone()))
        {
            result = EngineHost::engine()
                .animation()
                .exclude_instance(Some(&bone));
            if !result {
                Log::warning(&format!(
                    "Failed to block bone {locked_bone} for animation {}, bone may already be locked",
                    script_name.unwrap_or_default()
                ));
            }
        }
        result
    }
    fn stop_motion(&self, motion: &Rc<ThornMotionEvent>) {
        let slot = self.motions.iter().find(|slot| {
            slot.active.get()
                && slot
                    .event
                    .borrow()
                    .as_ref()
                    .is_some_and(|event| Rc::ptr_eq(event, motion))
        });

        let locked_bone = motion.locked_bone.borrow().clone();
        if locked_bone.is_some()
            && let Some(bone) = self.character.find_part(locked_bone)
        {
            EngineHost::engine()
                .animation()
                .include_instance(Some(&bone));
        }

        let Some(slot) = slot else {
            return;
        };
        let instance = slot.instance.borrow().clone();
        self.character.remove_motion(instance.as_ref());
        if slot.active.get() {
            self.release_motion(slot);
        }
    }
    fn set_floor_height(&self, height: f32) {
        self.floor_height.set(height);
        let floor = self.base.scene_frame.transform_from_frame(Vector::new(
            0.0,
            self.floor_height.get(),
            0.0,
        ));
        self.character.set_floor_height(floor.y);
    }
    fn update(&self, delta_time: u32) {
        self.character.update(delta_time as i32 as f64 * 0.001);
    }
    fn connect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) -> bool {
        let base = connect.base();
        let hardpoint = connect.hardpoint.borrow().clone();
        let parent_hardpoint = connect.parent_hardpoint.borrow().clone();
        self.connect(
            base.target_entity_index(),
            parent_hardpoint.as_deref(),
            base.entity_index(),
            hardpoint.as_deref(),
        );
        self.base.script.set_connected(base.entity_index(), true);
        true
    }
    fn disconnect_hardpoints(&self, connect: &Rc<ThornConnectHardpointsEvent>) {
        let base = connect.base();
        let hardpoint = connect.hardpoint.borrow().clone();
        let parent_hardpoint = connect.parent_hardpoint.borrow().clone();
        self.disconnect(
            base.target_entity_index(),
            parent_hardpoint.as_deref(),
            base.entity_index(),
            hardpoint.as_deref(),
        );
        self.base.script.set_connected(base.entity_index(), false);
    }
    fn get_part_transform(
        &self,
        target_type: ThornTargetType,
        target_part: Option<&str>,
        mut transform: Transform,
    ) -> Transform {
        let mut position = Vector::new(0.0, 0.0, 0.0);
        let mut orientation = Matrix3::identity();

        if target_type == ThornTargetType::Root {
            let Some(instance) = self.character.get_instance() else {
                return transform;
            };
            position = instance.position();
            orientation = instance.orientation();
        } else if target_type == ThornTargetType::Part {
            let Some(instance) = self.character.find_part(target_part.map(str::to_string)) else {
                Log::warning(&format!(
                    "Invalid part name {} in GetPartTransform",
                    target_part.unwrap_or("")
                ));
                return transform;
            };
            position = instance.position();
            orientation = instance.orientation();
        } else if target_type == ThornTargetType::Hardpoint {
            let hardpoints = &self.character.hardpoints;
            let hardpoint = hardpoints.find_name(target_part);
            if hardpoint == -1 {
                Log::error(&format!(
                    "Invalid hardpoint name {} in GetPartTransform",
                    target_part.unwrap_or("")
                ));
                return transform;
            }
            let instance = hardpoints.get_instance(hardpoint);
            let placement = hardpoints.get_info(hardpoint);
            let part = Csys::new();
            part.position.set(
                instance
                    .as_ref()
                    .map(|instance| instance.position())
                    .unwrap_or_default(),
            );
            part.orientation.set(
                instance
                    .as_ref()
                    .map_or(Matrix3::identity(), |instance| instance.orientation()),
            );
            position = part.transform_from_frame(placement.point);
            orientation = part.transform_from_frame_orientation(placement.orientation);
        }

        transform.translation = self.base.scene_frame.transform_to_frame(position);
        transform.orientation = self
            .base
            .scene_frame
            .transform_to_frame_orientation(orientation);
        transform
    }
    fn get_floor_height(&self) -> f32 {
        self.floor_height.get()
    }
    fn start_ik(
        &self,
        ik_event: &Rc<ThornIKEvent>,
        position: Vector,
        orientation: Matrix3,
    ) -> bool {
        let end_effector = self
            .character
            .find_part(ik_event.end_effector.borrow().clone());
        let root = Self::get_ancestor(end_effector.as_ref(), ik_event.count_to_root.get() as i32);
        if end_effector.is_none() || root.is_none() {
            return false;
        }

        let scene_frame = &self.base.scene_frame;
        let slot = self.allocate_aim(
            ik_event.clone(),
            scene_frame.transform_from_frame(position),
            scene_frame.transform_from_frame_orientation(orientation),
        );
        if slot == -1 {
            return false;
        }

        let aim = &self.aims[slot as usize];
        let flags = ik_event.flags();
        let target = aim.target.clone();
        let target_orientation = aim.target.clone();
        let mut description = AimDescription::new(
            Rc::new(move || target.position.get()),
            Rc::new(move || target_orientation.orientation.get()),
        );
        description.root = root;
        description.end_effector = end_effector;
        description.aims_at_point = flags.contains(ThornIKFlags::AimsAtPoint);
        description.axis = if flags.contains(ThornIKFlags::AimsI) {
            Some(AimAxis::I)
        } else if flags.contains(ThornIKFlags::AimsJ) {
            Some(AimAxis::J)
        } else if flags.contains(ThornIKFlags::AimsK) {
            Some(AimAxis::K)
        } else {
            None
        };
        description.places_end_effector =
            ik_event.move_to.get() || flags.contains(ThornIKFlags::PlacesEndEffector);
        description.orients_end_effector =
            ik_event.point_at.get() || flags.contains(ThornIKFlags::OrientsEndEffector);
        description.ignores_limits = (ik_event.point_at.get() && ik_event.count_to_root.get() == 1)
            || flags.contains(ThornIKFlags::IgnoresLimits);
        description.overlay =
            (flags & (ThornIKFlags::IgnoresLimits | ThornIKFlags::Overlays)) != ThornIKFlags::None;
        description.damping_factor = ik_event.damping_factor.get();

        let handle = self.get_deformable().and_then(|deformable| {
            deformable.start_aim(&description, ik_event.transition_duration.get())
        });
        *aim.handle.borrow_mut() = handle.clone();
        self.character.add_aim(handle.as_ref());
        aim.started.set(handle.is_some());
        aim.started.get()
    }
    fn stop_ik(&self, ik_event: &Rc<ThornIKEvent>) {
        let mut slot = -1;
        for (aim_index, aim) in self.aims[..Self::MAX_AIMS as usize].iter().enumerate() {
            if aim.active.get()
                && aim
                    .event
                    .borrow()
                    .as_ref()
                    .is_some_and(|event| Rc::ptr_eq(event, ik_event))
            {
                slot = aim_index as i32;
                break;
            }
        }

        if slot == -1 {
            return;
        }
        let aim = &self.aims[slot as usize];
        let handle = aim.handle.borrow().clone();
        self.character.remove_aim(handle.as_ref());
        if aim.active.get() {
            self.release_aim(aim);
        }
    }
    fn update_ik(&self, ik_event: &Rc<ThornIKEvent>, position: Vector, orientation: Matrix3) {
        let mut slot = -1;
        for (aim_index, aim) in self.aims[..Self::MAX_AIMS as usize].iter().enumerate() {
            if aim.active.get()
                && aim
                    .event
                    .borrow()
                    .as_ref()
                    .is_some_and(|event| Rc::ptr_eq(event, ik_event))
            {
                slot = aim_index as i32;
                break;
            }
        }

        if slot == -1 || !self.aims[slot as usize].started.get() {
            return;
        }
        let target = &self.aims[slot as usize].target;
        target
            .position
            .set(self.base.scene_frame.transform_from_frame(position));
        target.orientation.set(
            self.base
                .scene_frame
                .transform_from_frame_orientation(orientation),
        );
    }
}
