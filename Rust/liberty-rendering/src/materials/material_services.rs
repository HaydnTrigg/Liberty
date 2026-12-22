use std::cell::RefCell;
use std::rc::{Rc, Weak};

use liberty_graphics::RenderPipelineRef;
use liberty_graphics::textures::TextureLibraryRef;

use crate::materials::appearance::AppearanceRenderer;
use crate::materials::{MaterialAnimation, MaterialLibrary};

pub struct MaterialServices {
    pipeline: RenderPipelineRef,
    textures: TextureLibraryRef,
    library: Weak<MaterialLibrary>,
    instances: RefCell<Option<Weak<AppearanceRenderer>>>,
    animations: RefCell<Option<Rc<MaterialAnimation>>>,
}

impl MaterialServices {
    pub fn new(
        pipeline: RenderPipelineRef,
        textures: TextureLibraryRef,
        library: Weak<MaterialLibrary>,
    ) -> MaterialServices {
        MaterialServices {
            pipeline,
            textures,
            library,
            instances: RefCell::new(None),
            animations: RefCell::new(None),
        }
    }

    pub fn pipeline(&self) -> &RenderPipelineRef {
        &self.pipeline
    }

    pub fn textures(&self) -> &TextureLibraryRef {
        &self.textures
    }

    pub fn library(&self) -> Rc<MaterialLibrary> {
        self.library
            .upgrade()
            .unwrap_or_else(|| panic!("The material library is gone."))
    }

    pub fn instances(&self) -> Option<Rc<AppearanceRenderer>> {
        self.instances
            .borrow()
            .as_ref()
            .and_then(|instances| instances.upgrade())
    }

    pub fn set_instances(&self, value: Option<&Rc<AppearanceRenderer>>) {
        *self.instances.borrow_mut() = value.map(Rc::downgrade);
    }

    pub fn animations(&self) -> Option<Rc<MaterialAnimation>> {
        self.animations.borrow().clone()
    }

    pub fn set_animations(&self, value: Option<Rc<MaterialAnimation>>) {
        *self.animations.borrow_mut() = value;
    }
}
