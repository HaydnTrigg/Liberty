use std::cell::{Cell, RefCell};
use std::collections::hash_map::RandomState;
use std::hash::{BuildHasher, Hasher};
use std::rc::{Rc, Weak};

use indexmap::IndexMap;
use liberty_engine::cameras::{IRenderCamera, Visibility};
use liberty_engine::mathematics::{Matrix3, Pose, Quaternion, Transform, Vector};
use liberty_engine::scene::animation::{
    AnimationComponent, AnimationOptions, ChannelDataType, ChannelObjectRef,
    IAnimationEventHandler, IVirtualChannel, ScriptInstanceRef, ScriptSet, ScriptStart,
    StartParameters, Target, TargetType,
};
use liberty_engine::scene::{
    EngineInstanceRef, HardpointConnectResult, JointType, PartName, SceneEngine,
};
use liberty_files::DataFolder;
use liberty_files::utf::UtfEntry;
use liberty_platform::{Log, starts_with_ignore_case};

use super::{
    AimDescription, DeformPartDescription, DeformableComponent, DeformableMeshRef, DeformablePart,
    IKScriptLink, ScriptLink, ScriptLinkRef, SkeletonArchetype, SkeletonInstance,
};
use crate::materials::MaterialRef;
use crate::meshes::{LodMode, RenderOptions};

const MAXIMUM_PART_MESHES: usize = 8;

const FLOAT_EPSILON: f32 = 1.192_092_9e-7;

fn next_single() -> f32 {
    let hasher = RandomState::new().build_hasher();
    (hasher.finish() >> 40) as f32 * (1.0f32 / (1u32 << 24) as f32)
}

fn same_instance(first: Option<&EngineInstanceRef>, second: Option<&EngineInstanceRef>) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => Rc::ptr_eq(first, second),
        (None, None) => true,
        _ => false,
    }
}

fn same_script(first: Option<&ScriptInstanceRef>, second: Option<&ScriptInstanceRef>) -> bool {
    match (first, second) {
        (Some(first), Some(second)) => Rc::ptr_eq(first, second),
        (None, None) => true,
        _ => false,
    }
}

struct DeformableEventHandler {
    owner: Weak<DeformableObject>,
}

impl IAnimationEventHandler for DeformableEventHandler {
    fn on_loop(&self, channel: &ChannelObjectRef, transform: &mut Transform) {
        if let Some(owner) = self.owner.upgrade() {
            owner.on_loop(channel, transform);
        }
    }
}

pub struct DeformableObject {
    component: Rc<DeformableComponent>,
    engine: Rc<SceneEngine>,
    animation: Rc<AnimationComponent>,
    event_handler: Rc<dyn IAnimationEventHandler>,
    active_scripts: RefCell<Vec<ScriptLinkRef>>,
    parts: RefCell<Vec<Rc<DeformablePart>>>,
    last_height: Cell<f32>,
    deform_timer: Cell<f32>,
    floor_height: Cell<f32>,
}

impl DeformableObject {
    pub(crate) fn new(
        component: &Rc<DeformableComponent>,
        engine: &Rc<SceneEngine>,
        animation: &Rc<AnimationComponent>,
    ) -> Rc<DeformableObject> {
        let deform_timer = if component.deform_period() > 0.0 {
            next_single() * component.deform_period()
        } else {
            component.deform_period()
        };
        Rc::new_cyclic(|owner| DeformableObject {
            component: component.clone(),
            engine: engine.clone(),
            animation: animation.clone(),
            event_handler: Rc::new(DeformableEventHandler {
                owner: owner.clone(),
            }),
            active_scripts: RefCell::new(Vec::new()),
            parts: RefCell::new(Vec::new()),
            last_height: Cell::new(0.0),
            deform_timer: Cell::new(deform_timer),
            floor_height: Cell::new(0.0),
        })
    }

    pub fn parts(&self) -> Vec<Rc<DeformablePart>> {
        self.parts.borrow().clone()
    }

    pub fn floor_height(&self) -> f32 {
        self.floor_height.get()
    }

    pub fn root(&self) -> Option<EngineInstanceRef> {
        let first = self.parts.borrow().first().cloned()?;
        if !first.has_skeleton() {
            return None;
        }
        first.skeleton().root()
    }

    fn root_transform(&self) -> Transform {
        let first = self.parts.borrow()[0].clone();
        first.skeleton().bones()[0].transform()
    }

