use crate::mathematics::mat3_from_quat;
use std::cell::{Cell, RefCell};
use std::rc::Rc;

use indexmap::IndexSet;
use liberty_files::utf::UtfEntry;

use super::{
    AnimationOptions, ChannelDataType, ChannelNode, ChannelObject, ChannelObjectRef,
    IVirtualChannel, MotionKind, MotionNode, MotionNodeRef, MotionNodeType, MotionStack, PoseNode,
    ScriptSet, StartParameters, Target, TargetAffectorsRef, TargetMap, TargetType, TransitionNode,
};
use crate::mathematics::{Pose, quat_from_wxyz};
use crate::scene::{ComponentSlot, EngineInstanceRef, InstanceKey};
use glam::Vec3;

const MAXIMUM_MOTIONS_PER_TARGET: usize = 64;

static TARGETS: ComponentSlot<Rc<TargetMap>> = ComponentSlot::new();

pub struct AnimationComponent {
    rootless_targets: RefCell<Option<Rc<TargetMap>>>,
    stack: RefCell<MotionStack>,
    excluded_instances: RefCell<IndexSet<InstanceKey>>,
    next_script_id: Cell<i32>,
}

impl Default for AnimationComponent {
    fn default() -> Self {
        Self::new()
    }
}

impl AnimationComponent {
    pub fn new() -> AnimationComponent {
        AnimationComponent {
            rootless_targets: RefCell::new(None),
            stack: RefCell::new(MotionStack::new()),
            excluded_instances: RefCell::new(IndexSet::new()),
            next_script_id: Cell::new(0xED),
        }
    }

    pub(crate) fn next_script_id(&self) -> i32 {
        self.next_script_id.get()
    }

    pub(crate) fn set_next_script_id(&self, value: i32) {
        self.next_script_id.set(value);
    }

    pub fn load_script_set(self: &Rc<Self>, root: Option<&UtfEntry>) -> Option<ScriptSet> {
        let mut set = ScriptSet::new(self.clone());
        match root {
            Some(files) if set.load(files) => Some(set),
            _ => None,
        }
    }

    pub fn create_script_set(self: &Rc<Self>) -> ScriptSet {
        ScriptSet::new(self.clone())
    }

    pub fn exclude_instance(&self, instance: Option<&EngineInstanceRef>) -> bool {
        instance.is_some_and(|instance| {
            self.excluded_instances
                .borrow_mut()
                .insert(InstanceKey(instance.clone()))
        })
    }

    pub fn is_instance_excluded(&self, instance: Option<&EngineInstanceRef>) -> bool {
        instance.is_some_and(|instance| {
            self.excluded_instances
                .borrow()
                .contains(&InstanceKey(instance.clone()))
        })
    }

    pub fn include_instance(&self, instance: Option<&EngineInstanceRef>) {
        if let Some(instance) = instance {
            self.excluded_instances
                .borrow_mut()
                .shift_remove(&InstanceKey(instance.clone()));
        }
    }

    fn update_target(&self, target: &Target, affectors: &TargetAffectorsRef, seconds: f32) {
        let motions = affectors.motions();

        let mut list: Vec<MotionNodeRef> = Vec::with_capacity(MAXIMUM_MOTIONS_PER_TARGET);

        let mut node = motions.first();
        while let Some(current) = node.filter(|_| list.len() < MAXIMUM_MOTIONS_PER_TARGET) {
            node = motions.next_of(Some(&current));
            list.push(current);
        }

        for node in &list {
            if node.update(seconds) != ChannelObject::ANIMATION_COMPLETE {
                continue;
            }

            if let Some(transition) = node.as_transition() {
                if transition.special_blend() {
                    let previous = node.required_previous();
                    let Some(destination) = previous.as_channel() else {
                        panic!("Unable to cast object to type 'ChannelNode'.");
                    };
                    let live = target.live_instance();
                    destination.channel().change_position(
                        live.as_ref()
                            .map_or(Vec3::default(), |instance| instance.position()),
                    );
                }

                if transition.remove_source() {
                    motions.remove_transition(node, false);
                } else {
                    motions.free(node);
                }
            } else if let Some(channel_node) = node.as_channel() {
                let next = node.next();
                if let Some(next) = next {
                    let next_next = next.next();
                    if next.r#type() == MotionNodeType::Transition
                        || next_next.is_some_and(|node| node.r#type() == MotionNodeType::Transition)
                    {
                        channel_node.channel().suspend();
                    } else {
                        motions.free(node);
                    }
                } else {
                    let previous = node.previous();
                    if let Some(previous) = previous {
                        let back = MotionNode::new(MotionKind::Transition(TransitionNode::new(
                            affectors.transition_duration(),
                            true,
                        )));

                        channel_node.channel().suspend();

                        motions.unlink(node);
                        motions.link(node, Some(&previous));

                        motions.link(&back, None);
                    } else {
                        channel_node.channel().suspend();
                        node.set_delete_me(true);
                    }
                }
            }
        }
        drop(list);

        let mut stack = self.stack.borrow_mut();
        stack.clear();
        let mut node = motions.first();
        while let Some(current) = node {
            node = motions.next_of(Some(&current));
            stack.push(current);
        }

        if !stack.is_empty() {
            let mut state = [0.0f32; Pose::FLOAT_COUNT as usize];
            stack.evaluate(&mut state);
            stack.clear();
            drop(stack);

            match target.r#type {
                TargetType::Joint => {
                    if let Some(instance) = &target.instance {
                        instance.set_joint_state(&state);
                    }
                }
                TargetType::Object => {
                    if let Some(instance) = target.live_instance() {
                        instance.set_position(Vec3::from_slice(&state));
                        instance.set_orientation(mat3_from_quat(quat_from_wxyz(
                            &state[Pose::ORIENTATION_OFFSET as usize..],
                        )));
                    }
                }
                TargetType::Event => {}
            }
        } else {
            drop(stack);
        }

        let mut node = motions.first();
        while let Some(current) = node {
            let next = motions.next_of(Some(&current));
            if current.delete_me() {
                motions.free(&current);
            }
            node = next;
        }
    }

