use std::marker::PhantomData;

pub struct ListPool<T>(PhantomData<T>);

impl<T> ListPool<T> {
    pub fn rent() -> Vec<T> {
        Vec::new()
    }

    pub fn return_list(list: Vec<T>) {
        drop(list);
    }
}
