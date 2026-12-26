use liberty_platform::Rectangle;

#[derive(Clone, Copy, PartialEq, Debug)]
pub struct InterfaceWidth(f32);

impl InterfaceWidth {
    pub const BOXED: InterfaceWidth = InterfaceWidth(0.0);
    pub const FULL: InterfaceWidth = InterfaceWidth(1.0);

    pub const fn new(share: f32) -> InterfaceWidth {
        InterfaceWidth(share.clamp(0.0, 1.0))
    }

    pub fn share(self) -> f32 {
        self.0
    }

    pub fn percent(self) -> i32 {
        (self.0 * 100.0).round() as i32
    }

    pub fn area(self, width: i32, height: i32) -> Rectangle {
        let boxed = Rectangle::fitted(4, 3, width, height);
        let spread =
            |boxed: i32, full: i32| boxed + ((full - boxed) as f32 * self.0).round() as i32;
        let area_width = spread(boxed.width, width);
        let area_height = spread(boxed.height, height);
        Rectangle::new(
            (width - area_width) / 2,
            (height - area_height) / 2,
            area_width,
            area_height,
        )
    }
}

impl Default for InterfaceWidth {
    fn default() -> InterfaceWidth {
        InterfaceWidth::FULL
    }
}
