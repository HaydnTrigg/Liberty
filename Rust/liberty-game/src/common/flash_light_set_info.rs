use crate::common::Csys;
use crate::common::HardpointSummary;
use crate::common::RoomData;
use glam::{Affine3, Vec3};
use liberty_platform::Log;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct FlashLightSetInfo {
    pub this: Weak<Self>,
    pub color: Cell<Vec3>,
    pub scale: Cell<f32>,
    pub gap: Cell<f32>,
    pub blink: Cell<f32>,
    pub end_pause: Cell<f32>,
    pub kind: Cell<i32>,
    pub hardpoints: RefCell<Vec<Option<String>>>,
    pub setpoints: RefCell<Vec<Option<String>>>,
    pub points: Vec<Rc<Csys>>,
    pub point_count: Cell<i32>,
    pub line_lights: Cell<i32>,
    pub light_count: Cell<i32>,
    pub light_csys: Vec<Rc<Csys>>,
}

impl FlashLightSetInfo {
    pub const MAX_LINE_LIGHTS: i32 = 64;
    pub const MAX_POINTS: i32 = 64;
    pub const AT_POINTS: i32 = 1;
    pub const ALONG_LINE: i32 = 2;
    pub fn new() -> Rc<Self> {
        let info = Rc::new_cyclic(|this| Self {
            this: this.clone(),
            color: Cell::new(Vec3::default()),
            scale: Cell::new(0.0),
            gap: Cell::new(0.0),
            blink: Cell::new(0.0),
            end_pause: Cell::new(0.0),
            kind: Cell::new(0),
            hardpoints: RefCell::new(vec![None; Self::MAX_POINTS as usize]),
            setpoints: RefCell::new(vec![None; Self::MAX_POINTS as usize]),
            points: (0..64).map(|_| Csys::new()).collect(),
            point_count: Cell::new(0),
            line_lights: Cell::new(0),
            light_count: Cell::new(0),
            light_csys: (0..64).map(|_| Csys::new()).collect(),
        });
        info.clear();
        info
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn destruct(&self) {
        self.destroy();
    }
    pub fn delete(&self) {
        self.destruct();
    }
    pub fn clear(&self) {
        self.color.set(Vec3::new(1.0, 1.0, 1.0));
        self.scale.set(2.0);
        self.gap.set(0.1);
        self.blink.set(0.2);
        self.end_pause.set(1.0);
        self.kind.set(0);
        for point_index in 0..Self::MAX_POINTS as usize {
            self.hardpoints.borrow_mut()[point_index] = None;
            self.setpoints.borrow_mut()[point_index] = None;
            self.points[point_index].set_identity();
        }
        self.point_count.set(0);
        self.line_lights.set(0);
        self.light_count.set(0);
        for light in &self.light_csys {
            light.set_identity();
        }
    }
    pub fn destroy(&self) {
        for point_index in 0..Self::MAX_POINTS as usize {
            self.hardpoints.borrow_mut()[point_index] = None;
            self.setpoints.borrow_mut()[point_index] = None;
        }
        self.clear();
    }
    fn add_light_csys(&self, csys: &Rc<Csys>) {
        self.light_csys[self.light_count.get() as usize].copy_from(csys);
        self.light_count.set(self.light_count.get() + 1);
    }
    pub fn fixup(&self, summary: &Rc<HardpointSummary>, room: &Rc<RoomData>) {
        self.unfixup();
        for point_index in 0..self.point_count.get() {
            let point_index = point_index as usize;
            let hardpoint = self.hardpoints.borrow()[point_index].clone();
            if let Some(hardpoint) = hardpoint {
                match summary.get_info_by_name(Some(&hardpoint)) {
                    Some(hardpoint_info) => {
                        let instance = summary.find_name_instance(Some(&hardpoint));
                        let parent = instance
                            .map(|instance| instance.transform())
                            .unwrap_or(Affine3::IDENTITY);
                        self.points[point_index].set_transform(
                            parent
                                * Affine3::from_mat3_translation(
                                    hardpoint_info.orientation,
                                    hardpoint_info.point,
                                ),
                        );
                    }
                    None => Log::error(&format!(
                        "Cannot find hardpoint {hardpoint} in the ONE room object"
                    )),
                }
            }
            let setpoint_name = self.setpoints.borrow()[point_index].clone();
            if let Some(setpoint_name) = setpoint_name {
                match room.find_setpoint(Some(&setpoint_name), Some("")) {
                    Some(setpoint) => self.points[point_index].copy_from(&setpoint.csys),
                    None => Log::error(&format!("Cannot find setpoint {setpoint_name}")),
                }
            }
        }

        if self.kind.get() == Self::AT_POINTS {
            for point_index in 0..self.point_count.get() {
                self.add_light_csys(&self.points[point_index as usize]);
            }
        } else if self.kind.get() == Self::ALONG_LINE {
            for light_index in 0..self.line_lights.get() {
                let fraction = light_index as f32 / (self.line_lights.get() - 1) as f32;
                self.add_light_csys(&Csys::interpolate(
                    &self.points[0],
                    &self.points[1],
                    fraction,
                ));
            }
        }
    }
    pub fn unfixup(&self) {
        self.light_count.set(0);
    }
}