    fn get_heading_quaternion(orientation: Matrix3) -> Quaternion {
        let heading = orientation.get_k();
        let angle = (heading.x as f64).atan2(heading.z as f64) as f32;
        Quaternion::from_axis_angle(Vector::new(0.0, 1.0, 0.0), angle)
    }

    fn read_fractions(levels: &UtfEntry, fractions: &mut [f32]) -> i32 {
        let Some(fractions_file) = levels.file("Fractions") else {
            return 0;
        };

        let fraction_count =
            (fractions.len() as u32).min(fractions_file.size() / size_of::<f32>() as u32) as i32;
        fractions_file.read(
            bytemuck::cast_slice_mut(&mut fractions[..fraction_count as usize]),
            0,
        );
        fraction_count
    }

    pub(crate) fn create(&self, descriptions: &mut [DeformPartDescription]) -> bool {
        let parts: Vec<Rc<DeformablePart>> = (0..descriptions.len())
            .map(|_| Rc::new(DeformablePart::new(&self.component)))
            .collect();
        *self.parts.borrow_mut() = parts.clone();

        for part_index in 0..parts.len() {
            let description = &mut descriptions[part_index];

            let name = match &description.file_name {
                Some(name) => name.clone(),
                None => {
                    let mesh_name = description
                        .meshes
                        .first()
                        .and_then(|mesh| mesh.borrow().mesh_name.clone());
                    let Some(mesh_name) = mesh_name else {
                        return false;
                    };
                    mesh_name
                }
            };

            let archive = DataFolder::open_archive(&name);
            let Some(archive) = archive else {
                return false;
            };
            if !self.create_part(&parts[part_index], description, &name, &archive.root()) {
                return false;
            }
        }

        let hardpoints = self.engine.hardpoints().clone();
        let mut pairs: IndexMap<u32, (Option<EngineInstanceRef>, Option<EngineInstanceRef>)> =
            IndexMap::new();
        self.enumerate_hardpoints(|bone, hardpoint| {
            let crc = PartName::from_name(hardpoint).crc;
            let (mut first, mut second) = pairs.get(&crc).cloned().unwrap_or((None, None));
            if first.is_none() {
                first = bone.cloned();
            } else {
                second = bone.cloned();
                if hardpoints.connect(
                    first.as_ref(),
                    &PartName::from_name(hardpoint),
                    second.as_ref(),
                    &PartName::from_name(hardpoint),
                ) != HardpointConnectResult::Ok
                {
                    Log::error(&format!(
                        "Deformable: create: cannot connect parts {}<->{}",
                        hardpoint, hardpoint
                    ));
                }
            }
            pairs.insert(crc, (first, second));
        });

        for part in &parts {
            let skeleton = part.skeleton();
            for bone_index in 1..skeleton.next_bone().max(1) as usize {
                let bone = &skeleton.bones()[bone_index];
                if bone
                    .instance()
                    .and_then(|instance| instance.parent())
                    .is_none()
                {
                    if let Some(instance) = bone.instance() {
                        instance.destroy();
                    }
                    bone.set_instance(None);
                }
            }
        }
        true
    }

