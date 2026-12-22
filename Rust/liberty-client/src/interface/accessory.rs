use crate::common::ModelLoader;
use liberty_engine::components::EngineHost;
use liberty_engine::scene::EngineInstance;
use liberty_engine::scene::HardpointConnectResult;
use liberty_engine::scene::PartName;
use liberty_game::common::AccessoryDescription;
use liberty_game::common::Hierarchy;
use liberty_platform::Log;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct Accessory {
    pub this: Weak<Self>,
    pub mesh: RefCell<String>,
    pub accessory_hardpoint: RefCell<String>,
    pub character_hardpoint: RefCell<String>,
}

impl Accessory {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            mesh: RefCell::new("".to_string()),
            accessory_hardpoint: RefCell::new("".to_string()),
            character_hardpoint: RefCell::new("".to_string()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn set(&self, source: &Rc<AccessoryDescription>) {
        *self.mesh.borrow_mut() = source.get_mesh().unwrap_or_default();
        *self.character_hardpoint.borrow_mut() = source.character_hardpoint.borrow().clone();
        *self.accessory_hardpoint.borrow_mut() = source.accessory_hardpoint.borrow().clone();
    }
    pub fn attach(&self, root: Option<&Rc<EngineInstance>>) -> Option<Rc<EngineInstance>> {
        let mesh = self.mesh.borrow();
        let character_hardpoint = self.character_hardpoint.borrow();
        let accessory_hardpoint = self.accessory_hardpoint.borrow();
        let instance = ModelLoader::load_instance(Some(&mesh), None, None, None);
        let mut part = None;
        let connected = Hierarchy::find_hardpoint(root, Some(&character_hardpoint), &mut part)
            && EngineHost::engine().hardpoints().connect(
                part.as_ref(),
                &PartName::from_name(&character_hardpoint),
                instance.as_ref(),
                &PartName::from_name(&accessory_hardpoint),
            ) == HardpointConnectResult::Ok;
        if !connected {
            Log::warning(&format!(
                "Accessory - connection failed! ({mesh})  acc_hp='{accessory_hardpoint}'  obj_hp='{character_hardpoint}'"
            ));
        }
        instance
    }
}
