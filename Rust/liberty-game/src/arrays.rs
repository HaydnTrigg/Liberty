pub struct Arrays;

impl Arrays {
    pub fn defaults<T: Default>(count: i32) -> Vec<T> {
        let mut items = Vec::with_capacity(count.max(0) as usize);
        for _ in 0..count {
            items.push(T::default());
        }
        items
    }

    pub fn new_make<T>(count: i32, make: &mut dyn FnMut() -> T) -> Vec<T> {
        let mut items = Vec::with_capacity(count.max(0) as usize);
        for _ in 0..count {
            items.push(make());
        }
        items
    }

    pub fn text(count: i32) -> Vec<String> {
        Arrays::filled(count, &String::new())
    }

    pub fn filled<T: Clone>(count: i32, value: &T) -> Vec<T> {
        vec![value.clone(); count.max(0) as usize]
    }

    pub fn jagged<T: Default + Clone>(rows: i32, columns: i32) -> Vec<Vec<T>> {
        let mut items = Vec::with_capacity(rows.max(0) as usize);
        for _ in 0..rows {
            items.push(vec![T::default(); columns.max(0) as usize]);
        }
        items
    }
}