    fn create_part(
        &self,
        part: &DeformablePart,
        description: &mut DeformPartDescription,
        name: &str,
        root: &UtfEntry,
    ) -> bool {
        let file_name = match name.rfind('\\') {
            Some(slash) => &name[slash + 1..],
            None => name,
        };
        let base_name = match file_name.find('.') {
            Some(dot) => &file_name[..dot],
            None => file_name,
        };

        let skeleton_archetype = Rc::new(SkeletonArchetype::new(&self.engine));
        if !skeleton_archetype.load(&format!("skel_{}", base_name), root) {
            Log::warning("couldnt load skeleton");
            skeleton_archetype.release();
            return false;
        }

        let skeleton = SkeletonInstance::new(&self.engine, &self.component, skeleton_archetype);

        let mut fractions = [1.0f32; MAXIMUM_PART_MESHES];

        let levels = root.directory("MultiLevel");
        let mut lod_count = match &levels {
            Some(multi_level) => Self::read_fractions(multi_level, &mut fractions),
            None => 1,
        };
        if lod_count > description.mesh_count {
            lod_count = description.mesh_count;
        }

        let mut meshes: Vec<DeformableMeshRef> = Vec::new();

        if lod_count <= 0 {
            Log::warning("no meshes found");
        } else {
            let found: Vec<UtfEntry> = levels
                .as_ref()
                .unwrap_or(root)
                .children()
                .filter(|entry| starts_with_ignore_case(&entry.name(), "Mesh"))
                .collect();
            let mut level = 0u32;
            while (level as usize) < found.len() {
                if level == 0 {
                    if description.skip_first_lod {
                        level += 1;
                        continue;
                    }
                } else if description.skip_high_lods {
                    break;
                }

                if let Some(mesh_file) = found[level as usize].open_directory() {
                    let level_character = char::from_u32(('0' as u32).wrapping_add(level) & 0xFFFF)
                        .unwrap_or(char::REPLACEMENT_CHARACTER);
                    let mesh_name = format!("{}{}", base_name, level_character);
                    let dynamic = level < description.dynamic_lod_count;

                    if let Some(mesh) = self
                        .component
                        .create_mesh(&skeleton, &mesh_file, &mesh_name, dynamic)
                    {
                        description.meshes[meshes.len()].borrow_mut().lod_fraction = fractions
                            [if (level as usize) < MAXIMUM_PART_MESHES {
                                level as usize
                            } else {
                                MAXIMUM_PART_MESHES - 1
                            }];
                        meshes.push(mesh);
                        if meshes.len() as i32 >= lod_count {
                            break;
                        }
                    }
                }
                level += 1;
            }
        }

        description.mesh_count = meshes.len() as i32;

        if !part.create(skeleton, meshes) {
            Log::warning("warning: couldnt create part.");
        }
        true
    }

    pub(crate) fn destroy(&self) {
        let links = self.active_scripts.borrow().clone();
        for link in &links {
            link.release(&self.animation);
        }
        self.active_scripts.borrow_mut().clear();

        let parts = self.parts();
        if !parts.is_empty() {
            let root = self.root();

            let mut loose: Vec<EngineInstanceRef> = Vec::new();
            for part in &parts {
                if part.has_skeleton() {
                    part.skeleton().get_loose_instances(&mut loose);
                }
            }

            if let Some(root) = &root {
                root.destroy();
            }

            for instance in &loose {
                if !same_instance(Some(instance), root.as_ref()) {
                    instance.destroy();
                }
            }

            for part in parts.iter().rev() {
                part.destroy();
            }
            self.parts.borrow_mut().clear();
        }
    }

    pub fn deform(&self, mesh_indices: &[i32], seconds: f32) {
        let parts = self.parts();
        let mut changed = false;
        for (part_index, part) in parts.iter().enumerate() {
            changed |= part.set_mesh(mesh_indices[part_index]);
        }

        if changed {
            self.deform_timer.set(-1.0);
        }

        self.deform_timer.set(self.deform_timer.get() - seconds);
        if self.deform_timer.get() <= 0.0 {
            self.deform_timer.set(self.component.deform_period());
            for part in &parts {
                part.deform();
            }
        }
    }

    fn combine_visibility(mut first: Visibility, second: Visibility) -> Visibility {
        if first != second {
            if first < second {
                first = second;
            }
            if first >= Visibility::PartiallyVisible {
                first = Visibility::PartiallyVisible;
            }
        }
        first
    }

    pub fn render(&self, camera: &dyn IRenderCamera, material: Option<&MaterialRef>) {
        let mut visibility = Visibility::Undetermined;

        let mut radius = 0.0f32;
        let mut center = Vector::new(0.0, 0.0, 0.0);

        let parts = self.parts();
        for (part_index, part) in parts.iter().enumerate() {
            if let Some((part_radius, part_center)) = part.get_bounding_sphere() {
                radius = part_radius;
                center = part_center;
            }

            let view_position = camera.inverse_transform() * center;
            let part_visibility = camera.object_visibility(view_position, radius);
            if part_visibility > Visibility::SubPixel {
                part.render(camera);
            }

            visibility = if part_index == 0 {
                part_visibility
            } else {
                Self::combine_visibility(visibility, part_visibility)
            };
        }

        if visibility >= Visibility::PartiallyVisible {
            let child_visibility = self.component.renderer().render_instance(
                camera,
                self.root().as_ref(),
                1.0,
                RenderOptions {
                    skip_culling: true,
                    lod: LodMode::Relative,
                    ..RenderOptions::default()
                },
                None,
                material,
            );
            let _ = Self::combine_visibility(visibility, child_visibility);
        }
    }

