use super::FxParticle;

pub(crate) struct FxPool<TData> {
    slots: Vec<FxParticle<TData>>,
    next: Vec<i32>,
    previous: Vec<i32>,
    used_head: i32,
    used_tail: i32,
    free_head: i32,
    free_tail: i32,
    free_count: i32,
}

impl<TData: Default> FxPool<TData> {
    pub fn new(count: i32) -> FxPool<TData> {
        if count < 0 {
            panic!("Arithmetic operation resulted in an overflow.");
        }
        let mut pool = FxPool {
            slots: Vec::with_capacity(count as usize),
            next: vec![0; count as usize],
            previous: vec![0; count as usize],
            used_head: -1,
            used_tail: -1,
            free_head: -1,
            free_tail: -1,
            free_count: 0,
        };
        for index in 0..count {
            pool.slots.push(FxParticle::new());
            push_back(
                &mut pool.next,
                &mut pool.previous,
                &mut pool.free_head,
                &mut pool.free_tail,
                index,
            );
        }
        pool.free_count = count;
        pool
    }
}

impl<TData> FxPool<TData> {
    pub fn free_count(&self) -> i32 {
        self.free_count
    }

    pub fn oldest(&self) -> Option<i32> {
        if self.used_head >= 0 {
            Some(self.used_head)
        } else {
            None
        }
    }

    pub fn particle(&self, slot: i32) -> &FxParticle<TData> {
        &self.slots[slot as usize]
    }

    pub fn particle_mut(&mut self, slot: i32) -> &mut FxParticle<TData> {
        &mut self.slots[slot as usize]
    }

    pub fn allocate(&mut self) -> i32 {
        let index = self.free_head;
        self.free_count -= 1;
        unlink(
            &mut self.next,
            &mut self.previous,
            &mut self.free_head,
            &mut self.free_tail,
            index,
        );
        push_back(
            &mut self.next,
            &mut self.previous,
            &mut self.used_head,
            &mut self.used_tail,
            index,
        );
        index
    }

    pub fn free(&mut self, slot: i32) {
        unlink(
            &mut self.next,
            &mut self.previous,
            &mut self.used_head,
            &mut self.used_tail,
            slot,
        );
        push_back(
            &mut self.next,
            &mut self.previous,
            &mut self.free_head,
            &mut self.free_tail,
            slot,
        );
        self.free_count += 1;
    }
}

fn push_back(next: &mut [i32], previous: &mut [i32], head: &mut i32, tail: &mut i32, index: i32) {
    next[index as usize] = -1;
    previous[index as usize] = *tail;
    if *tail >= 0 {
        next[*tail as usize] = index;
    } else {
        *head = index;
    }
    *tail = index;
}

fn unlink(next: &mut [i32], previous: &mut [i32], head: &mut i32, tail: &mut i32, index: i32) {
    let slot = index as usize;
    if previous[slot] >= 0 {
        next[previous[slot] as usize] = next[slot];
    } else {
        *head = next[slot];
    }
    if next[slot] >= 0 {
        previous[next[slot] as usize] = previous[slot];
    } else {
        *tail = previous[slot];
    }
    next[slot] = -1;
    previous[slot] = -1;
}
