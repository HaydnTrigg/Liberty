use liberty_platform::eq_ignore_case;
use std::rc::Rc;
use std::rc::Weak;

pub struct NameValue<T> {
    pub this: Weak<Self>,
    pub name: Option<String>,
    pub value: T,
}

impl<T: Copy + 'static> NameValue<T> {
    pub fn new(name: Option<&str>, value: T) -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            name: name.map(str::to_string),
            value,
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn find(table: &[Rc<NameValue<T>>], key: Option<&str>, result: &mut T) -> bool {
        for entry in table {
            if let Some(name) = &entry.name
                && key.is_some_and(|key| eq_ignore_case(key, name))
            {
                *result = entry.value;
                return true;
            }
        }
        false
    }
}
