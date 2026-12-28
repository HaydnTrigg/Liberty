use std::cell::Cell;

thread_local! {
    static SIDE_CURRENT: Cell<Side> = const { Cell::new(Side::Client) };
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Side {
    Client,
    Server,
}

pub type PerSide<T> = [T; Side::COUNT];

impl Side {
    pub const COUNT: usize = 2;
    pub fn current() -> Side {
        SIDE_CURRENT.with(Cell::get)
    }
    pub fn run<R>(self, f: impl FnOnce() -> R) -> R {
        let previous = SIDE_CURRENT.with(|cell| cell.replace(self));
        let result = f();
        SIDE_CURRENT.with(|cell| cell.set(previous));
        result
    }
    pub fn pick<T>(sides: &PerSide<T>) -> &T {
        &sides[Self::current() as usize]
    }
}
