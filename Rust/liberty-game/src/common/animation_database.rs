use crate::common::GameObject;
use crate::common::GameObjectBase;
use crate::common::GameObjectCreationOrder;
use crate::common::GameObjectSlotTrait;
use crate::common::Hierarchy;
use crate::common::PerSide;
use crate::common::Side;
use glam::{Quat, Vec3};
use indexmap::IndexSet;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_engine::scene::animation::TargetType;
use std::any::Any;
use std::cell::Cell;
use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::Rc;
use std::rc::Weak;

pub type AnimatedScript = (Rc<ScriptInstance>, Rc<AnimationDatabaseAnimatedTarget>);
pub type InstanceOrder = Rc<dyn Fn(&Rc<EngineInstance>, &Rc<EngineInstance>) -> i32>;

thread_local! {
    static ANIMATION_DATABASE_SCRIPTS: PerSide<RefCell<BTreeMap<i32, AnimatedScript>>> = Default::default();
    static ANIMATION_DATABASE_CHANNELS: PerSide<RefCell<Vec<Rc<AnimationDatabaseAnimatedChannel>>>> = Default::default();
    static ANIMATION_DATABASE_ROOTS: PerSide<RefCell<Vec<Rc<EngineInstance>>>> = Default::default();
    static ANIMATION_DATABASE_ROOT_SET: PerSide<RefCell<IndexSet<usize>>> = Default::default();
    static ANIMATION_DATABASE_BY_ID: RefCell<InstanceOrder> = RefCell::new(AnimationDatabase::initial_by_id());
    static ANIMATION_DATABASE_MOVED: PerSide<RefCell<Vec<Rc<AnimationDatabaseAnimatedTarget>>>> = Default::default();
    static ANIMATION_DATABASE_OBJECTS: PerSide<RefCell<Vec<Rc<dyn GameObject>>>> = Default::default();
    static ANIMATION_DATABASE_OBJECT_SET: PerSide<RefCell<IndexSet<usize>>> = Default::default();
    static ANIMATION_DATABASE_DONE: PerSide<RefCell<Vec<i32>>> = Default::default();
}

pub struct AnimationDatabase;

