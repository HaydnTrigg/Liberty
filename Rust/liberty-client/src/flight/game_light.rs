use crate::common::EngineLight;
use crate::common::EngineLightBase;
use crate::common::Required;
use crate::common::Rgb;
use crate::common::engine_light_delete;
use crate::common::engine_light_disable;
use crate::common::engine_light_enable;
use crate::flight::GameLightAnimation;
use crate::flight::GameLightList;
use crate::flight::LightAnimationsAnimation;
use crate::flight::LightTree;
use crate::flight::LightTreeEntry;
use crate::flight::LightTreeNode;
use liberty_engine::mathematics::Transform;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::DestroyedHandler;
use liberty_engine::scene::EngineInstance;
use liberty_files::ini::IniReader;
use liberty_platform::FloatConversion;
use liberty_platform::LightType;
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static GAME_LIGHT_TREE: Rc<LightTree> = GameLightBase::initial_tree();
    static GAME_LIGHT_LIGHTS: Rc<GameLightList> = GameLightBase::initial_lights();
}

pub struct GameLightBase {
    pub this: Weak<Self>,
    pub base: EngineLightBase,
    instance_destroyed: RefCell<Option<DestroyedHandler>>,
    pub next: RefCell<Option<Rc<dyn GameLight>>>,
    pub previous: RefCell<Option<Rc<dyn GameLight>>>,
    pub reference_count: Cell<i32>,
    pub animation: Rc<GameLightAnimation>,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub offset: Cell<Transform>,
    pub velocity: Cell<Vector>,
}

