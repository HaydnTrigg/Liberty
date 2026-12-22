use std::rc::Rc;

pub struct Required;

impl Required {
    pub fn require<T: ?Sized + 'static>(thing: Option<&Rc<T>>) -> Rc<T> {
        match thing {
            Some(thing) => thing.clone(),
            None => {
                let name = std::any::type_name::<T>();
                let name = name.rsplit("::").next().unwrap_or(name);
                panic!("There is no {name} where one is needed.")
            }
        }
    }
}