    fn update_targets(&self, root: &EngineInstanceRef, map: &Rc<TargetMap>, seconds: f32) {
        let mut key = map.first_key();
        while let Some(target) = key {
            if let Some(affectors) = map.try_get_value(&target) {
                self.update_target(&target, &affectors, seconds);

                if affectors.motions().count() == 0 {
                    map.remove(&target);
                }
            }
            key = map.next_key(&target);
        }

        if map.count() == 0 {
            root.clear(&TARGETS);
        }
    }

    pub fn update_instance(&self, root: Option<&EngineInstanceRef>, seconds: f32) {
        if let Some(root) = root
            && let Some(map) = root.try_get(&TARGETS)
        {
            self.update_targets(root, &map, seconds);
        }
    }

    pub(crate) fn unregister_target_affector(&self, channel: &ChannelObjectRef) {
        let Some(map) = self.targets_of(channel.root().as_ref()) else {
            return;
        };

        let target = channel.target();
        let Some(affectors) = map.try_get_value(&target) else {
            return;
        };

        let motions = affectors.motions();

        let mut node = motions.first();
        while let Some(current) = node.clone() {
            if current
                .as_channel()
                .is_some_and(|channel_node| Rc::ptr_eq(channel_node.channel(), channel))
            {
                break;
            }
            node = motions.next_of(Some(&current));
        }

        if let Some(node) = node {
            if node.is_transition_source() {
                let pose = MotionNode::new(MotionKind::Pose(PoseNode::new(&target)));
                motions.link(&pose, node.next().as_ref());

                if let Some(pose_next) = pose.next() {
                    let required_next = pose_next.required_next();
                    let Some(transition) = required_next.as_transition() else {
                        panic!("Unable to cast object to type 'TransitionNode'.");
                    };
                    transition.set_remove_source(true);
                }
            } else if node.is_transition_destination() {
                let transition = node.next().unwrap_or_else(|| {
                    panic!("Object reference not set to an instance of an object.")
                });
                if transition.as_transition().is_none() {
                    panic!("Unable to cast object to type 'TransitionNode'.");
                }
                if transition.is_transition_source() {
                    let pose = MotionNode::new(MotionKind::Pose(PoseNode::new(&target)));
                    motions.link(&pose, transition.next().as_ref());
                }

                motions.remove_transition(&transition, false);
            }

            motions.free(&node);
        }

        if motions.count() == 0 {
            map.remove(&target);
        }
    }

