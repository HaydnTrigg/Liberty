use crate::bases::ClientObjectsTrait;
use crate::bases::DealerShipDescription;
use crate::bases::RoomObject;
use crate::bases::RoomShips;
use crate::bases::SupportObject;
use crate::bases::SupportObjectBase;
use crate::bases::support_object_delete;
use crate::common::ArchetypeClientRoot;
use crate::common::ModelLoader;
use crate::screens::ShipEquipmentModels;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::scene::EngineInstance;
use liberty_game::common::ArchetypeRoot;
use liberty_game::common::Csys;
use liberty_game::common::ThornRenderType;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct DealerShipObject {
    pub this: Weak<Self>,
    pub base: SupportObjectBase,
    pub instance: RefCell<Option<Rc<EngineInstance>>>,
    pub casts_shadow: Cell<bool>,
    pub equipment: Rc<ShipEquipmentModels>,
}

impl DealerShipObject {
    pub fn new(room: Option<&Rc<RoomObject>>, description: &Rc<DealerShipDescription>) -> Rc<Self> {
        let ship = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: SupportObjectBase::new(room.cloned()),
            instance: RefCell::new(None),
            casts_shadow: Cell::new(false),
            equipment: ShipEquipmentModels::new(),
        });
        SupportObjectBase::register(ship.support_object_rc());
        ship.equipment.initialize();
        ship.init(description);
        ship
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn init(&self, description: &Rc<DealerShipDescription>) {
        self.casts_shadow.set(description.casts_shadow);
        self.set_floor_height(description.floor_height - 1.6);
        let ship: Rc<dyn ArchetypeRoot> = description.ship.clone();
        let root = ship.require_client_object::<dyn ArchetypeClientRoot>();
        let libraries = root
            .archetype_client_root_base()
            .material_libraries
            .borrow()
            .clone();
        let mut materials = self.base.materials.take();
        let (instance, engine_archetype) = ModelLoader::load_instance_archetype(
            Some(
                &ship
                    .archetype_root_base()
                    .archetype_file
                    .borrow()
                    .get_string(),
            ),
            None,
            Some(&libraries),
            Some(&mut materials),
        );
        *self.base.materials.borrow_mut() = materials;
        *self.instance.borrow_mut() = instance.clone();
        if let Some(instance) = instance {
            let csys = Csys::new();
            csys.initialize(description.position, description.orientation);
            RoomShips::mount_instance(&instance, &csys);
            self.base.envmap.set(
                !root
                    .archetype_client_root_base()
                    .envmap_material
                    .borrow()
                    .value
                    .is_empty(),
            );
            self.equipment.load(Some(&instance));
            self.equipment.attach(&description.equipment);
        }
        self.base.light_group.set(3);
        self.base.sort_group.set(0);
        self.base.render_type.set(ThornRenderType::Model);
        SupportObjectBase::apply_lods(&root, engine_archetype.as_ref());
    }
}

impl SupportObject for DealerShipObject {
    fn support_object_base(&self) -> &SupportObjectBase {
        &self.base
    }
    fn support_object_rc(&self) -> Rc<dyn SupportObject> {
        self.rc()
    }
    fn is_ambient_lit(&self) -> bool {
        false
    }
    fn update(&self, _elapsed: f64) {
        let instance = self.get_instance();
        if let Some(instance) = instance {
            instance.update_joints();
        }
    }
    fn get_instance(&self) -> Option<Rc<EngineInstance>> {
        self.instance.borrow().clone()
    }
    fn draw(&self, _camera: &Rc<dyn IRenderCamera>) {
        if self.casts_shadow.get() {
            self.required_owner_room().draw_shadow(
                self.get_instance().as_ref(),
                self.get_floor_height(),
                false,
            );
        }
        self.required_owner_room()
            .draw_object(&self.support_object_rc());
    }
    fn delete(&self) {
        self.equipment.release();
        if let Some(instance) = self.get_instance() {
            instance.destroy();
        }
        self.equipment.delete();
        support_object_delete(self);
    }
}
