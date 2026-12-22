use std::cell::{Cell, RefCell};
use std::rc::{Rc, Weak};

use liberty_engine::mathematics::{Matrix3, Vector};

use crate::{ThornCameraProperties, ThornEntity, ThornEntityBase, ThornEntityType};

pub struct ThornCameraEntity {
    base: ThornEntityBase,
    pub properties: Cell<ThornCameraProperties>,
    pub(crate) current: Cell<ThornCameraProperties>,
    links: RefCell<Vec<Weak<ThornCameraEntity>>>,
}

impl ThornCameraEntity {
    pub fn new() -> ThornCameraEntity {
        ThornCameraEntity {
            base: ThornEntityBase::new(),
            properties: Cell::new(ThornCameraProperties {
                horizontal_fov: 60.0,
                near_plane: 0.1,
                far_plane: 100000.0,
                aspect_ratio: 4.0 / 3.0,
            }),
            current: Cell::new(ThornCameraProperties::default()),
            links: RefCell::new(Vec::new()),
        }
    }

    fn links(&self) -> Vec<Rc<ThornCameraEntity>> {
        self.links
            .borrow()
            .iter()
            .filter_map(Weak::upgrade)
            .collect()
    }

    pub(crate) fn set_properties(&self, properties: ThornCameraProperties) {
        self.current.set(properties);
        if let Some(control) = self.base.control() {
            control.set_horizontal_fov(self.current.get().horizontal_fov);
            control.set_v_to_h_aspect_ratio();
            control.set_near_plane_distance(self.current.get().near_plane);
            control.set_far_plane_distance(self.current.get().far_plane);
        }
        if self.base.entity_type.get() != ThornEntityType::Monitor {
            for link in self.links() {
                link.set_properties(self.current.get());
            }
        }
    }

    pub(crate) fn add_link(&self, entity: &Rc<ThornCameraEntity>) -> bool {
        if self
            .links
            .borrow()
            .iter()
            .any(|link| std::ptr::eq(link.as_ptr(), Rc::as_ptr(entity)))
        {
            return false;
        }
        self.links.borrow_mut().push(Rc::downgrade(entity));
        true
    }

    pub(crate) fn remove_links(&self) {
        let links = self.links();
        self.links.borrow_mut().clear();
        for link in links {
            let mut others = link.links.borrow_mut();
            if let Some(index) = others
                .iter()
                .position(|other| std::ptr::eq(other.as_ptr(), self))
            {
                others.remove(index);
            }
        }
    }

    #[cfg(feature = "testing")]
    pub fn current_for_testing(&self) -> ThornCameraProperties {
        self.current.get()
    }

    #[cfg(feature = "testing")]
    pub fn link_indices_for_testing(&self) -> Vec<i32> {
        self.links().iter().map(|link| link.base.index()).collect()
    }
}

impl Default for ThornCameraEntity {
    fn default() -> ThornCameraEntity {
        ThornCameraEntity::new()
    }
}

impl ThornEntity for ThornCameraEntity {
    fn base(&self) -> &ThornEntityBase {
        &self.base
    }

    fn initialize(&self) {
        self.current.set(self.properties.get());
    }

    fn set_position(&self, position: Vector) {
        self.base.set_position_base(position);
        if self.base.entity_type.get() != ThornEntityType::Monitor {
            for link in self.links() {
                link.set_position(position);
            }
        }
    }

    fn set_orientation(&self, orientation: Matrix3) {
        self.base.set_orientation_base(orientation);
        if self.base.entity_type.get() != ThornEntityType::Monitor {
            for link in self.links() {
                link.set_orientation(orientation);
            }
        }
    }

    fn release(&self) {
        self.remove_links();
        self.base.release_control();
    }
}
