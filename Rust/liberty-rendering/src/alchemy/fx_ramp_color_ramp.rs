use std::rc::Rc;

use super::{FxColors, FxCurveRamp, FxEasing, FxRampColor};

pub(crate) type FxRampColorRamp = FxCurveRamp<FxRampColor>;

impl FxCurveRamp<FxRampColor> {
    pub fn constant(red: f32, green: f32, blue: f32) -> FxRampColorRamp {
        let curve = FxRampColor::new();
        curve.set_easing(FxEasing::Smooth);
        curve.add_key(0.0, red, green, blue);
        let ramp = FxRampColorRamp::new();
        ramp.add_key(0.0, Rc::new(curve));
        ramp
    }

    pub fn constant_color(color: u32) -> FxRampColorRamp {
        Self::constant(
            ((color >> 16) & 0xFF) as f32 / 255.0,
            ((color >> 8) & 0xFF) as f32 / 255.0,
            (color & 0xFF) as f32 / 255.0,
        )
    }

    pub fn sample(&self, parameter: f32, time: f32) -> (f32, f32, f32) {
        if self.key_count() == 0 {
            return (0.0, 0.0, 0.0);
        }
        let (interpolate, lower) = self.find(parameter);
        if !interpolate {
            return self.get_key_curve(lower).sample(time);
        }
        let (upper_red, upper_green, upper_blue) = self.get_key_curve(lower + 1).sample(time);
        let (lower_red, lower_green, lower_blue) = self.get_key_curve(lower).sample(time);
        let weight = self.weight(
            lower,
            parameter,
            lower_blue + lower_green + lower_red,
            upper_blue + upper_green + upper_red,
        );
        let inverse = 1.0 - weight;
        (
            upper_red * weight + lower_red * inverse,
            upper_green * weight + lower_green * inverse,
            upper_blue * weight + lower_blue * inverse,
        )
    }

    pub fn sample_packed(&self, parameter: f32, time: f32) -> u32 {
        if self.key_count() == 0 {
            return 0;
        }
        let (interpolate, lower) = self.find(parameter);
        if !interpolate {
            return self.get_key_curve(lower).sample_packed(time);
        }
        let upper_color = self.get_key_curve(lower + 1).sample_packed(time);
        let lower_color = self.get_key_curve(lower).sample_packed(time);
        let weight = self.weight(
            lower,
            parameter,
            Self::sum(lower_color),
            Self::sum(upper_color),
        );
        FxColors::mix(lower_color, upper_color, weight)
    }

    fn sum(color: u32) -> f32 {
        (((color >> 16) & 0xFF) + ((color >> 8) & 0xFF) + (color & 0xFF)) as f32
    }
}
