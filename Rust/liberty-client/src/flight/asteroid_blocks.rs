use std::collections::HashMap;

use glam::{IVec3, Quat, Vec3};

/** A block of an asteroid field that has asteroids in it. */
#[derive(Clone, Copy, Debug)]
pub struct AsteroidBlock {
    pub center: Vec3,
    pub rotation: Quat,
}

/** The blocks of an asteroid field around the camera, kept in groups so that they are not looked up every frame. */
#[derive(Default)]
pub struct AsteroidBlocks {
    groups: HashMap<IVec3, Vec<AsteroidBlock>>,
    /** Groups that still have to be looked up, nearest first. */
    missing: Vec<IVec3>,
    /** The group the camera is in, and how far away blocks are needed. */
    around: Option<(IVec3, f32)>,
}

impl AsteroidBlocks {
    /** The number of blocks along each side of a group. */
    const SIDE: i32 = 4;
    /** How many groups outside the view are looked up per frame. */
    const UNSEEN_PER_FRAME: usize = 16;

    pub fn clear(&mut self) {
        *self = Self::default();
    }

    fn center(group: IVec3, block_size: f32) -> Vec3 {
        (group.as_vec3() + 0.5) * block_size * Self::SIDE as f32
    }

    /** How far the blocks of a group reach from its center. */
    fn radius(block_size: f32, block_radius: f32) -> f32 {
        (Self::SIDE - 1) as f32 * block_size * 0.5 * 3.0f32.sqrt() + block_radius
    }

    /** Looks up the blocks that come into reach, right away if they are in view and a few per frame otherwise.
    `is_seen` checks a sphere against the view, and `find` returns the block at a position if there is one. */
    pub fn follow(
        &mut self,
        position: Vec3,
        reach: f32,
        block_size: f32,
        block_radius: f32,
        is_seen: impl Fn(Vec3, f32) -> bool,
        find: impl Fn(Vec3) -> Option<AsteroidBlock>,
    ) {
        let size = block_size * Self::SIDE as f32;
        let here = (position / size).floor().as_ivec3();
        // Keep the longest reach, so that zooming out again does not have to look up everything.
        let reach = self.around.map_or(reach, |(_, known)| known.max(reach));
        if self.around != Some((here, reach)) {
            self.around = Some((here, reach));
            // One more, because the camera can be anywhere in its group.
            let steps = (reach / size).ceil() as i32 + 1;
            let is_near = |group: IVec3| {
                let gap = ((group - here).abs() - IVec3::ONE).max(IVec3::ZERO);
                gap.as_vec3().length() * size <= reach
            };
            self.groups.retain(|&group, _| is_near(group));
            self.missing.clear();
            for x in -steps..=steps {
                for y in -steps..=steps {
                    for z in -steps..=steps {
                        let group = here + IVec3::new(x, y, z);
                        if is_near(group) && !self.groups.contains_key(&group) {
                            self.missing.push(group);
                        }
                    }
                }
            }
            self.missing
                .sort_by_key(|&group| (group - here).length_squared());
        }
        let radius = Self::radius(block_size, block_radius);
        let mut unseen = 0;
        let (now, later) = std::mem::take(&mut self.missing)
            .into_iter()
            .partition(|&group| {
                let is_now = is_seen(Self::center(group, block_size), radius);
                unseen += usize::from(!is_now);
                is_now || unseen <= Self::UNSEEN_PER_FRAME
            });
        self.missing = later;
        let now: Vec<IVec3> = now;
        for group in now {
            let blocks = (0..Self::SIDE.pow(3))
                .map(|index| {
                    let offset = IVec3::new(
                        index % Self::SIDE,
                        index / Self::SIDE % Self::SIDE,
                        index / Self::SIDE.pow(2),
                    );
                    (group * Self::SIDE + offset).as_vec3() + 0.5
                })
                .filter_map(|center| find(center * block_size))
                .collect();
            self.groups.insert(group, blocks);
        }
    }