    #[allow(clippy::too_many_arguments)]
    pub fn start_motion(
        &self,
        set: Option<&ScriptSet>,
        script_name: &str,
        start_time: f32,
        transition_duration: f32,
        time_scale: f32,
        weight: f32,
        options: AnimationOptions,
        heading: f32,
    ) -> Option<ScriptInstanceRef> {
        let mut result = None;

        self.update();

        let root = self.root();
        let Some(instance) = set.and_then(|set| {
            set.create_instance(
                root.as_ref(),
                Some(script_name),
                Some(self.event_handler.clone()),
            )
        }) else {
            return result;
        };

        let position = self.root_transform().translation;

        let scale = 1.0f32;

        let mut offset = Vector::new(0.0, 0.0, 0.0);
        if start_time > 0.0 {
            match instance.get_root_offset(
                options,
                start_time,
                time_scale,
                transition_duration,
                weight,
                scale,
            ) {
                Some(root_offset) => {
                    offset = root_offset;
                    offset.z = 0.0;
                    offset.x = 0.0;
                }
                None => {
                    offset = Vector::default();
                }
            }
        }

        let animation_height = match set.and_then(|set| set.try_get_start_height(Some(script_name)))
        {
            Some(script_start_height) => scale * script_start_height,
            None => self.last_height.get(),
        };

        let start_height = self.floor_height.get() + animation_height;
        let height_position = offset + Vector::new(position.x, start_height, position.z);

        let heading_quaternion = if heading < 0.0 {
            Self::get_heading_quaternion(self.root_transform().orientation)
        } else {
            Quaternion::from_axis_angle(Vector::new(0.0, 1.0, 0.0), heading)
        };

        let start = Transform::new(
            Matrix3::from_quaternion(heading_quaternion),
            height_position,
        );

        if 0 <= instance.start(ScriptStart {
            options,
            time: start_time,
            scale: time_scale,
            transition_duration,
            weight,
            translation_scale: scale,
            transform: Some(start),
        }) {
            self.active_scripts
                .borrow_mut()
                .push(Rc::new(ScriptLink::new(Some(instance.clone()), None)));
            result = Some(instance);
        } else {
            instance.dispose();
        }
        result
    }

    pub fn stop_motion(&self) {
        let links = self.active_scripts.borrow().clone();
        for link in &links {
            link.release(&self.animation);
        }
        self.active_scripts.borrow_mut().clear();
    }

    pub fn stop_single_motion(&self, instance: Option<&ScriptInstanceRef>) {
        let mut script_index = 0usize;
        while script_index < self.active_scripts.borrow().len() {
            let link = self.active_scripts.borrow()[script_index].clone();
            if !link.is_aim() && same_script(link.instance().as_ref(), instance) {
                link.release(&self.animation);
                self.active_scripts.borrow_mut().remove(script_index);
                break;
            }
            script_index += 1;
        }
    }

    fn update(&self) {
        let mut script_index = 0usize;
        while script_index < self.active_scripts.borrow().len() {
            let link = self.active_scripts.borrow()[script_index].clone();
            let mut remove = false;

            if let Some(aim) = link.aim() {
                if aim.done() {
                    let channels = aim.channels();
                    if channels.is_empty() || !self.animation.channel_in_use(channels[0].as_ref()) {
                        link.release(&self.animation);
                        remove = true;
                    }
                }
            } else if link.instance().is_some_and(|instance| instance.is_done()) {
                if let Some(instance) = link.instance() {
                    instance.dispose();
                }
                remove = true;
            }

            if remove {
                self.active_scripts.borrow_mut().remove(script_index);
            } else {
                script_index += 1;
            }
        }

        if self.active_scripts.borrow().is_empty() {
            self.last_height
                .set(self.root_transform().translation.y - self.floor_height.get());
        }
    }

