use liberty_platform::DotNetRandom;
use std::cell::RefCell;

thread_local! {
    static GAME_RANDOM_GENERATOR: RefCell<Option<DotNetRandom>> = const { RefCell::new(None) };
}

pub struct GameRandom;

impl GameRandom {
    fn with_generator<R>(f: impl FnOnce(&mut DotNetRandom) -> R) -> R {
        GAME_RANDOM_GENERATOR.with(|cell| {
            let mut generator = cell.borrow_mut();
            f(generator.get_or_insert_with(|| DotNetRandom::new(1)))
        })
    }

    pub fn seed(seed: i32) {
        GAME_RANDOM_GENERATOR.with(|cell| *cell.borrow_mut() = Some(DotNetRandom::new(seed)));
    }

    pub fn next(count: i32) -> i32 {
        GameRandom::with_generator(|generator| generator.next_max(count))
    }

    pub fn next_minimum_limit(minimum: i32, limit: i32) -> i32 {
        GameRandom::with_generator(|generator| generator.next_range(minimum, limit))
    }

    pub fn next_single() -> f32 {
        GameRandom::with_generator(|generator| generator.next_single())
    }

    pub fn next_single_minimum_limit(minimum: f32, limit: f32) -> f32 {
        minimum
            + (limit - minimum) * GameRandom::with_generator(|generator| generator.next_single())
    }

    pub fn fraction() -> f64 {
        GameRandom::next_single() as f64
    }

    pub fn chance(chance: f32) -> bool {
        GameRandom::next_single() < chance
    }

    pub fn between(minimum: f32, maximum: f32) -> f32 {
        GameRandom::next_single_minimum_limit(minimum, maximum)
    }

    pub fn index_up_to(maximum: i32) -> i32 {
        if maximum == 0 {
            0
        } else {
            GameRandom::next(maximum.wrapping_add(1))
        }
    }

    pub fn index(count: i32) -> i32 {
        GameRandom::next(count)
    }

    pub fn range(minimum: i32, maximum: i32) -> u32 {
        let count = maximum.wrapping_sub(minimum).wrapping_add(1);
        minimum.wrapping_add(if count >= 0 {
            GameRandom::next(count)
        } else {
            GameRandom::next(count.wrapping_neg()).wrapping_neg()
        }) as u32
    }

    pub fn element_index<T>(list: &[T]) -> i32 {
        if list.is_empty() {
            -1
        } else {
            GameRandom::index_up_to(list.len() as i32 - 1)
        }
    }
}
