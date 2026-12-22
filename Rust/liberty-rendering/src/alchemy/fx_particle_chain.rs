use std::cell::Cell;

use super::FxPool;

pub(crate) struct FxParticleChain {
    head: Cell<Option<i32>>,
    tail: Cell<Option<i32>>,
}

impl FxParticleChain {
    pub fn new() -> FxParticleChain {
        FxParticleChain {
            head: Cell::new(None),
            tail: Cell::new(None),
        }
    }

    pub fn head(&self) -> Option<i32> {
        self.head.get()
    }

    pub fn tail(&self) -> Option<i32> {
        self.tail.get()
    }

    pub fn push_back<TData>(&self, pool: &mut FxPool<TData>, particle: i32) {
        let tail = self.tail.get();
        {
            let entry = pool.particle_mut(particle);
            entry.next = None;
            entry.previous = tail;
        }
        match tail {
            Some(tail) => pool.particle_mut(tail).next = Some(particle),
            None => self.head.set(Some(particle)),
        }
        self.tail.set(Some(particle));
    }

    pub fn push_front<TData>(&self, pool: &mut FxPool<TData>, particle: i32) {
        let head = self.head.get();
        {
            let entry = pool.particle_mut(particle);
            entry.previous = None;
            entry.next = head;
        }
        match head {
            Some(head) => pool.particle_mut(head).previous = Some(particle),
            None => self.tail.set(Some(particle)),
        }
        self.head.set(Some(particle));
    }

    pub fn unlink<TData>(&self, pool: &mut FxPool<TData>, particle: i32) -> Option<i32> {
        let (following, previous) = {
            let entry = pool.particle(particle);
            (entry.next, entry.previous)
        };
        match previous {
            Some(previous) => pool.particle_mut(previous).next = following,
            None => self.head.set(following),
        }
        match following {
            Some(following) => pool.particle_mut(following).previous = previous,
            None => self.tail.set(previous),
        }
        let entry = pool.particle_mut(particle);
        entry.previous = None;
        entry.next = None;
        following
    }
}
