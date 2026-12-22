use std::cell::RefCell;
use std::rc::Rc;

type IsAlive = Box<dyn Fn() -> bool>;

thread_local! {
    static SESSION_LEAKS_HELD: RefCell<Vec<(String, IsAlive)>> = const { RefCell::new(Vec::new()) };
}

pub struct SessionLeaks;

impl SessionLeaks {
    const SHOWN: usize = 20;
    pub fn hold<'a, T: ?Sized + 'static>(name: &str, objects: impl IntoIterator<Item = &'a Rc<T>>) {
        SESSION_LEAKS_HELD.with(|held| {
            let mut held = held.borrow_mut();
            for (index, object) in objects.into_iter().enumerate() {
                let object = Rc::downgrade(object);
                held.push((
                    format!("{name}[{index}]"),
                    Box::new(move || object.strong_count() != 0),
                ));
            }
        });
    }
    pub fn check() -> Result<usize, Vec<String>> {
        let held = SESSION_LEAKS_HELD.with(|held| std::mem::take(&mut *held.borrow_mut()));
        let count = held.len();
        let alive: Vec<String> = held
            .into_iter()
            .filter(|(_, is_alive)| is_alive())
            .map(|(name, _)| name)
            .collect();
        if alive.is_empty() {
            Ok(count)
        } else {
            Err(alive)
        }
    }
    pub fn shown(alive: &[String]) -> String {
        alive[..alive.len().min(Self::SHOWN)].join(", ")
    }
}