impl AnimationDatabase {
    pub fn with_scripts<R>(f: impl FnOnce(&RefCell<BTreeMap<i32, AnimatedScript>>) -> R) -> R {
        ANIMATION_DATABASE_SCRIPTS.with(|sides| f(Side::pick(sides)))
    }
    pub fn with_channels<R>(
        f: impl FnOnce(&RefCell<Vec<Rc<AnimationDatabaseAnimatedChannel>>>) -> R,
    ) -> R {
        ANIMATION_DATABASE_CHANNELS.with(|sides| f(Side::pick(sides)))
    }
    fn with_roots<R>(f: impl FnOnce(&RefCell<Vec<Rc<EngineInstance>>>) -> R) -> R {
        ANIMATION_DATABASE_ROOTS.with(|sides| f(Side::pick(sides)))
    }
    fn with_root_set<R>(f: impl FnOnce(&RefCell<IndexSet<usize>>) -> R) -> R {
        ANIMATION_DATABASE_ROOT_SET.with(|sides| f(Side::pick(sides)))
    }
    fn initial_by_id() -> InstanceOrder {
        Rc::new(|left: &Rc<EngineInstance>, right: &Rc<EngineInstance>| {
            match left.id().cmp(&right.id()) {
                std::cmp::Ordering::Less => -1,
                std::cmp::Ordering::Equal => 0,
                std::cmp::Ordering::Greater => 1,
            }
        })
    }
    fn instance_key(instance: &Rc<EngineInstance>) -> usize {
        Rc::as_ptr(instance) as usize
    }
    fn object_key(object: &Rc<dyn GameObject>) -> usize {
        Rc::as_ptr(object) as *const () as usize
    }
    fn same_instance(
        left: Option<&Rc<EngineInstance>>,
        right: Option<&Rc<EngineInstance>>,
    ) -> bool {
        match (left, right) {
            (Some(left), Some(right)) => Rc::ptr_eq(left, right),
            (None, None) => true,
            _ => false,
        }
    }
    fn with_by_id<R>(f: impl FnOnce(&RefCell<InstanceOrder>) -> R) -> R {
        ANIMATION_DATABASE_BY_ID.with(f)
    }
    fn with_moved<R>(f: impl FnOnce(&RefCell<Vec<Rc<AnimationDatabaseAnimatedTarget>>>) -> R) -> R {
        ANIMATION_DATABASE_MOVED.with(|sides| f(Side::pick(sides)))
    }
    fn with_objects<R>(f: impl FnOnce(&RefCell<Vec<Rc<dyn GameObject>>>) -> R) -> R {
        ANIMATION_DATABASE_OBJECTS.with(|sides| f(Side::pick(sides)))
    }
    fn with_object_set<R>(f: impl FnOnce(&RefCell<IndexSet<usize>>) -> R) -> R {
        ANIMATION_DATABASE_OBJECT_SET.with(|sides| f(Side::pick(sides)))
    }
    fn with_done<R>(f: impl FnOnce(&RefCell<Vec<i32>>) -> R) -> R {
        ANIMATION_DATABASE_DONE.with(|sides| f(Side::pick(sides)))
    }
    pub fn add(channel: Rc<dyn AnimationDatabaseManualChannel>) {
        let base = channel.animation_database_manual_channel_base();
        if base.listed.get() {
            return;
        }
        let Some(instance) = channel.get_instance() else {
            return;
        };

        let existing = base.entry.borrow().clone();
        let added = match existing {
            Some(added) => added,
            None => {
                let added = AnimationDatabaseAnimatedChannel::new_channel(channel.clone());
                *base.entry.borrow_mut() = Some(added.clone());
                added
            }
        };
        added.target.objects.borrow_mut().clear();
        base.listed.set(true);
        AnimationDatabase::with_channels(|channels| channels.borrow_mut().push(added.clone()));
        let object = Hierarchy::require_object(Some(&instance));
        *added.target.root.borrow_mut() = Hierarchy::get_root(&object);
        let object_instance = object.engine_object_base().instance.borrow().clone();
        if AnimationDatabase::same_instance(object_instance.as_ref(), Some(&instance)) {
            added.target.objects.borrow_mut().push(object);
        }
    }
    pub fn remove(channel: Option<&Rc<dyn AnimationDatabaseManualChannel>>) {
        if let Some(channel) = channel {
            let base = channel.animation_database_manual_channel_base();
            if base.listed.get() {
                base.listed.set(false);
                let entry = base.entry.borrow().clone().unwrap_or_else(|| {
                    panic!("Object reference not set to an instance of an object.")
                });
                AnimationDatabase::with_channels(|channels| {
                    let mut channels = channels.borrow_mut();
                    if let Some(index) = channels
                        .iter()
                        .position(|listed| Rc::ptr_eq(listed, &entry))
                    {
                        channels.remove(index);
                    }
                });
            }
        }
    }
    pub fn add_script(script: Option<&Rc<ScriptInstance>>) {
        let entry = AnimationDatabaseAnimatedTarget::new();
        let Some(script) = script else {
            return;
        };
        let added = AnimationDatabase::with_scripts(|scripts| {
            let mut scripts = scripts.borrow_mut();
            if scripts.contains_key(&script.id()) {
                return false;
            }
            scripts.insert(script.id(), (script.clone(), entry.clone()));
            true
        });
        if !added {
            return;
        }

        let mut object: Option<Rc<dyn GameObject>> = None;
        for channel in script.channels() {
            let target = channel.target();
            if target.r#type == TargetType::Joint {
                let instance = target.instance.clone();
                let found = Hierarchy::require_object(instance.as_ref());
                let found_instance = found.engine_object_base().instance.borrow().clone();
                if AnimationDatabase::same_instance(found_instance.as_ref(), instance.as_ref()) {
                    entry.objects.borrow_mut().push(found.clone());
                }
                object = Some(found);
            }
        }
        match object {
            Some(object) => *entry.root.borrow_mut() = Hierarchy::get_root(&object),
            None => {
                AnimationDatabase::with_scripts(|scripts| {
                    scripts.borrow_mut().remove(&script.id())
                });
            }
        }
    }
    pub fn remove_script(script: Option<&Rc<ScriptInstance>>) {
        if let Some(script) = script {
            AnimationDatabase::with_scripts(|scripts| scripts.borrow_mut().remove(&script.id()));
        }
    }
    pub fn update(delta: f32) {
        AnimationDatabase::with_moved(|moved| moved.borrow_mut().clear());

        let scripts: Vec<Rc<AnimationDatabaseAnimatedTarget>> =
            AnimationDatabase::with_scripts(|scripts| {
                scripts
                    .borrow()
                    .values()
                    .map(|(_, target)| target.clone())
                    .collect()
            });
        for target in scripts {
            let root = target.required_root();
            let root_instance = root.engine_object_base().instance.borrow().clone();
            if let Some(root_instance) = root_instance
                && AnimationDatabase::add_root(&root_instance)
            {
                EngineHost::engine()
                    .animation()
                    .update_instance(Some(&root_instance), delta);
            }
            if target
                .required_root()
                .game_object_base()
                .physical
                .borrow()
                .is_some()
            {
                AnimationDatabase::with_moved(|moved| moved.borrow_mut().push(target.clone()));
            }
        }

        let channels = AnimationDatabase::with_channels(|channels| channels.borrow().clone());
        for channel in &channels {
            channel.channel.update(delta);
            if !channel.target.objects.borrow().is_empty()
                && channel
                    .target
                    .required_root()
                    .game_object_base()
                    .physical
                    .borrow()
                    .is_some()
            {
                AnimationDatabase::with_moved(|moved| {
                    moved.borrow_mut().push(channel.target.clone())
                });
            }
        }

        let by_id = AnimationDatabase::with_by_id(|by_id| by_id.borrow().clone());
        let mut roots =
            AnimationDatabase::with_roots(|roots| std::mem::take(&mut *roots.borrow_mut()));
        roots.sort_by(|left, right| by_id(left, right).cmp(&0));
        for root in &roots {
            root.update_joints();
        }
        let channels = AnimationDatabase::with_channels(|channels| channels.borrow().clone());
        for channel in &channels {
            if let Some(instance) = channel.channel.get_instance() {
                instance.update_branch();
            }
        }
        roots.clear();
        AnimationDatabase::with_roots(|stored| *stored.borrow_mut() = roots);
        AnimationDatabase::with_root_set(|set| set.borrow_mut().clear());

        let moved = AnimationDatabase::with_moved(|moved| moved.borrow().clone());
        for target in &moved {
            let objects = target.objects.borrow().clone();
            for object in objects {
                AnimationDatabase::add_object(&object);
                let instance = object.engine_object_base().instance.borrow().clone();
                AnimationDatabase::collect_objects(Some(&object), instance.as_ref());
            }
        }
        let order = GameObjectCreationOrder::instance();
        let mut objects =
            AnimationDatabase::with_objects(|objects| std::mem::take(&mut *objects.borrow_mut()));
        objects.sort_by(|left, right| order.compare(Some(left), Some(right)).cmp(&0));
        for object in &objects {
            AnimationDatabase::move_physics(object);
        }

        let channels = AnimationDatabase::with_channels(|channels| channels.borrow().clone());
        for channel in &channels {
            channel
                .channel
                .animation_database_manual_channel_base()
                .listed
                .set(false);
        }
        AnimationDatabase::with_channels(|channels| channels.borrow_mut().clear());
        AnimationDatabase::with_moved(|moved| moved.borrow_mut().clear());
        objects.clear();
        AnimationDatabase::with_objects(|stored| *stored.borrow_mut() = objects);
        AnimationDatabase::with_object_set(|set| set.borrow_mut().clear());

        let done: Vec<i32> = AnimationDatabase::with_scripts(|scripts| {
            scripts
                .borrow()
                .iter()
                .filter(|(_, (script, _))| script.is_done())
                .map(|(&id, _)| id)
                .collect()
        });
        AnimationDatabase::with_done(|stored| *stored.borrow_mut() = done.clone());
        for id in done {
            AnimationDatabase::with_scripts(|scripts| scripts.borrow_mut().remove(&id));
        }
    }
    fn add_root(root: &Rc<EngineInstance>) -> bool {
        if !AnimationDatabase::with_root_set(|set| {
            set.borrow_mut()
                .insert(AnimationDatabase::instance_key(root))
        }) {
            return false;
        }
        AnimationDatabase::with_roots(|roots| roots.borrow_mut().push(root.clone()));
        true
    }
    fn add_object(object: &Rc<dyn GameObject>) {
        if AnimationDatabase::with_object_set(|set| {
            set.borrow_mut()
                .insert(AnimationDatabase::object_key(object))
        }) {
            AnimationDatabase::with_objects(|objects| objects.borrow_mut().push(object.clone()));
        }
    }
    pub fn collect_objects(
        object: Option<&Rc<dyn GameObject>>,
        instance: Option<&Rc<EngineInstance>>,
    ) {
        let Some(instance) = instance else {
            return;
        };
        for child in instance.children() {
            let child_object = child.owner();
            let same = match (&child_object, object) {
                (Some(child_object), Some(object)) => Rc::ptr_eq(child_object, object),
                _ => false,
            };
            match child_object {
                Some(child_object) if !same => {
                    AnimationDatabase::add_object(&child_object);
                    AnimationDatabase::collect_objects(Some(&child_object), Some(&child));
                }
                _ => AnimationDatabase::collect_objects(object, Some(&child)),
            }
        }
    }
    pub fn move_physics(object: &Rc<dyn GameObject>) {
        let position = object.get_position();
        let orientation = Quat::from_mat3(&object.get_orientation());

        let technique = object.game_object_base().anim_technique.get() as i32;
        if technique == GameObjectBase::ANIM_GOLEM {
            let controller = object.game_object_base().controller.borrow().clone();
            if let Some(controller) = controller {
                let velocity = Vec3::new(0.0, 0.0, 0.0);
                controller
                    .physics_system_object_controller_base()
                    .golem()
                    .set_target(&position, &velocity, &orientation);
            }
        } else if technique == GameObjectBase::ANIM_ATTACHED {
            object
                .required_physical()
                .reposition_attached(&position, &orientation);
        }
    }
}

