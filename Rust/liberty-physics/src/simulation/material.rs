use std::rc::Rc;

pub struct Material {
    pub friction: f32,
    pub elasticity: f32,
}

thread_local! {
    static DEFAULT_MATERIAL: Rc<Material> = Material::new(0.5, 0.5);
}

impl Material {
    pub fn new(friction: f32, elasticity: f32) -> Rc<Material> {
        Rc::new(Material {
            friction,
            elasticity,
        })
    }

    pub fn default_material() -> Rc<Material> {
        DEFAULT_MATERIAL.with(Rc::clone)
    }
}
