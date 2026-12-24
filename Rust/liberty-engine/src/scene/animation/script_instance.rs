use std::cell::{Cell, RefCell};
use std::rc::Rc;

use liberty_platform::Log;

use super::{
    AnimationComponent, AnimationOptions, ChannelDataType, ChannelMapping, ChannelObject,
    ChannelObjectRef, IAnimationEventHandler, PoseNode, ScriptArchetypeRef, ScriptStart,
    StartParameters, Target, TargetMap, TargetType,
};
use crate::mathematics::{Pose, quat_to_wxyz};
use crate::scene::EngineInstanceRef;
use glam::{Mat3, Quat, Vec3};

pub type ScriptInstanceRef = Rc<ScriptInstance>;

pub struct ScriptInstance {
    animation: Rc<AnimationComponent>,
    channels: RefCell<Vec<ChannelObjectRef>>,
    longest: RefCell<Option<ChannelObjectRef>>,
    released: Cell<bool>,
    id: i32,
    archetype: ScriptArchetypeRef,
    root: RefCell<Option<EngineInstanceRef>>,
}

impl ScriptInstance {
    pub(crate) fn new(
        animation: Rc<AnimationComponent>,
        archetype: ScriptArchetypeRef,
        id: i32,
    ) -> ScriptInstance {
        ScriptInstance {
            animation,
            channels: RefCell::new(Vec::new()),
            longest: RefCell::new(None),
            released: Cell::new(false),
            id,
            archetype,
            root: RefCell::new(None),
        }
    }

    pub fn id(&self) -> i32 {
        self.id
    }

    pub fn channels(&self) -> Vec<ChannelObjectRef> {
        self.channels.borrow().clone()
    }

    pub fn name(&self) -> String {
        self.archetype.borrow().name().to_string()
    }

    pub fn duration(&self) -> f32 {
        if self.released.get() {
            0.0
        } else {
            self.archetype.borrow().duration()
        }
    }

    pub fn current_time(&self) -> f32 {
        self.longest
            .borrow()
            .as_ref()
            .map_or(-1.0, |channel| channel.current_time())
    }

    pub fn is_done(&self) -> bool {
        if self.released.get() {
            return false;
        }
        for channel in self.channels() {
            if channel.data_type() != ChannelDataType::Event
                && self.animation.channel_in_use(Some(&channel))
            {
                return false;
            }
        }
        true
    }

    pub(crate) fn root(&self) -> Option<EngineInstanceRef> {
        self.root.borrow().clone()
    }

    pub fn try_get_start_height(&self) -> Option<f32> {
        let archetype = self.archetype.borrow();
        let valid = !self.released.get() && archetype.start_height_valid();
        if valid {
            Some(archetype.start_height())
        } else {
            None
        }
    }

    pub fn start(&self, start: ScriptStart) -> i32 {
        if self.released.get() {
            return -1;
        }
        let result = self.start_channels(start);
        if result != -1 {
            for channel in self.channels() {
                self.animation.register_target_affector(
                    &channel,
                    start.transition_duration,
                    start.options,
                );
            }
        }
        result
    }

    pub fn stop(&self) {
        self.suspend_channels();
        for channel in self.channels() {
            self.animation.unregister_target_affector(&channel);
        }
    }

    pub fn dispose(&self) {
        for channel in self.channels() {
            self.animation.unregister_target_affector(&channel);
            channel.set_is_registered(false);
        }
        self.channels.borrow_mut().clear();
        *self.longest.borrow_mut() = None;
        self.released.set(true);
    }

    pub fn get_root_offset(
        &self,
        options: AnimationOptions,
        time: f32,
        scale: f32,
        transition_duration: f32,
        weight: f32,
        translation_scale: f32,
    ) -> Option<Vec3> {
        if self.start_channels(ScriptStart {
            options,
            time,
            scale,
            transition_duration,
            weight,
            translation_scale,
            transform: None,
        }) == -1
        {
            return None;
        }
        let found = self.get_root_data();
        self.suspend_channels();
        found.map(|(_, offset)| offset)
    }

    pub(crate) fn connect(
        &self,
        root: Option<&EngineInstanceRef>,
        handler: Option<&Rc<dyn IAnimationEventHandler>>,
        animation: &AnimationComponent,
    ) {
        *self.root.borrow_mut() = root.cloned();

        *self.longest.borrow_mut() = None;
        let mut longest_duration = -1.0f32;

        let (name, mappings) = {
            let archetype = self.archetype.borrow();
            (archetype.name().to_string(), archetype.channels().clone())
        };

        for mapping in &mappings {
            let channel = mapping.archetype().and_then(|archetype| {
                ChannelObject::create(archetype.data_type(), Some(archetype.clone()), None)
            });
            let mut is_excluded = false;

            let mut connected = None;
            if let Some(channel) = channel {
                let (built, target, excluded) =
                    Self::build_target(root, mapping, handler, animation);
                is_excluded = excluded;
                if built && channel.set_target(&target, root) {
                    connected = Some(channel);
                }
            }

            match connected {
                None => {
                    if !is_excluded {
                        if mapping.child() != 0 {
                            Log::warning(&format!(
                                "{name} failed to map JOINT (parent: {}, child: {}) channel.\n",
                                mapping.parent_name(),
                                mapping.child_name()
                            ));
                        } else if mapping.parent() != 0 {
                            Log::warning(&format!(
                                "{name} failed to map OBJECT ({}) channel.\n",
                                mapping.parent_name()
                            ));
                        }
                    }
                }
                Some(channel) => {
                    let duration = channel.duration();
                    if longest_duration < duration {
                        *self.longest.borrow_mut() = Some(channel.clone());
                        longest_duration = duration;
                    }
                    channel.set_is_registered(true);
                    self.channels.borrow_mut().push(channel);
                }
            }
        }
    }

