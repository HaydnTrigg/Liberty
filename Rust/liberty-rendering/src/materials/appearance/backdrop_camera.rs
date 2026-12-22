use std::cmp::Ordering;

use liberty_engine::cameras::{IFxCamera, IRenderCamera, ViewPane, Visibility};
use liberty_engine::mathematics::{Matrix3, Transform, Vector};
use liberty_graphics::RenderPipeline;

pub struct BackdropCamera<'a> {
    camera: Option<&'a dyn IRenderCamera>,
    own_planes: bool,
    own_transform: bool,
    transform: Transform,
    inverse_transform: Transform,
    side_plane: Vector,
    top_plane: Vector,
}

impl<'a> BackdropCamera<'a> {
    pub const OWN_Z_NEAR: f32 = 1.0;

    pub const OWN_Z_FAR: f32 = 200000.0;

    pub fn new() -> BackdropCamera<'a> {
        BackdropCamera {
            camera: None,
            own_planes: false,
            own_transform: false,
            transform: Transform::identity(),
            inverse_transform: Transform::identity(),
            side_plane: Vector::default(),
            top_plane: Vector::default(),
        }
    }

    fn camera(&self) -> &'a dyn IRenderCamera {
        self.camera
            .unwrap_or_else(|| panic!("BackdropCamera: no camera"))
    }

    pub fn begin(
        &mut self,
        new_camera: &'a dyn IRenderCamera,
        planes: bool,
        own_orientation: bool,
        pipeline: &mut RenderPipeline,
    ) {
        self.camera = Some(new_camera);
        self.own_planes = planes;
        self.own_transform = own_orientation;
        if self.own_planes {
            pipeline.set_perspective(self.fov_y(), self.aspect(), self.z_near(), self.z_far());

            let pane = self.camera().pane();
            let half_width = (pane.right - pane.left) as f32 * 0.5;
            let tan_x = half_width / self.horizontal_projection_constant();
            let tan_y = tan_x / self.aspect();
            self.side_plane = Vector::new(1.0, 0.0, tan_x);
            self.side_plane.normalize();
            self.top_plane = Vector::new(0.0, 1.0, tan_y);
            self.top_plane.normalize();
        }
        if self.own_transform {
            self.transform = Transform::new(new_camera.orientation(), Vector::new(0.0, 0.0, 0.0));
            self.inverse_transform = self.transform.inverse();
        }
    }

    pub fn end(&mut self, pipeline: &mut RenderPipeline) {
        if self.own_planes {
            self.own_planes = false;
            pipeline.set_perspective(self.fov_y(), self.aspect(), self.z_near(), self.z_far());
        }
        self.own_transform = false;
        self.camera = None;
    }
}

impl Default for BackdropCamera<'_> {
    fn default() -> Self {
        BackdropCamera::new()
    }
}

impl IFxCamera for BackdropCamera<'_> {
    fn position(&self) -> Vector {
        if self.own_transform {
            self.transform.translation
        } else {
            self.camera().position()
        }
    }

    fn orientation(&self) -> Matrix3 {
        if self.own_transform {
            self.transform.orientation
        } else {
            self.camera().orientation()
        }
    }

    fn inverse_transform(&self) -> Transform {
        if self.own_transform {
            self.inverse_transform
        } else {
            self.camera().inverse_transform()
        }
    }

    fn as_render_camera(&self) -> Option<&dyn IRenderCamera> {
        Some(self)
    }
}

impl IRenderCamera for BackdropCamera<'_> {
    fn pane(&self) -> ViewPane {
        self.camera().pane()
    }

    fn fov_x(&self) -> f32 {
        self.camera().fov_x()
    }

    fn fov_y(&self) -> f32 {
        self.camera().fov_y()
    }

    fn z_near(&self) -> f32 {
        if self.own_planes {
            Self::OWN_Z_NEAR
        } else {
            self.camera().z_near()
        }
    }

    fn z_far(&self) -> f32 {
        if self.own_planes {
            Self::OWN_Z_FAR
        } else {
            self.camera().z_far()
        }
    }

    fn aspect(&self) -> f32 {
        self.camera().aspect()
    }

    fn horizontal_projection_constant(&self) -> f32 {
        let hpc = self.camera().horizontal_projection_constant();
        if self.own_planes {
            self.camera().z_near() * hpc
        } else {
            hpc
        }
    }

    fn vertical_projection_constant(&self) -> f32 {
        let vpc = self.camera().vertical_projection_constant();
        if self.own_planes {
            self.camera().z_near() * vpc
        } else {
            vpc
        }
    }

    fn object_visibility(&self, view_position: Vector, radius: f32) -> Visibility {
        if !self.own_planes {
            return self.camera().object_visibility(view_position, radius);
        }

        let z_near = self.z_near();
        let z_far = self.z_far();
        if radius - z_near < view_position.z {
            return Visibility::NotVisible;
        }

        let mut result = Visibility::FullyVisible;
        let nearest = radius + view_position.z;
        if nearest.partial_cmp(&-z_near) != Some(Ordering::Less) {
            result = Visibility::PartiallyVisible;
        }
        if nearest < -z_far {
            return Visibility::NotVisible;
        }
        if (radius - z_far).partial_cmp(&view_position.z) != Some(Ordering::Less) {
            result = Visibility::PartiallyVisible;
        }

        let mut distance =
            view_position.x.abs() * self.side_plane.x + self.side_plane.z * view_position.z;
        if distance > radius {
            return Visibility::NotVisible;
        }
        if distance.partial_cmp(&-radius) != Some(Ordering::Less) {
            result = Visibility::PartiallyVisible;
        }

        distance = view_position.y.abs() * self.top_plane.y + self.top_plane.z * view_position.z;
        if distance > radius {
            return Visibility::NotVisible;
        }
        if distance.partial_cmp(&-radius) != Some(Ordering::Less) {
            return Visibility::PartiallyVisible;
        }
        result
    }

    fn point_to_screen(
        &self,
        screen_x: &mut f32,
        screen_y: &mut f32,
        depth: &mut f32,
        world_vector: Vector,
    ) -> bool {
        self.camera()
            .point_to_screen(screen_x, screen_y, depth, world_vector)
    }

    fn screen_to_point(&self, world_vector: &mut Vector, screen_x: f32, screen_y: f32) -> f32 {
        self.camera()
            .screen_to_point(world_vector, screen_x, screen_y)
    }
}
