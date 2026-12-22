use std::any::Any;
use std::cell::{Cell, OnceCell, RefCell};
use std::rc::{Rc, Weak};

use liberty_engine::mathematics::Transform;
use liberty_platform::Log;

use super::{
    AlchemyRenderer, FxAppearance, FxEmitter, FxField, FxNodeProperties, FxNodePropertiesBase,
    FxSphere, FxTransformSelector,
};

pub type FxNodeRef = Rc<FxNode>;

pub(crate) enum FxNodeKind {
    Node,
    Emitter(FxEmitter),
    Field(FxField),
    Appearance(FxAppearance),
}

pub struct FxNode {
    self_ref: Weak<FxNode>,
    references: Cell<i32>,
    renderer: OnceCell<Weak<AlchemyRenderer>>,
    pub(crate) expired: Cell<bool>,
    local_set: Cell<bool>,
    world_set: Cell<bool>,
    pub(crate) parent: RefCell<Weak<FxNode>>,
    pub(crate) first_child: RefCell<Option<FxNodeRef>>,
    pub(crate) previous_sibling: RefCell<Weak<FxNode>>,
    pub(crate) next_sibling: RefCell<Option<FxNodeRef>>,
    pub(crate) local: Cell<Transform>,
    pub(crate) world: Cell<Transform>,
    pub(crate) age: Cell<f32>,
    pub(crate) life_span: Cell<f32>,
    pub(crate) parameter: Cell<f32>,
    pub(crate) intensity: Cell<f32>,
    is_detached: Cell<bool>,
    properties: OnceCell<Rc<dyn FxNodeProperties>>,
    pub(crate) kind: FxNodeKind,
}

impl FxNode {
    pub(crate) fn new(kind: FxNodeKind) -> FxNodeRef {
        Rc::new_cyclic(|weak| FxNode {
            self_ref: weak.clone(),
            references: Cell::new(1),
            renderer: OnceCell::new(),
            expired: Cell::new(false),
            local_set: Cell::new(false),
            world_set: Cell::new(false),
            parent: RefCell::new(Weak::new()),
            first_child: RefCell::new(None),
            previous_sibling: RefCell::new(Weak::new()),
            next_sibling: RefCell::new(None),
            local: Cell::new(Transform::identity()),
            world: Cell::new(Transform::identity()),
            age: Cell::new(0.0),
            life_span: Cell::new(100.0),
            parameter: Cell::new(0.0),
            intensity: Cell::new(1.0),
            is_detached: Cell::new(false),
            properties: OnceCell::new(),
            kind,
        })
    }

    pub(crate) fn self_rc(&self) -> FxNodeRef {
        self.self_ref
            .upgrade()
            .unwrap_or_else(|| panic!("The node is not initialized."))
    }

    pub(crate) fn renderer(&self) -> Rc<AlchemyRenderer> {
        self.renderer
            .get()
            .and_then(Weak::upgrade)
            .unwrap_or_else(|| panic!("The node is not initialized."))
    }

    fn renderer_weak(&self) -> Weak<AlchemyRenderer> {
        self.renderer
            .get()
            .cloned()
            .unwrap_or_else(|| panic!("The node is not initialized."))
    }

    pub fn class_id(&self) -> i32 {
        match &self.kind {
            FxNodeKind::Node => 400,
            FxNodeKind::Emitter(_) => FxEmitter::CLASS_ID,
            FxNodeKind::Field(_) => FxField::CLASS_ID,
            FxNodeKind::Appearance(_) => FxAppearance::CLASS_ID,
        }
    }

    pub fn class_name(&self) -> Option<String> {
        self.properties().node().class_name.borrow().clone()
    }

    pub fn name(&self) -> Option<String> {
        self.properties().node().name()
    }

    pub fn is_detached(&self) -> bool {
        self.is_detached.get()
    }