    pub(crate) fn register_target_affector(
        &self,
        channel: &ChannelObjectRef,
        transition_duration: f32,
        options: AnimationOptions,
    ) {
        let mut options = options;
        let map = match self.targets_of(channel.root().as_ref()) {
            Some(map) => map,
            None => {
                let map = Rc::new(TargetMap::new());
                match channel.root() {
                    None => *self.rootless_targets.borrow_mut() = Some(map.clone()),
                    Some(root) => root.set(&TARGETS, map.clone()),
                }
                map
            }
        };
        let target = channel.target();
        let affectors = map.get_or_add(&target);

        let motions = affectors.motions();

        let mut node = motions.first();
        while let Some(current) = node {
            if current
                .as_channel()
                .is_some_and(|channel_node| Rc::ptr_eq(channel_node.channel(), channel))
            {
                return;
            }
            node = motions.next_of(Some(&current));
        }

        let mut transition_source: Option<MotionNodeRef> = None;

        if transition_duration > 0.0 {
            if motions.count() == 0 {
                options.overlay = false;

                let pose = MotionNode::new(MotionKind::Pose(PoseNode::new(&target)));
                motions.link(&pose, None);

                transition_source = Some(pose);
            } else {
                transition_source = motions.last();
            }
        } else if motions.count() != 0 {
            let mut node = motions.first();
            while let Some(current) = node {
                if let Some(channel_node) = current.as_channel() {
                    channel_node.channel().finish();
                }
                node = motions.next_of(Some(&current));
            }
            motions.free_all();
        }

        let added = MotionNode::new(MotionKind::Channel(ChannelNode::new(channel.clone())));
        motions.link(&added, None);

        if let Some(transition_source) = transition_source {
            let transition = MotionNode::new(MotionKind::Transition(TransitionNode::new(
                transition_duration,
                true,
            )));
            let Some(transition_node) = transition.as_transition() else {
                unreachable!();
            };

            if options.overlay {
                transition_node.set_remove_source(false);
            }

            motions.link(&transition, None);
            affectors.set_transition_duration(transition_duration);

            if channel.target().r#type == TargetType::Object
                && (options.translation_blend_x
                    || options.translation_blend_y
                    || options.translation_blend_z)
            {
                let destination_move = added.get_translation(transition_duration);
                transition_node.set_special_blend(true);
                let live = channel.target().live_instance();
                transition_node.set_start_position(
                    live.as_ref()
                        .map_or(Vec3::default(), |instance| instance.position()),
                );
                transition_node.set_source_velocity(
                    transition_source.get_translation(transition_duration)
                        * transition_node.inverse_duration(),
                );

                let destination_velocity = destination_move * transition_node.inverse_duration();

                transition_node
                    .set_velocity_change(destination_velocity - transition_node.source_velocity());
            }
        }
    }

    fn find(channel: Option<&ChannelObjectRef>) -> Option<&ChannelObjectRef> {
        channel.filter(|channel| channel.is_registered())
    }

    fn connect(
        &self,
        channel: Option<ChannelObjectRef>,
        target: &Target,
        root: Option<&EngineInstanceRef>,
    ) -> Option<ChannelObjectRef> {
        if let Some(channel) = channel
            && channel.set_target(target, root)
        {
            channel.set_is_registered(true);
            return Some(channel);
        }
        None
    }

    pub fn create_channel_instance(
        &self,
        control: Option<Rc<dyn IVirtualChannel>>,
        data_type: ChannelDataType,
        target: &Target,
        root: Option<&EngineInstanceRef>,
    ) -> Option<ChannelObjectRef> {
        let control = control?;
        self.connect(
            ChannelObject::create(data_type, None, Some(control)),
            target,
            root,
        )
    }

    pub fn destroy_channel_instance(&self, channel: Option<&ChannelObjectRef>) -> bool {
        let Some(found) = Self::find(channel) else {
            return false;
        };
        self.unregister_target_affector(found);
        found.set_is_registered(false);
        true
    }

    pub fn start(
        &self,
        channel: Option<&ChannelObjectRef>,
        parameters: Option<&StartParameters>,
    ) -> bool {
        let (Some(found), Some(parameters)) = (Self::find(channel), parameters) else {
            return false;
        };

        let result = found.start(parameters);
        if result {
            self.register_target_affector(
                found,
                parameters.transition_duration,
                parameters.options,
            );
        }
        result
    }

    pub fn channel_in_use(&self, channel: Option<&ChannelObjectRef>) -> bool {
        let Some(found) = Self::find(channel) else {
            return false;
        };
        let Some(map) = self.targets_of(found.root().as_ref()) else {
            return false;
        };
        let Some(affectors) = map.try_get_value(&found.target()) else {
            return false;
        };

        let mut node = affectors.motions().first();
        while let Some(current) = node {
            if current
                .as_channel()
                .is_some_and(|channel_node| Rc::ptr_eq(channel_node.channel(), found))
            {
                return true;
            }
            node = affectors.motions().next_of(Some(&current));
        }
        false
    }

    pub(crate) fn targets_of(&self, root: Option<&EngineInstanceRef>) -> Option<Rc<TargetMap>> {
        match root {
            None => self.rootless_targets.borrow().clone(),
            Some(root) => root.try_get(&TARGETS),
        }
    }
}
