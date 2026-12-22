use crate::common::GameObject;
use crate::common::ReadOnlySpaceObject;
use std::rc::Rc;

pub struct CommonObjectExtensions;

fn short_type_name<T>() -> &'static str {
    let name = std::any::type_name::<T>();
    name.rsplit("::").next().unwrap_or(name)
}

impl dyn ReadOnlySpaceObject {
    pub fn require_common_object<T: GameObject>(&self) -> Rc<T> {
        self.get_common_object()
            .and_then(|object| object.downcast::<T>())
            .unwrap_or_else(|| panic!("The space object has no {}.", short_type_name::<T>()))
    }
}