impl GameLightBase {
    pub const MAX_NEARBY_LIGHTS: i32 = 16;
    fn initial_tree() -> Rc<LightTree> {
        LightTree::new()
    }
    pub fn tree() -> Rc<LightTree> {
        GAME_LIGHT_TREE.with(Clone::clone)
    }
    fn initial_lights() -> Rc<GameLightList> {
        GameLightList::new()
    }
    pub fn lights() -> Rc<GameLightList> {
        GAME_LIGHT_LIGHTS.with(Clone::clone)
    }
    pub fn new() -> Self {
        Self {
            this: Weak::new(),
            base: EngineLightBase::new(LightType::Invalid),
            instance_destroyed: RefCell::new(None),
            next: RefCell::new(None),
            previous: RefCell::new(None),
            reference_count: Cell::new(1),
            animation: GameLightAnimation::new(),
            instance: RefCell::new(None),
            offset: Cell::new(Transform::identity()),
            velocity: Cell::new(Vector::default()),
        }
    }
    pub fn new_rc() -> Rc<Self> {
        Rc::new_cyclic(|this| {
            let mut value = Self::new();
            value.this = this.clone();
            value
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn create(position: Vector, color: Rgb, range: f32) -> Option<Rc<dyn GameLight>> {
        let light = Self::new_rc();
        light.set_type(LightType::Point, true);
        light.set_position(position);
        light.set_color_color(color);
        light.set_falloff(range);
        if !light.enable() {
            light.release();
            Log::warning(&format!("Could not load light of range {range}"));
            return None;
        }
        Some(light)
    }
    pub fn update_lights(seconds: f32) {
        let mut next = Self::lights().head.borrow().clone();
        while let Some(light) = next {
            next = light.game_light_base().next.borrow().clone();
            light.update(seconds);
        }
    }
    pub fn release_lights() {
        let mut next = Self::lights().head.borrow().clone();
        while let Some(light) = next {
            next = light.game_light_base().next.borrow().clone();
            light.disable();
        }
    }
    pub fn restart_lights() {
        let held = GameLightList::new();
        let mut next = Self::lights().head.borrow().clone();
        while let Some(light) = next {
            next = light.game_light_base().next.borrow().clone();
            light.add_reference();
            light.stop_animation();
            light.disable();
            if light.release() != 0 {
                held.add(light);
            }
        }
        let mut next = held.head.borrow().clone();
        while let Some(light) = next {
            next = light.game_light_base().next.borrow().clone();
            held.remove(&light);
            light.enable();
        }
    }
    pub fn build_tree() {
        let tree = Self::tree();
        tree.root_side_length.set(200000);
        tree.clear();

        let mut light: Option<Rc<dyn GameLight>> = None;
        while Self::lights().traverse(&mut light) {
            let Some(light) = &light else {
                break;
            };
            let base = light.engine_light_base();
            if base.enabled.get() {
                let entry = LightTreeEntry::new();
                *entry.light.borrow_mut() = Some(light.clone());
                entry.x.set(FloatConversion::float_to_int(
                    base.transform.get().translation.x,
                ));
                entry.z.set(FloatConversion::float_to_int(
                    base.transform.get().translation.z,
                ));
                entry
                    .radius
                    .set(FloatConversion::float_to_int(base.light.get().range));
                tree.insert(&tree.root, &entry);
            }
        }
    }
    pub fn clear_tree() {
        Self::tree().clear();
    }
    pub fn find_near(
        lights: &mut [Option<Rc<dyn EngineLight>>],
        max_count: i32,
        position: Vector,
        radius: f32,
        include_effect_lights: bool,
    ) -> i32 {
        let tree = Self::tree();
        let mut entries: Vec<Option<Rc<LightTreeEntry>>> = vec![None; LightTree::CAPACITY as usize];
        let mut found: Vec<Rc<LightTreeNode>> = Vec::new();
        let mut count = 0i32;

        let area = LightTreeEntry::new();
        area.x.set(FloatConversion::float_to_int(position.x));
        area.z.set(FloatConversion::float_to_int(position.z));
        area.radius.set(FloatConversion::float_to_int(radius));

        tree.collect(&mut found, Some(&tree.root), &area);
        for node in &found {
            let mut next = node.entries.borrow().clone();
            while let Some(entry) = next {
                next = entry.next.borrow().clone();
                if Self::find_entry(&entries, count, entry.light.borrow().as_ref()) != -1 {
                    continue;
                }

                let entry_radius = entry.radius.get();
                let mut low = 0i32;
                let mut high = count;
                while low < high {
                    let middle = (low + high) / 2;
                    if entry_radius
                        < Required::require(entries[middle as usize].as_ref())
                            .radius
                            .get()
                    {
                        low = middle + 1;
                    } else {
                        high = middle;
                    }
                }
                if count < LightTree::CAPACITY {
                    count += 1;
                }
                let mut moving = Some(entry);
                for slot in high..count {
                    moving = std::mem::replace(&mut entries[slot as usize], moving);
                }
            }
        }

        let mut overlap_count = 0i32;
        let mut entry_index = 0i32;
        while entry_index < count && overlap_count < max_count {
            let nearby = Required::require(entries[entry_index as usize].as_ref());
            entry_index += 1;
            let light = Required::require(nearby.light.borrow().as_ref());
            if !include_effect_lights && light.engine_light_base().effect_owned.get() {
                continue;
            }
            let offset_x = position.x - nearby.x.get() as f32;
            let offset_z = position.z - nearby.z.get() as f32;
            let reach = nearby.radius.get() as f32 + radius;
            if offset_x * offset_x + offset_z * offset_z < reach * reach {
                lights[overlap_count as usize] = Some(light);
                overlap_count += 1;
            }
        }

        let mut result = 0i32;
        for light_index in 0..overlap_count {
            let light = Required::require(lights[light_index as usize].as_ref());
            if light.reaches(position, radius) {
                lights[result as usize] = Some(light);
                result += 1;
            }
        }
        result
    }
    pub fn find_entry(
        list: &[Option<Rc<LightTreeEntry>>],
        count: i32,
        light: Option<&Rc<dyn GameLight>>,
    ) -> i32 {
        for index in 0..count {
            let entry = Required::require(list[index as usize].as_ref());
            let same = match (entry.light.borrow().as_ref(), light) {
                (Some(own), Some(light)) => Rc::ptr_eq(own, light),
                (None, None) => true,
                _ => false,
            };
            if same {
                return index;
            }
        }
        -1
    }
}

impl Default for GameLightBase {
    fn default() -> Self {
        Self::new()
    }
}

pub trait GameLight: EngineLight {
    fn game_light_base(&self) -> &GameLightBase;
    fn game_light_rc(&self) -> Rc<dyn GameLight>;
    fn set_velocity(&self, velocity: Vector) {
        self.game_light_base().velocity.set(velocity);
    }
    fn attach(&self, instance: Option<&Rc<EngineInstance>>, offset: Transform) {
        if let Some(current) = self.instance() {
            current.remove_destroyed(&self.instance_destroyed_handler());
        }
        self.set_instance(EngineInstance::live(instance));
        if let Some(current) = self.instance() {
            current.add_destroyed(self.instance_destroyed_handler());
        }
        let base = self.game_light_base();
        base.offset.set(offset);
        self.set_transform(
            self.instance()
                .map_or(Transform::identity(), |instance| instance.transform())
                * base.offset.get(),
        );
        base.velocity.set(Vector::new(0.0, 0.0, 0.0));
    }
    fn instance_destroyed_handler(&self) -> DestroyedHandler {
        let base = self.game_light_base();
        if let Some(handler) = base.instance_destroyed.borrow().as_ref() {
            return handler.clone();
        }
        let light = Rc::downgrade(&self.game_light_rc());
        let handler: DestroyedHandler = Rc::new(move |instance: &Rc<EngineInstance>| {
            if let Some(light) = light.upgrade() {
                light.instance_destroyed(instance);
            }
        });
        *base.instance_destroyed.borrow_mut() = Some(handler.clone());
        handler
    }
    fn instance_destroyed(&self, _instance: &Rc<EngineInstance>) {
        self.set_instance(None);
    }
    fn update(&self, seconds: f32) {
        game_light_update(self, seconds)
    }
    fn play(
        &self,
        animation: Option<&Rc<LightAnimationsAnimation>>,
        range_scale: f32,
        time_scale: f32,
        start_time: f32,
    ) -> bool {
        let Some(animation) = animation else {
            return false;
        };
        if animation.frames.borrow().is_empty() {
            return false;
        }
        let base = self.game_light_base();
        base.animation.start(
            animation.clone(),
            self.get_range(),
            range_scale,
            time_scale,
            start_time,
        );
        let playing = base.animation.frames.borrow().is_some();
        if playing {
            base.reference_count.set(base.reference_count.get() + 1);
        }
        playing
    }
    fn stop_animation(&self) {
        let base = self.game_light_base();
        let playing = base.animation.frames.borrow().is_some();
        if playing {
            base.animation.stop();
            self.disable();
            self.release();
        }
    }
    fn read(&self, ini: &mut IniReader) {
        while ini.read_value() {
            self.read_value(ini.name(), &ini.value());
        }
        self.enable();
    }
    fn add_reference(&self) {
        let base = self.game_light_base();
        base.reference_count.set(base.reference_count.get() + 1);
    }
    fn release(&self) -> i32 {
        let base = self.game_light_base();
        let result = base.reference_count.get() - 1;
        base.reference_count.set(result);
        if result <= 0 {
            self.delete();
        }
        result
    }
    fn place(&self, transform: Transform) {
        if self.instance().is_some() {
            self.game_light_base().offset.set(transform);
        } else {
            self.set_transform(transform);
        }
    }
    fn instance(&self) -> Option<Rc<EngineInstance>> {
        self.game_light_base().instance.borrow().clone()
    }
    fn set_instance(&self, value: Option<Rc<EngineInstance>>) {
        *self.game_light_base().instance.borrow_mut() = value;
    }
}

pub fn game_light_delete<This: GameLight + ?Sized>(this: &This) {
    this.game_light_base().animation.stop();
    if let Some(instance) = this.instance() {
        instance.remove_destroyed(&this.instance_destroyed_handler());
    }
    engine_light_delete(this);
}

pub fn game_light_enable<This: GameLight + ?Sized>(this: &This) -> bool {
    let mut enabled = this.engine_light_base().enabled.get();
    if !enabled {
        enabled = engine_light_enable(this);
        if enabled {
            GameLightBase::lights().add(this.game_light_rc());
            this.add_reference();
        }
    }
    enabled
}

pub fn game_light_disable<This: GameLight + ?Sized>(this: &This) {
    if this.engine_light_base().enabled.get() {
        engine_light_disable(this);
        GameLightBase::lights().remove(&this.game_light_rc());
        this.release();
    }
}

pub fn game_light_update<This: GameLight + ?Sized>(this: &This, seconds: f32) {
    if this.engine_light_base().enabled.get() {
        let base = this.game_light_base();
        match this.instance() {
            Some(instance) => this.set_transform(instance.transform() * base.offset.get()),
            None => this.set_position(
                this.engine_light_base().transform.get().translation
                    + base.velocity.get() * seconds,
            ),
        }
        let playing = base.animation.frames.borrow().is_some();
        if playing {
            base.animation.update(seconds, &this.game_light_rc());
        }
    }
}

impl EngineLight for GameLightBase {
    fn engine_light_base(&self) -> &EngineLightBase {
        &self.base
    }
    fn engine_light_rc(&self) -> Rc<dyn EngineLight> {
        self.rc()
    }
    fn delete(&self) {
        game_light_delete(self)
    }
    fn enable(&self) -> bool {
        game_light_enable(self)
    }
    fn disable(&self) {
        game_light_disable(self)
    }
}

impl GameLight for GameLightBase {
    fn game_light_base(&self) -> &GameLightBase {
        self
    }
    fn game_light_rc(&self) -> Rc<dyn GameLight> {
        self.rc()
    }
}