    fn find_object(root: Option<&EngineInstanceRef>, name: &str) -> Option<EngineInstanceRef> {
        let root = root?;

        if root.part_name().safe_name() == name {
            return Some(root.clone());
        }

        root.descendants()
            .find(|child| child.part_name().safe_name() == name)
    }

    fn build_target(
        root: Option<&EngineInstanceRef>,
        mapping: &ChannelMapping,
        handler: Option<&Rc<dyn IAnimationEventHandler>>,
        animation: &AnimationComponent,
    ) -> (bool, Target, bool) {
        let mut excluded = false;
        let mut target = Target::new();

        if root.is_none() && handler.is_none() {
            target = Target {
                r#type: TargetType::Joint,
                ..Target::new()
            };
            return (false, target, excluded);
        }

        let mut result = false;

        if mapping.child() != 0 {
            let child = Self::find_object(root, mapping.child_name());
            if let Some(child) = child {
                excluded = animation.is_instance_excluded(Some(&child));
                if !excluded && let Some(parent) = child.parent() {
                    result = mapping.parent() == parent.part_name().crc;
                    if result {
                        target.r#type = TargetType::Joint;
                        target.instance = Some(child);
                        target.event_handler = handler.cloned();
                    }
                }
            }
        } else if mapping.parent() != 0 {
            let instance = Self::find_object(root, mapping.parent_name()).or_else(|| root.cloned());

            excluded = instance
                .as_ref()
                .is_some_and(|instance| animation.is_instance_excluded(Some(instance)));
            result = !excluded;

            if result {
                target.instance = instance;
                target.r#type = TargetType::Object;
                target.event_handler = handler.cloned();
            }
        } else {
            target.instance = root.cloned();
            target.r#type = TargetType::Event;
            result = handler.is_some();
            target.event_handler = handler.cloned();
        }
        (result, target, excluded)
    }

    fn start_channels(
        &self,
        ScriptStart {
            options,
            time,
            scale,
            transition_duration,
            weight,
            translation_scale,
            transform: start,
        }: ScriptStart,
    ) -> i32 {
        let mut result = 0;

        let parameters = StartParameters {
            options: AnimationOptions {
                backwards: false,
                ..options
            },
            time_scale: (if options.backwards { -1.0f32 } else { 1.0 }) * scale.abs(),
            transition_duration,
            weight,
            translation_scale,
            transform: start,
            start_time: time,
        };

        let channels = self.channels();
        if options.backwards {
            let mut duration = -1.0f32;
            for channel in &channels {
                if duration < 0.0 {
                    duration = channel.duration();
                } else if duration != channel.duration() {
                    result = 1;
                }
            }
        }

        for channel in &channels {
            if !channel.start(&parameters) {
                result = -1;
            }
        }
        result
    }

    fn suspend_channels(&self) {
        for channel in self.channels() {
            channel.suspend();
        }
    }

    pub fn contains_channel(&self, channel: Option<&ChannelObjectRef>) -> bool {
        channel.is_some_and(|channel| {
            self.channels
                .borrow()
                .iter()
                .any(|existing| Rc::ptr_eq(existing, channel))
        })
    }

    pub fn get_root_data(&self) -> Option<(Vec3, Vec3)> {
        for channel in self.channels() {
            let data_type = channel.data_type();
            if data_type == ChannelDataType::Vector
                || data_type == ChannelDataType::VectorAndQuaternion
            {
                return Some(channel.get_current_offset());
            }
        }
        None
    }

    pub fn change_position(&self, position: Vec3) {
        let Some(targets) = self.animation.targets_of(self.root().as_ref()) else {
            return;
        };
        let new_position = position;
        for channel in self.channels() {
            channel.change_position(new_position);
            Self::change_poses(&channel, &targets, |pose| {
                new_position.write_to_slice(&mut *pose.data_mut())
            });
        }
    }

    pub fn change_orientation(&self, orientation: Mat3) {
        let Some(targets) = self.animation.targets_of(self.root().as_ref()) else {
            return;
        };
        let new_orientation = orientation;
        let new_rotation = Quat::from_mat3(&orientation);
        for channel in self.channels() {
            channel.change_orientation(new_orientation);
            Self::change_poses(&channel, &targets, |pose| {
                quat_to_wxyz(
                    new_rotation,
                    &mut pose.data_mut()[Pose::ORIENTATION_OFFSET as usize..],
                )
            });
        }
    }

    pub fn adjust_start_position(&self, delta: Vec3) {
        let Some(targets) = self.animation.targets_of(self.root().as_ref()) else {
            return;
        };
        let offset = delta;
        for channel in self.channels() {
            channel.adjust_start_position(offset);
            Self::change_poses(&channel, &targets, |pose| {
                let mut data = pose.data_mut();
                data[0] += offset.x;
                data[1] += offset.y;
                data[2] += offset.z;
            });
        }
    }

    fn change_poses(channel: &ChannelObjectRef, targets: &TargetMap, change: impl Fn(&PoseNode)) {
        let target = channel.target();
        if target.r#type == TargetType::Object
            && let Some(affectors) = targets.try_get_value(&target)
        {
            let mut node = affectors.motions().first();
            while let Some(current) = node {
                if let Some(pose) = current.as_pose() {
                    change(pose);
                }
                node = current.next();
            }
        }
    }
}