    pub fn set_position(&self, position: Vector) {
        self.update();

        let mut new_position = position;
        let mut changed = false;

        let links = self.active_scripts.borrow().clone();
        for link in &links {
            if link.is_aim() {
                continue;
            }

            let animation_height;
            let height_change;
            let script = link.instance();
            match script
                .as_ref()
                .and_then(|script| script.try_get_start_height().map(|height| (script, height)))
            {
                Some((script, script_start_height)) => {
                    let offset = script
                        .get_root_data()
                        .map(|(_, offset)| offset)
                        .unwrap_or_default();
                    height_change = offset.y;
                    animation_height = script_start_height;
                }
                None => {
                    animation_height = self.last_height.get();
                    height_change = 0.0;
                }
            }

            let desired_relative_height = animation_height + height_change;
            let desired_height = self.floor_height.get() + desired_relative_height;

            let mut adjusted = position;
            adjusted.y = desired_height;
            new_position = adjusted;

            if let Some(instance) = link.instance() {
                instance.change_position(adjusted);
            }
            changed = true;
        }

        if !changed {
            new_position.y = self.last_height.get() + self.floor_height.get();
        }

        if let Some(root) = self.root() {
            root.set_position(new_position);
        }
    }

    pub fn set_orientation(&self, orientation: Matrix3) {
        let links = self.active_scripts.borrow().clone();
        for link in &links {
            if !link.is_aim()
                && let Some(instance) = link.instance()
            {
                instance.change_orientation(orientation);
            }
        }

        if let Some(root) = self.root() {
            root.set_orientation(orientation);
        }
    }

    pub fn set_floor_height(&self, height: f32) {
        self.floor_height.set(height);

        self.update();

        let links = self.active_scripts.borrow().clone();
        for link in &links {
            if link.is_aim() {
                continue;
            }

            let height_change;
            let current_height;
            let animation_height;
            let script = link.instance();
            match script
                .as_ref()
                .and_then(|script| script.try_get_start_height().map(|height| (script, height)))
            {
                Some((script, script_start_height)) => {
                    let (absolute, offset) = script.get_root_data().unwrap_or_default();
                    current_height = absolute.y;
                    height_change = offset.y;
                    animation_height = script_start_height;
                }
                None => {
                    animation_height = self.last_height.get();
                    height_change = 0.0;
                    current_height = self.root_transform().translation.y;
                }
            }

            let desired_relative_height = animation_height + height_change;
            let desired_height = self.floor_height.get() + desired_relative_height;

            let difference = desired_height - current_height;
            if difference.abs() > FLOAT_EPSILON
                && let Some(instance) = link.instance()
            {
                instance.adjust_start_position(Vector::new(0.0, difference, 0.0));
            }
        }
    }

    pub fn get_active_script_count(&self) -> i32 {
        self.update();
        self.active_scripts.borrow().len() as i32
    }

    pub fn enumerate_hardpoints(&self, mut callback: impl FnMut(Option<&EngineInstanceRef>, &str)) {
        let parts = self.parts();
        for part in &parts {
            let skeleton = part.skeleton();
            for bone_index in 0..skeleton.next_bone().max(0) as usize {
                let bone = skeleton.bones()[bone_index].instance();
                let bone_archetype = skeleton.archetype().bones()[bone_index].archetype();
                let names = bone_archetype
                    .map(|archetype| archetype.hardpoint_names())
                    .unwrap_or_default();
                for name in &names {
                    callback(bone.as_ref(), name);
                }
            }
        }
    }

    pub fn get_bounding_sphere(&self) -> Option<(f32, Vector)> {
        let parts = self.parts();
        if parts.is_empty() {
            return None;
        }

        let mut enclosing_radius = 0.0f32;
        let mut enclosing_center = Vector::new(0.0, 0.0, 0.0);
        let mut found = false;

        for part in &parts {
            if let Some((mut part_radius, part_center)) = part.get_bounding_sphere() {
                if !found {
                    enclosing_radius = part_radius;
                    enclosing_center = part_center;
                    found = true;
                } else {
                    part_radius += (part_center - enclosing_center).magnitude();
                    if part_radius > enclosing_radius {
                        enclosing_radius = part_radius;
                    }
                }
            }
        }

        if enclosing_radius > 0.0 {
            Some((enclosing_radius, enclosing_center))
        } else {
            None
        }
    }

