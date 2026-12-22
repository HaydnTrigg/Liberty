use crate::bases::CharacterScripts;
use crate::common::ObjectHandle;
use crate::common::ObjectHandleBase;
use crate::interface::Accessory;
use crate::interface::BodyDescription;
use liberty_engine::components::EngineHost;
use liberty_engine::mathematics::Matrix3;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::animation::AnimationOptions;
use liberty_engine::scene::animation::ScriptInstance;
use liberty_game::common::Costume;
use liberty_game::common::CostumeDescriptions;
use liberty_platform::Log;
use liberty_rendering::characters::DeformableObject;
use liberty_rendering::interop::RenderHost;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct EngineCharacter {
    pub this: Weak<Self>,
    pub deformable: RefCell<Option<Rc<DeformableObject>>>,
    pub accessories: Vec<Rc<dyn ObjectHandle>>,
    pub script_names: RefCell<Vec<String>>,
    pub scripts: RefCell<Vec<Option<Rc<ScriptInstance>>>>,
    pub time_scale: f32,
}

impl EngineCharacter {
    pub const MAX_ACCESSORIES: i32 = 4;
    pub const MAX_SCRIPTS: i32 = 4;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            deformable: RefCell::new(None),
            accessories: (0..Self::MAX_ACCESSORIES)
                .map(|_| ObjectHandleBase::new_rc() as Rc<dyn ObjectHandle>)
                .collect(),
            script_names: RefCell::new(vec![String::new(); Self::MAX_SCRIPTS as usize]),
            scripts: RefCell::new(vec![None; Self::MAX_SCRIPTS as usize]),
            time_scale: 1.0,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.destroy();
    }
    pub fn is_valid(&self) -> bool {
        self.deformable.borrow().is_some()
    }
    pub fn stop(&self) {
        let deformable = self.deformable.borrow().clone();
        if let Some(deformable) = deformable {
            deformable.stop_motion();
            for (script, name) in self
                .scripts
                .borrow_mut()
                .iter_mut()
                .zip(self.script_names.borrow_mut().iter_mut())
            {
                if script.is_some() {
                    name.clear();
                    *script = None;
                }
            }
        }
    }
    pub fn destroy(&self) {
        self.stop();
        for accessory in &self.accessories {
            accessory.unload();
        }
        let deformable = self.deformable.take();
        if deformable.is_some() {
            RenderHost::deformables().destroy(deformable.as_ref());
        }
    }
    pub fn get_root(&self) -> Option<Rc<EngineInstance>> {
        self.deformable
            .borrow()
            .as_ref()
            .and_then(|deformable| deformable.root())
    }
    pub fn is_idle(&self) -> bool {
        self.deformable
            .borrow()
            .as_ref()
            .is_none_or(|deformable| deformable.get_active_script_count() == 0)
    }
    pub fn create(&self, costume: &Costume) -> bool {
        self.destroy();

        let deformable = BodyDescription::new(costume).create();
        *self.deformable.borrow_mut() = deformable;

        for (accessory, id) in self.accessories.iter().zip(costume.accessories()) {
            if let Some(found) = CostumeDescriptions::required().find_accessory(id) {
                let attachment = Accessory::new();
                attachment.set(&found);
                *accessory.object_handle_base().instance.borrow_mut() =
                    attachment.attach(self.get_root().as_ref());
                let material = found.materials.borrow().first().cloned();
                if let Some(material) = material {
                    accessory.load_materials(Some(&material), None);
                }
            }
        }
        self.is_valid()
    }
    pub fn set_floor_height(&self, height: f32) {
        if let Some(deformable) = self.deformable.borrow().as_ref() {
            deformable.set_floor_height(height);
        }
    }
    pub fn set_position(&self, position: Vector) {
        if let Some(deformable) = self.deformable.borrow().as_ref() {
            deformable.set_position(position);
        }
    }
    pub fn set_orientation(&self, orientation: Matrix3) {
        if let Some(deformable) = self.deformable.borrow().as_ref() {
            deformable.set_orientation(orientation);
        }
    }
    pub fn update(&self, delta_time: f32) {
        if self.is_valid() {
            let delta_time = delta_time * self.time_scale;
            EngineHost::engine()
                .animation()
                .update_instance(self.get_root().as_ref(), delta_time);
            if let Some(root) = self.get_root() {
                root.update_joints();
            }
            if self.is_idle() {
                self.script_names
                    .borrow_mut()
                    .iter_mut()
                    .for_each(String::clear);
                self.scripts.borrow_mut().fill(None);
            }
        }
    }
    pub fn play(
        &self,
        name: Option<&str>,
        start: f32,
        transition: f32,
        scale: f32,
        options: AnimationOptions,
    ) {
        let Some(name) = name.filter(|name| !name.is_empty()) else {
            return;
        };
        let Some(slot) = self.scripts.borrow().iter().position(Option::is_none) else {
            return;
        };
        self.script_names.borrow_mut()[slot] = name.to_string();
        let set = CharacterScripts::get().load_scripts_name(Some(name));
        let deformable = self.deformable.borrow().clone();
        let script = deformable.and_then(|deformable| {
            let set = set.as_ref().map(|set| set.borrow());
            deformable.start_motion(
                set.as_deref(),
                name,
                start,
                transition,
                scale,
                1.0,
                options,
                -1.0,
            )
        });
        let started = script.is_some();
        self.scripts.borrow_mut()[slot] = script;
        if !started {
            Log::warning(&format!("failed to play character animation '{name}'"));
        }
    }
    pub fn advance(&self, time: f32) {
        let mut time = time;
        while time > 0.0 {
            let step = if time < 0.2 { time } else { 0.2 };
            self.update(step);
            time -= step;
        }
    }
}
