use crate::common::LodCallbackData;
use liberty_engine::scene::EngineArchetype;
use liberty_files::ini::IniReader;
use liberty_platform::DacomCrc;
use liberty_platform::Log;
use liberty_rendering::interop::RenderHost;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

thread_local! {
    static LOD_RANGES_USE_MIN_SPEC_LOD: Cell<bool> = Cell::new(Default::default());
    static LOD_RANGES_SCALE: Cell<f32> = const { Cell::new(1.0) };
    static LOD_RANGES_TOO_MANY_LODS_REPORTED: Cell<bool> = Cell::new(Default::default());
}

#[derive(Default)]
pub struct LodRanges {
    pub this: Weak<Self>,
    pub ranges: RefCell<Vec<f32>>,
    pub part_name_crc: Cell<u32>,
    pub min_spec_lod: Cell<i32>,
    pub next: RefCell<Option<Rc<LodRanges>>>,
}

impl LodRanges {
    pub const MAX_LODS: i32 = 8;
    pub fn use_min_spec_lod() -> bool {
        LOD_RANGES_USE_MIN_SPEC_LOD.with(Cell::get)
    }
    pub fn set_use_min_spec_lod(value: bool) {
        LOD_RANGES_USE_MIN_SPEC_LOD.with(|cell| cell.set(value));
    }
    pub const TAN35_DEGREES: f64 = 0.700208;
    pub const FAR_RANGE_LIMIT: f32 = 15000.0;
    pub fn too_many_lods_reported() -> bool {
        LOD_RANGES_TOO_MANY_LODS_REPORTED.with(Cell::get)
    }
    pub fn set_too_many_lods_reported(value: bool) {
        LOD_RANGES_TOO_MANY_LODS_REPORTED.with(|cell| cell.set(value));
    }
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            ranges: RefCell::new(vec![-1.0; 9]),
            min_spec_lod: Cell::new(1),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn duplicate(&self) -> Rc<LodRanges> {
        let copy = Self::new();
        copy.copy_from(&self.rc());
        copy
    }
    pub fn copy_from(&self, other: &Rc<LodRanges>) {
        let ranges = other.ranges.borrow().clone();
        *self.ranges.borrow_mut() = ranges;
        self.part_name_crc.set(other.part_name_crc.get());
        self.min_spec_lod.set(other.min_spec_lod.get());
        let next = other.next.borrow().clone();
        *self.next.borrow_mut() = next;
    }
    pub fn set_options(min_spec: bool, scale: f32) {
        Self::set_use_min_spec_lod(min_spec);
        Self::set_scale(scale);
    }
    pub fn apply_list(
        archetype: Option<&Rc<EngineArchetype>>,
        lods: &Rc<LodRanges>,
        source: Option<&Rc<LodRanges>>,
    ) -> f32 {
        lods.apply(archetype, source)
    }
    pub fn read_value(ini: &mut IniReader, lod: &mut Option<Rc<LodRanges>>) -> bool {
        if ini.is_value("LODranges") {
            let lod = lod.get_or_insert_with(Self::new);
            let mut ranges = lod.ranges.borrow_mut();
            let mut level = 0;
            while !ini.is_empty(level as u32) && level < Self::MAX_LODS {
                ranges[level as usize] = ini.get_float(level as u32);
                level += 1;
            }
            ranges[level as usize] = -1.0;
            if level <= 2 {
                lod.min_spec_lod.set(0);
            }
            return true;
        }

        if ini.is_value("MinSpecLOD") {
            lod.get_or_insert_with(Self::new)
                .min_spec_lod
                .set(ini.get_int(0));
            return true;
        }

        false
    }
    pub fn read_section(ini: &mut IniReader, list: &mut Option<Rc<LodRanges>>) -> bool {
        let mut result = false;
        let mut lod: Option<Rc<LodRanges>> = None;

        while ini.read_value() {
            if ini.is_value("obj") {
                let part = Self::new();
                part.part_name_crc.set(DacomCrc::compute_str(&ini.value()));
                lod = Some(part);
            } else {
                result = Self::read_value(ini, &mut lod);
            }
        }

        if let Some(lod) = lod {
            let before = lod.ranges.borrow()[0] < 0.0;
            if !before {
                *lod.next.borrow_mut() = list.take();
                *list = Some(lod);
            }
        }

        result
    }
    pub fn copy_list(source: Option<&Rc<LodRanges>>) -> Option<Rc<LodRanges>> {
        let mut copies = Vec::new();
        let mut next = source.cloned();
        while let Some(lod) = next {
            copies.push(Self::duplicate(&lod));
            next = lod.next.borrow().clone();
        }
        let mut list = None;
        for copy in copies.into_iter().rev() {
            *copy.next.borrow_mut() = list.take();
            list = Some(copy);
        }
        list
    }
    pub fn scale() -> f32 {
        LOD_RANGES_SCALE.with(Cell::get)
    }
    pub fn set_scale(value: f32) {
        LOD_RANGES_SCALE.with(|cell| cell.set(value));
    }
    pub fn apply_to_part(
        parent: Option<&Rc<EngineArchetype>>,
        part: &Rc<EngineArchetype>,
        lod_data: &Rc<LodCallbackData>,
    ) {
        let renderer = RenderHost::renderer();
        let mut count = renderer.lod_count(Some(part));
        if count == 0 {
            return;
        }

        let name = parent
            .and_then(|parent| parent.get_part_name(part))
            .unwrap_or_else(|| "Root".to_string());

        if count > Self::MAX_LODS {
            if !Self::too_many_lods_reported() {
                Self::set_too_many_lods_reported(true);
                Log::error(&format!(
                    "number of lods({count}) in mesh exceeded max lods({}) for {name}",
                    Self::MAX_LODS
                ));
            }
            count = Self::MAX_LODS;
        }

        let crc = DacomCrc::compute_str(&name);
        let mut lod = lod_data.lods.borrow().clone();
        while let Some(current) = &lod {
            if current.part_name_crc.get() == 0 || crc == current.part_name_crc.get() {
                break;
            }
            let next = current.next.borrow().clone();
            lod = next;
        }
        let Some(lod) = lod else {
            return;
        };

        let ranges = lod.ranges.borrow().clone();
        let scale = lod_data.scale.get();
        let mut near_range = (f64::from(ranges[0] * scale) * Self::TAN35_DEGREES) as f32;
        let mut first_level = lod_data.first_level.get();
        if first_level > count {
            first_level = count;
        }
        let farthest = ranges[count as usize];
        let cap_far_ranges =
            farthest < Self::FAR_RANGE_LIMIT && Self::scale() * farthest > Self::FAR_RANGE_LIMIT;

        let mut level = 0;
        while level < first_level {
            if ranges[level as usize + 1] < 0.0 {
                Log::warning("top lod specified more than the number of lods in the file???");
                break;
            }
            renderer.set_archetype_lod_range(Some(part), level, 0.0, 0.0);
            level += 1;
        }

        if level < count {
            if ranges[level as usize] > lod_data.max_range.get() {
                lod_data.max_range.set(ranges[level as usize]);
            }

            while level < count && ranges[level as usize + 1] >= 0.0 {
                let mut range = ranges[level as usize + 1];
                if cap_far_ranges && range * scale > Self::FAR_RANGE_LIMIT {
                    range = level as f32 + Self::FAR_RANGE_LIMIT;
                }
                let far_range = (Self::TAN35_DEGREES * f64::from(range)) as f32;
                if range > lod_data.max_range.get() {
                    lod_data.max_range.set(range);
                }
                renderer.set_archetype_lod_range(Some(part), level, near_range, far_range);
                near_range = far_range;
                level += 1;
            }
        }
    }
    pub fn apply(
        &self,
        archetype: Option<&Rc<EngineArchetype>>,
        source: Option<&Rc<LodRanges>>,
    ) -> f32 {
        if let Some(source) = source
            && !std::ptr::eq(Rc::as_ptr(source), self)
        {
            let mut next = Some(self.rc());
            while let Some(lod) = next {
                let mut level = 0;
                while level < Self::MAX_LODS as usize && source.ranges.borrow()[level] >= 0.0 {
                    let range = source.ranges.borrow()[level];
                    lod.ranges.borrow_mut()[level] = range;
                    level += 1;
                }
                lod.ranges.borrow_mut()[level] = -1.0;
                next = lod.next.borrow().clone();
            }
        }

        let Some(archetype) = archetype else {
            return -1.0;
        };

        let lod_data = LodCallbackData::new();
        *lod_data.lods.borrow_mut() = Some(self.rc());
        lod_data.max_range.set(-1.0);
        lod_data.first_level.set(if Self::use_min_spec_lod() {
            self.min_spec_lod.get()
        } else {
            0
        });
        lod_data.scale.set(Self::scale());

        if archetype.is_compound() {
            let parts = archetype.parts().clone();
            for part in &parts {
                Self::apply_to_part(Some(archetype), part.archetype(), &lod_data);
            }
        } else {
            Self::apply_to_part(None, archetype, &lod_data);
        }
        lod_data.max_range.get()
    }
}