    pub(crate) fn type_name(&self) -> &'static str {
        match &self.kind {
            FxNodeKind::Node => "Liberty.Rendering.Alchemy.FxNode",
            FxNodeKind::Emitter(emitter) => emitter.type_name(),
            FxNodeKind::Field(field) => field.type_name(),
            FxNodeKind::Appearance(appearance) => appearance.type_name(),
        }
    }

    pub(crate) fn properties(&self) -> &dyn FxNodeProperties {
        self.properties
            .get()
            .unwrap_or_else(|| panic!("The node is not initialized."))
            .as_ref()
    }

    pub(crate) fn properties_as<T: FxNodeProperties>(&self) -> &T {
        let properties = self.properties();
        (properties as &dyn Any)
            .downcast_ref::<T>()
            .unwrap_or_else(|| panic!("Unable to cast the properties of {}.", self.type_name()))
    }

    pub(crate) fn as_emitter(&self) -> Option<&FxEmitter> {
        match &self.kind {
            FxNodeKind::Emitter(emitter) => Some(emitter),
            _ => None,
        }
    }

    pub(crate) fn as_field(&self) -> Option<&FxField> {
        match &self.kind {
            FxNodeKind::Field(field) => Some(field),
            _ => None,
        }
    }

    pub(crate) fn as_appearance(&self) -> Option<&FxAppearance> {
        match &self.kind {
            FxNodeKind::Appearance(appearance) => Some(appearance),
            _ => None,
        }
    }

    pub(crate) fn field(&self) -> &FxField {
        self.as_field().unwrap_or_else(|| {
            panic!(
                "Unable to cast object of type '{}' to type 'Liberty.Rendering.Alchemy.FxField'.",
                self.type_name()
            )
        })
    }

    pub(crate) fn appearance(&self) -> &FxAppearance {
        self.as_appearance().unwrap_or_else(|| panic!("Unable to cast object of type '{}' to type 'Liberty.Rendering.Alchemy.FxAppearance'.", self.type_name()))
    }

    fn create_properties(&self) -> Rc<dyn FxNodeProperties> {
        match &self.kind {
            FxNodeKind::Node => Rc::new(FxNodePropertiesBase::new()),
            FxNodeKind::Emitter(emitter) => emitter.create_properties(),
            FxNodeKind::Field(field) => field.create_properties(),
            FxNodeKind::Appearance(appearance) => appearance.create_properties(),
        }
    }

    pub(crate) fn initialize(&self, owner: Weak<AlchemyRenderer>, class_name: Option<&str>) {
        let _ = self.renderer.set(owner);
        let _ = self.properties.set(self.create_properties());
        let properties = self.properties();
        match class_name {
            None => Log::warning("you should set DACOMDESC for create FxNode\n"),
            Some(class_name) => {
                *properties.node().class_name.borrow_mut() = Some(class_name.to_string())
            }
        }
        self.life_span.set(properties.node().life_span.get());
    }

    pub(crate) fn clone_node(&self) -> FxNodeRef {
        match &self.kind {
            FxNodeKind::Node => {
                let node = FxNode::new(FxNodeKind::Node);
                self.clone_into(&node);
                node
            }
            FxNodeKind::Emitter(emitter) => {
                let node = FxNode::new(FxNodeKind::Emitter(emitter.clone_emitter()));
                self.clone_into(&node);
                node
            }
            FxNodeKind::Field(field) => {
                let node = FxNode::new(FxNodeKind::Field(field.clone_field()));
                self.clone_into(&node);
                node
            }
            FxNodeKind::Appearance(appearance) => appearance.clone_appearance(self),
        }
    }

    pub(crate) fn clone_into(&self, node: &FxNode) {
        let _ = node.renderer.set(self.renderer_weak());
        let properties = self
            .properties
            .get()
            .cloned()
            .unwrap_or_else(|| panic!("The node is not initialized."));
        let _ = node.properties.set(properties);
        node.life_span.set(self.properties().node().life_span.get());
    }

    pub(crate) fn add_reference(&self) {
        self.references.set(self.references.get().wrapping_add(1));
    }

    pub fn release(&self) {
        let references = self.references.get().wrapping_sub(1);
        self.references.set(references);
        if references == 0 {
            self.destroy();
        }
    }

    fn destroy(&self) {
        match &self.kind {
            FxNodeKind::Node | FxNodeKind::Field(_) => {}
            FxNodeKind::Emitter(emitter) => emitter.destroy(),
            FxNodeKind::Appearance(appearance) => appearance.destroy(self),
        }
    }

    pub(crate) fn advance(&self, seconds: f32) {
        self.age.set(self.age.get() + seconds);
        if self.age.get() > self.life_span.get() {
            self.expired.set(true);
        }
    }

    pub fn update_transform(&self, parent_transform: &Transform) {
        match &self.kind {
            FxNodeKind::Appearance(appearance) => {
                appearance.update_transform(self, parent_transform)
            }
            _ => self.update_transform_base(parent_transform),
        }
    }

    pub(crate) fn update_transform_base(&self, parent_transform: &Transform) {
        if self.world_set.get() {
            self.world_set.set(false);
            return;
        }
        let transform = &self.properties().node().transform;
        let animated = !transform.is_identity();
        if self.local_set.get() {
            if !animated {
                self.world.set(*parent_transform * self.local.get());
            } else {
                let animation = transform.sample(self.parameter.get(), self.age.get());
                self.world.set(*parent_transform * self.local.get());
                self.world.set(self.world.get() * animation);
            }
        } else if !animated {
            self.local.set(Transform::identity());
            self.world.set(*parent_transform);
        } else {
            self.local
                .set(transform.sample(self.parameter.get(), self.age.get()));
            self.world.set(*parent_transform * self.local.get());
        }
    }

    pub fn update(&self, seconds: f32) {
        match &self.kind {
            FxNodeKind::Node => self.advance(seconds),
            FxNodeKind::Emitter(emitter) => emitter.update(self, seconds),
            FxNodeKind::Field(field) => field.update(self, seconds),
            FxNodeKind::Appearance(appearance) => appearance.update(self, seconds),
        }
    }

    pub fn draw(&self) {
        if let FxNodeKind::Appearance(appearance) = &self.kind {
            appearance.draw(self);
        }
    }

    pub fn detach(&self) {
        match &self.kind {
            FxNodeKind::Emitter(emitter) => emitter.detach(self),
            _ => self.detach_base(),
        }
    }

    pub(crate) fn detach_base(&self) {
        self.is_detached.set(true);
    }

    pub fn set_transform(&self, selector: FxTransformSelector, transform: &Transform) {
        if selector == FxTransformSelector::World {
            self.world.set(*transform);
            self.world_set.set(true);
        } else {
            self.local.set(*transform);
            self.local_set.set(true);
        }
    }

    pub fn get_relative_transform(&self, reference: &FxNode) -> Transform {
        reference.world.get().general_inverse() * self.world.get()
    }

    pub fn set_parameter(&self, value: f32) {
        match &self.kind {
            FxNodeKind::Appearance(appearance) => appearance.set_parameter(self, value),
            _ => self.parameter.set(value),
        }
    }

    pub fn set_intensity(&self, value: f32) {
        match &self.kind {
            FxNodeKind::Appearance(appearance) => appearance.set_intensity(self, value),
            _ => self.intensity.set(value),
        }
    }

    pub fn get_bounding_sphere(&self) -> Option<FxSphere> {
        match &self.kind {
            FxNodeKind::Appearance(appearance) => appearance.get_bounding_sphere(self),
            _ => None,
        }
    }

    pub(crate) fn erase_particle(&self, slot: i32) -> Option<i32> {
        self.appearance().erase_particle(self, slot)
    }
}

impl Drop for FxNode {
    fn drop(&mut self) {
        let mut next = self.next_sibling.get_mut().take();
        while let Some(node) = next {
            next = match Rc::try_unwrap(node) {
                Ok(mut node) => node.next_sibling.get_mut().take(),
                Err(_) => None,
            };
        }
    }
}