#[derive(Default)]
pub struct AnimationDatabaseManualChannelBase {
    pub entry: RefCell<Option<Rc<AnimationDatabaseAnimatedChannel>>>,
    pub listed: Cell<bool>,
}

impl AnimationDatabaseManualChannelBase {
    pub fn new() -> Self {
        Self {
            entry: RefCell::new(Default::default()),
            listed: Cell::new(Default::default()),
        }
    }
}

pub trait AnimationDatabaseManualChannel: Any {
    fn animation_database_manual_channel_base(&self) -> &AnimationDatabaseManualChannelBase;
    fn animation_database_manual_channel_rc(&self) -> Rc<dyn AnimationDatabaseManualChannel>;
    fn update(&self, delta: f32);
    fn get_instance(&self) -> Option<Rc<EngineInstance>>;
}

pub struct AnimationDatabaseAnimatedChannel {
    pub this: Weak<Self>,
    pub channel: Rc<dyn AnimationDatabaseManualChannel>,
    pub target: Rc<AnimationDatabaseAnimatedTarget>,
}

impl AnimationDatabaseAnimatedChannel {
    pub fn new() -> Rc<Self> {
        panic!("The animated channel needs its manual channel.")
    }
    pub fn new_channel(channel: Rc<dyn AnimationDatabaseManualChannel>) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            channel,
            target: AnimationDatabaseAnimatedTarget::new(),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
}

#[derive(Default)]
pub struct AnimationDatabaseAnimatedTarget {
    pub this: Weak<Self>,
    pub root: RefCell<Option<Rc<dyn GameObject>>>,
    pub objects: RefCell<Vec<Rc<dyn GameObject>>>,
}

impl AnimationDatabaseAnimatedTarget {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            root: RefCell::new(Default::default()),
            objects: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn required_root(&self) -> Rc<dyn GameObject> {
        self.root
            .borrow()
            .clone()
            .unwrap_or_else(|| panic!("The animation has no root object."))
    }
}
