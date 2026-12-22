use std::cell::RefCell;
use std::collections::BTreeMap;
use std::rc::{Rc, Weak};

use bytemuck::Pod;
use liberty_files::utf::UtfEntry;
use liberty_platform::DacomCrc;

use crate::materials::{
    MaterialAnimationData, MaterialAnimationDelta, MaterialAnimationInstance, MaterialAnimationKey,
};

pub struct MaterialAnimation {
    self_ref: Weak<MaterialAnimation>,
    animations: RefCell<BTreeMap<u32, Rc<MaterialAnimationData>>>,
    instances: RefCell<Vec<Rc<MaterialAnimationInstance>>>,
}

impl MaterialAnimation {
    pub fn new() -> Rc<MaterialAnimation> {
        Rc::new_cyclic(|self_ref| MaterialAnimation {
            self_ref: self_ref.clone(),
            animations: RefCell::new(BTreeMap::new()),
            instances: RefCell::new(Vec::new()),
        })
    }

    pub fn load_library(
        &self,
        directory: Option<&UtfEntry>,
    ) -> Option<Vec<Rc<MaterialAnimationData>>> {
        let folder = directory?.directory("MaterialAnim")?;
        let mut loaded: Option<Vec<Rc<MaterialAnimationData>>> = None;
        for child in folder.children() {
            let name = child.name();
            if !child.is_directory() || name.starts_with('.') {
                continue;
            }
            let animation = Rc::new(Self::read(&child, DacomCrc::compute_str(&name)));
            self.animations
                .borrow_mut()
                .insert(animation.crc, animation.clone());
            loaded.get_or_insert_with(Vec::new).push(animation);
        }
        loaded
    }

    fn read(directory: &UtfEntry, crc: u32) -> MaterialAnimationData {
        let count = match directory.read_all("MACount") {
            Some(bytes) if bytes.len() >= 4 => {
                u32::from_le_bytes(bytes[..4].try_into().expect("four bytes"))
            }
            _ => 0,
        };
        if count == 0 {
            return MaterialAnimationData {
                crc,
                flags: 0,
                deltas: Vec::new(),
                keys: Vec::new(),
            };
        }
        let flags = match directory.read_all("MAFlags") {
            Some(bytes) if bytes.len() >= 4 => {
                u32::from_le_bytes(bytes[..4].try_into().expect("four bytes"))
            }
            _ => 0,
        };
        let deltas = match directory.read_all("MADeltas") {
            Some(bytes) => Self::read_array::<MaterialAnimationDelta>(Some(&bytes), count as i32),
            None => Vec::new(),
        };
        let keys = Self::read_array::<MaterialAnimationKey>(
            directory.read_all("MAKeys").as_deref(),
            (count as i32).wrapping_sub(1),
        );
        MaterialAnimationData {
            crc,
            flags,
            deltas,
            keys,
        }
    }

    fn read_array<T: Pod>(bytes: Option<&[u8]>, count: i32) -> Vec<T> {
        if count < 0 {
            panic!("Arithmetic operation resulted in an overflow.");
        }
        let mut items = vec![T::zeroed(); count as usize];
        if let Some(bytes) = bytes {
            let target: &mut [u8] = bytemuck::cast_slice_mut(&mut items);
            let length = bytes.len().min(target.len());
            target[..length].copy_from_slice(&bytes[..length]);
        }
        items
    }

    pub fn free_library(&self, library: Option<&[Rc<MaterialAnimationData>]>) {
        for animation in library.unwrap_or(&[]) {
            self.animations.borrow_mut().remove(&animation.crc);
        }
    }

    pub fn create_instance(&self, name_crc: u32) -> Option<Rc<MaterialAnimationInstance>> {
        let animation = self.animations.borrow().get(&name_crc).cloned()?;
        let instance = Rc::new(MaterialAnimationInstance::new(
            self.self_ref.clone(),
            animation,
        ));
        self.instances.borrow_mut().push(instance.clone());
        Some(instance)
    }

    pub(crate) fn remove(&self, instance: &MaterialAnimationInstance) {
        let mut instances = self.instances.borrow_mut();
        if let Some(position) = instances
            .iter()
            .position(|item| std::ptr::eq(Rc::as_ptr(item), instance))
        {
            instances.remove(position);
        }
    }

    pub fn update(&self, seconds: f32) {
        let instances = self.instances.borrow().clone();
        for instance in instances {
            instance.update(seconds);
        }
    }
}
