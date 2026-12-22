use liberty_engine::mathematics::Vector;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GroupCell {
    pub this: Weak<Self>,
    pub position: Cell<Vector>,
    pub half_height: Cell<f32>,
    pub normal: Cell<Vector>,
    pub front_color: Cell<Vector>,
    pub back_color: Cell<Vector>,
    pub fade: Cell<f32>,
    pub facing: Cell<bool>,
}

impl GroupCell {
    pub const EDGE_FADE_OUT: f32 = 0.3;
    pub const EDGE_FADE_IN: f32 = 0.5;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            front_color: Cell::new(Vector::new(1.0, 1.0, 1.0)),
            back_color: Cell::new(Vector::new(0.2, 0.2, 0.2)),
            fade: Cell::new(1.0),
            half_height: Cell::new(1000.0),
            facing: Cell::new(true),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn update_fade(
        &self,
        camera_position: Vector,
        near_out: f32,
        near_in: f32,
        far_in: f32,
        far_out: f32,
    ) {
        let delta = camera_position - self.position.get();
        let distance_squared = delta.magnitude_squared();
        let mut too_near = false;
        if distance_squared > near_in {
            if distance_squared < far_in {
                self.fade.set(1.0);
            } else if distance_squared > far_out {
                self.fade.set(0.0);
            } else {
                self.fade
                    .set((far_out - distance_squared) / (far_out - far_in));
            }
        } else if distance_squared < near_out {
            self.fade.set(0.0);
            too_near = true;
        } else {
            self.fade
                .set((distance_squared - near_out) / (near_in - near_out));
        }

        if self.fade.get() > 0.0 || too_near {
            let direction = delta * (1.0 / f64::from(distance_squared).sqrt()) as f32;
            let mut cosine = Vector::dot(direction, self.normal.get());
            self.facing.set(cosine > 0.0);
            cosine = cosine.abs();
            if cosine < Self::EDGE_FADE_OUT {
                self.fade.set(0.0);
            } else if cosine < Self::EDGE_FADE_IN {
                self.fade.set(
                    (cosine - Self::EDGE_FADE_OUT)
                        * self.fade.get()
                        * (1.0 / (Self::EDGE_FADE_IN - Self::EDGE_FADE_OUT)),
                );
            }
        }
    }
}
