use crate::common::ArchetypeClient;
use crate::common::ArchetypeClientTractor;
use crate::common::BeamSegment;
use crate::common::GlCapability;
use crate::common::LibraryTexture;
use crate::common::OpenGl;
use crate::common::Required;
use crate::common::Shape;
use crate::common::ShapeMapBase;
use crate::flight::ClientTractor;
use crate::flight::Effect;
use crate::flight::EffectBase;
use crate::flight::EffectType;
use crate::flight::SpaceRandom;
use liberty_engine::cameras::IRenderCamera;
use liberty_engine::mathematics::MathConstants;
use liberty_engine::mathematics::Vector;
use liberty_engine::scene::IInstanceHandler;
use liberty_game::common::Equip;
use liberty_game::common::GameObject;
use liberty_game::common::OrientationMatrices;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

pub struct TractorEffect {
    pub this: Weak<Self>,
    pub base: EffectBase,
    pub tractor: RefCell<Option<Rc<ClientTractor>>>,
    pub color: Cell<Vector>,
    pub line_shape: RefCell<Option<Rc<Shape>>>,
    pub bulb_shape: RefCell<Option<Rc<Shape>>>,
}

impl TractorEffect {
    pub const MAX_ARM_INDEX: i32 = 10;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            base: EffectBase::new(EffectType::TractorBeam),
            tractor: RefCell::new(None),
            color: Cell::new(Vector::default()),
            line_shape: RefCell::new(None),
            bulb_shape: RefCell::new(None),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn tractor(&self) -> Rc<ClientTractor> {
        self.tractor
            .borrow()
            .clone()
            .expect("The beam has no tractor.")
    }
    pub fn set_tractor(&self, value: Rc<ClientTractor>) {
        *self.tractor.borrow_mut() = Some(value);
    }
    pub fn init(&self, tractor: Rc<ClientTractor>) -> bool {
        self.set_tractor(tractor.clone());

        let client_object = tractor
            .required_tractor()
            .equip_base()
            .archetype
            .required_client_object();
        let archetype = ArchetypeClient::cast_object::<ArchetypeClientTractor>(&client_object)
            .expect("Specified cast is not valid.");
        {
            let rgb = archetype.color.borrow();
            self.color.set(
                Vector::new(f32::from(rgb[0]), f32::from(rgb[1]), f32::from(rgb[2]))
                    * (1.0 / 255.0),
            );
        }

        *self.line_shape.borrow_mut() = ShapeMapBase::effects().find_shape(Some("line"));
        if self.line_shape.borrow().is_none() {
            return false;
        }

        *self.bulb_shape.borrow_mut() = ShapeMapBase::effects().find_shape(Some("bulb"));
        if self.bulb_shape.borrow().is_none() {
            return false;
        }

        self.add_to_kind_list();
        true
    }
}

impl Effect for TractorEffect {
    fn effect_base(&self) -> &EffectBase {
        &self.base
    }
    fn effect_rc(&self) -> Rc<dyn Effect> {
        self.rc()
    }
    fn get_sphere(&self, center: &mut Vector) -> f32 {
        let tractor = self.tractor().required_tractor();

        *center = tractor.get_source_position();
        tractor.tractor_archetype().max_length.get()
    }
    fn is_active(&self) -> bool {
        true
    }
    fn update_visibility(&self, _seconds: f32, camera: &Rc<dyn IRenderCamera>) -> bool {
        self.visible(camera)
    }
    fn update(&self, _seconds: f32, _camera: &Rc<dyn IRenderCamera>) -> bool {
        true
    }
    fn draw(&self, camera: &Rc<dyn IRenderCamera>) {
        let tractor = self.tractor().required_tractor();
        if !tractor.is_functioning() {
            return;
        }

        let source = tractor.get_source_position();

        let beam = BeamSegment::new();
        beam.color.set(self.color.get());
        beam.wander.set(0.2);
        let line_shape = Required::require(self.line_shape.borrow().as_ref());
        *beam.texture.borrow_mut() = line_shape.texture();
        beam.eye.set(camera.position());
        beam.thickness.set(1.0);

        OpenGl::depth_mask(false);
        OpenGl::disable(GlCapability::CullFace);
        OpenGl::set_camera(Some(camera));

        let mut count = 0i32;
        let arms = tractor.arms.borrow().clone();
        for arm in &arms {
            if count > Self::MAX_ARM_INDEX {
                break;
            }

            let Some(loot) = arm.get_target() else {
                continue;
            };

            let tip = arm.get_tip_position();
            let mut direction = tip - source;
            let mut length = direction.magnitude();
            direction /= length;

            let mut position = loot.get_position();
            let offset = position - source;
            let mut distance = offset.magnitude();
            let mut center = Vector::default();
            let mut radius = GameObject::get_physical_radius(&*loot, &mut center);
            radius = (f64::from(radius) * 0.2) as f32;
            distance -= radius;

            length -= distance;
            let mut end = tip;
            if length > 0.0 {
                let mut near_side = offset;
                if offset.magnitude_squared() != 0.0 {
                    near_side.resize(distance);
                }
                end = source + near_side;
            }

            let random_y = SpaceRandom::next_below(0.5);
            let random_x = SpaceRandom::next_below(0.5);
            end += Vector::new(random_x, random_y, 0.0);

            beam.start.set(source);
            beam.end.set(end);
            beam.piece_length.set(5.0);
            beam.bulb.set(false);
            BeamSegment::draw(&beam);

            if length > 0.0 {
                let angle =
                    (f64::from(length / radius) * (f64::from(MathConstants::PI) * 0.8)) as f32;
                let orientation = OrientationMatrices::look_y_up(offset);
                position -= direction * 0.3;

                for _ in 0..5 {
                    let around_angle = SpaceRandom::next_below(2.0 * MathConstants::PI);
                    let mut arc_end = Vector::new(
                        around_angle.cos() * angle.sin(),
                        around_angle.sin() * angle.sin(),
                        angle.cos(),
                    );
                    arc_end = orientation * arc_end + position;

                    beam.start.set(end);
                    beam.end.set(arc_end);
                    beam.piece_length.set(1.0);
                    beam.bulb.set(true);
                    beam.center.set(position);
                    BeamSegment::draw(&beam);
                }
            }
            count += 1;
        }

        OpenGl::depth_mask(true);
        OpenGl::enable(GlCapability::CullFace);
        OpenGl::disable(GlCapability::Blend);
    }
}