    pub fn start_aim(
        &self,
        description: &AimDescription,
        transition_duration: f32,
    ) -> Option<ScriptLinkRef> {
        let root = self.root();

        let mut chain: Vec<EngineInstanceRef> = Vec::new();
        let mut child_offset = false;

        let mut instance = description.end_effector.clone();
        while !same_instance(instance.as_ref(), description.root.as_ref()) {
            let Some((current, info)) = instance
                .as_ref()
                .and_then(|current| current.joint_info().map(|info| (current.clone(), info)))
            else {
                Log::warning(
                    "DeformableObject.StartAim: root is not above the end effector -- exiting",
                );
                return None;
            };

            if info.r#type == JointType::Spherical {
                let magnitude = info.child_point.magnitude();
                child_offset = magnitude as f64 > 1e-5;
            }

            instance = current.parent();
            chain.push(current);
        }

        let mut chain_index = 0i32;
        while (chain_index as usize) < chain.len() {
            if self
                .animation
                .is_instance_excluded(Some(&chain[chain_index as usize]))
            {
                loop {
                    let previous = chain_index;
                    chain_index -= 1;
                    if previous <= 0 {
                        break;
                    }
                    self.animation
                        .include_instance(Some(&chain[chain_index as usize]));
                }

                Log::warning("DeformableObject.StartAim: instance blocked -- exiting");
                return None;
            }

            self.animation
                .exclude_instance(Some(&chain[chain_index as usize]));
            chain_index += 1;
        }

        if chain.len() as i32 > IKScriptLink::MAXIMUM_JOINTS {
            Log::warning(&format!(
                "too many joints specified for ik event. {} / {}",
                chain.len(),
                IKScriptLink::MAXIMUM_JOINTS
            ));

            for joint in &chain {
                self.animation.include_instance(Some(joint));
            }
            return None;
        }

        chain.reverse();
        let joints = chain;

        let aim = Rc::new(IKScriptLink::new(
            &self.animation,
            description,
            joints.clone(),
            child_offset,
        ));
        let link = Rc::new(ScriptLink::new(None, Some(aim.clone())));
        self.active_scripts.borrow_mut().push(link.clone());

        let parameters = StartParameters {
            transition_duration,
            options: AnimationOptions {
                overlay: description.overlay,
                ..AnimationOptions::default()
            },
            ..StartParameters::default()
        };

        let mut state = [0.0f32; Pose::FLOAT_COUNT as usize];
        for (joint_index, joint) in joints.iter().enumerate() {
            let target = Target {
                r#type: TargetType::Joint,
                event_handler: None,
                instance: Some(joint.clone()),
            };

            let channel = self.animation.create_channel_instance(
                Some(aim.clone() as Rc<dyn IVirtualChannel>),
                ChannelDataType::Quaternion,
                &target,
                root.as_ref(),
            );
            aim.add_channel(channel.clone());
            self.animation.start(channel.as_ref(), Some(&parameters));

            Quaternion::identity().copy_to(&mut state);
            joint.get_joint_state(&mut state);
            aim.set_preferred_orientation(
                joint_index,
                Matrix3::from_quaternion(Quaternion::from(&state)),
            );
        }

        Some(link)
    }

    pub fn end_aim(&self, handle: Option<&ScriptLinkRef>) {
        let Some(handle) = handle else {
            return;
        };
        if !self
            .active_scripts
            .borrow()
            .iter()
            .any(|link| Rc::ptr_eq(link, handle))
        {
            return;
        }
        let Some(aim) = handle.aim().cloned() else {
            return;
        };

        aim.set_done(true);

        let mut instance = aim.end_effector().cloned();
        while !same_instance(instance.as_ref(), aim.root())
            && let Some(current) = instance
        {
            self.animation.include_instance(Some(&current));
            instance = current.parent();
        }
    }

    fn find_script(&self, channel: &ChannelObjectRef) -> Option<ScriptLinkRef> {
        let links = self.active_scripts.borrow().clone();
        links.into_iter().find(|link| {
            !link.is_aim()
                && link
                    .instance()
                    .is_some_and(|instance| instance.contains_channel(Some(channel)))
        })
    }

    fn on_loop(&self, channel: &ChannelObjectRef, transform: &mut Transform) {
        let Some(link) = self.find_script(channel) else {
            return;
        };

        let position = transform.translation;

        let animation_height = link
            .instance()
            .and_then(|script| script.try_get_start_height())
            .unwrap_or(self.last_height.get());

        let height = self.floor_height.get() + animation_height;

        transform.translation = Vector::new(position.x, height, position.z);
        transform.orientation =
            Matrix3::from_quaternion(Self::get_heading_quaternion(transform.orientation));
    }
}