    /** The blocks of all groups in view, nearest group first. */
    pub fn seen(
        &self,
        position: Vec3,
        block_size: f32,
        block_radius: f32,
        is_seen: impl Fn(Vec3, f32) -> bool,
    ) -> impl Iterator<Item = &AsteroidBlock> {
        let radius = Self::radius(block_size, block_radius);
        let mut seen: Vec<(f32, &Vec<AsteroidBlock>)> = self
            .groups
            .iter()
            .filter(|(_, blocks)| !blocks.is_empty())
            .map(|(&group, blocks)| (Self::center(group, block_size), blocks))
            .filter(|&(center, _)| is_seen(center, radius))
            .map(|(center, blocks)| (center.distance_squared(position), blocks))
            .collect();
        seen.sort_by(|(first, _), (second, _)| first.total_cmp(second));
        seen.into_iter().flat_map(|(_, blocks)| blocks)
    }
}

#[cfg(test)]
mod tests {
    use super::{AsteroidBlock, AsteroidBlocks};
    use glam::{Quat, Vec3};

    const SIZE: f32 = 400.0;

    fn every_block(center: Vec3) -> Option<AsteroidBlock> {
        Some(AsteroidBlock {
            center,
            rotation: Quat::IDENTITY,
        })
    }

    fn centers(blocks: &AsteroidBlocks) -> Vec<[i32; 3]> {
        let mut centers: Vec<[i32; 3]> = blocks
            .seen(Vec3::ZERO, SIZE, SIZE, |_, _| true)
            .map(|block| block.center.as_ivec3().to_array())
            .collect();
        centers.sort_unstable();
        centers
    }

    #[test]
    fn all_blocks_in_reach_are_there_once() {
        let mut blocks = AsteroidBlocks::default();
        let position = Vec3::new(-900.0, 130.0, 5000.0);
        blocks.follow(position, 2000.0, SIZE, SIZE, |_, _| true, every_block);
        let found = centers(&blocks);
        let mut once = found.clone();
        once.dedup();
        assert_eq!(found.len(), once.len());
        for x in -20..20 {
            for y in -20..20 {
                for z in -5..30 {
                    let center = (Vec3::new(x as f32, y as f32, z as f32) + 0.5) * SIZE;
                    if center.distance(position) <= 2000.0 {
                        let center = center.as_ivec3().to_array();
                        assert!(found.binary_search(&center).is_ok(), "{center:?}");
                    }
                }
            }
        }
    }

    #[test]
    fn flying_finds_the_same_as_jumping() {
        let (mut flown, mut jumped) = (AsteroidBlocks::default(), AsteroidBlocks::default());
        for step in 0..200 {
            let position = Vec3::new(step as f32 * 60.0, step as f32 * -25.0, 0.0);
            flown.follow(position, 1500.0, SIZE, SIZE, |_, _| false, every_block);
        }
        let position = Vec3::new(199.0 * 60.0, 199.0 * -25.0, 0.0);
        jumped.follow(position, 1500.0, SIZE, SIZE, |_, _| true, every_block);
        assert_eq!(centers(&flown), centers(&jumped));
    }

    #[test]
    fn zooming_in_forgets_nothing() {
        let mut blocks = AsteroidBlocks::default();
        blocks.follow(Vec3::ZERO, 3000.0, SIZE, SIZE, |_, _| true, every_block);
        let found = centers(&blocks);
        blocks.follow(Vec3::ZERO, 1500.0, SIZE, SIZE, |_, _| true, every_block);
        assert_eq!(centers(&blocks), found);
    }

    #[test]
    fn what_is_seen_is_there_at_once() {
        let mut blocks = AsteroidBlocks::default();
        let is_seen = |center: Vec3, radius: f32| center.x > 4000.0 - radius;
        blocks.follow(Vec3::ZERO, 6000.0, SIZE, SIZE, is_seen, every_block);
        assert!(!blocks.missing.is_empty());
        let found = centers(&blocks);
        for x in 10..15 {
            for y in -5..5 {
                let center = (Vec3::new(x as f32, y as f32, 0.0) + 0.5) * SIZE;
                if center.length() <= 6000.0 {
                    let center = center.as_ivec3().to_array();
                    assert!(found.binary_search(&center).is_ok(), "{center:?}");
                }
            }
        }
    }
}
