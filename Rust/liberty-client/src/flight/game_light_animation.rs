use crate::flight::GameLight;
use crate::flight::LightAnimationsAnimation;
use crate::flight::LightAnimationsAnimationFrame;
use liberty_platform::FloatConversion;
use std::cell::Cell;
use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct GameLightAnimation {
    pub this: Weak<Self>,
    pub frames: RefCell<Option<Vec<Rc<LightAnimationsAnimationFrame>>>>,
    pub frame_count: Cell<i32>,
    pub animation: RefCell<Option<Rc<LightAnimationsAnimation>>>,
    pub current_frame: Cell<i32>,
    pub time: Cell<f32>,
    pub light_range: Cell<f32>,
}

impl GameLightAnimation {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            time: Cell::new(-1.0),
            current_frame: Cell::new(-1),
            ..Default::default()
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn start(
        &self,
        animation: Rc<LightAnimationsAnimation>,
        light_range: f32,
        range_scale: f32,
        time_scale: f32,
        start_time: f32,
    ) {
        self.stop();

        let frames = animation.get_buffer();
        let source = animation.frames.borrow().clone();
        self.frame_count.set(source.len() as i32);
        *self.animation.borrow_mut() = Some(animation);
        for (frame, source) in frames.iter().zip(&source) {
            frame.copy_from(source);
            frame.time.set(frame.time.get() * time_scale);
            frame.range.set(frame.range.get() * range_scale);
        }

        self.time.set(start_time);
        self.light_range.set(light_range);
        self.current_frame.set(0);
        let frame_count = source.len();
        if frames[frame_count - 1].time.get() <= self.time.get() {
            self.current_frame.set(-1);
        } else {
            for (frame_index, frame) in frames.iter().enumerate().take(frame_count) {
                if frame.time.get() < self.time.get() {
                    self.current_frame.set(frame_index as i32);
                }
            }
        }
        *self.frames.borrow_mut() = Some(frames);
    }
    pub fn update(&self, seconds: f32, light: &Rc<dyn GameLight>) {
        let frames = self.frames.borrow().clone();
        let Some(frames) = frames else {
            return;
        };
        if self.current_frame.get() < 0 {
            return;
        }

        let frame_count = self.frame_count.get();
        let last = &frames[(frame_count - 1) as usize];
        self.time.set(self.time.get() + seconds);
        if self.time.get() >= last.time.get() {
            self.current_frame.set(-1);
        } else {
            for frame_index in self.current_frame.get()..frame_count {
                if self.time.get() > frames[frame_index as usize].time.get() {
                    self.current_frame.set(frame_index);
                }
            }
        }

        let current_frame = self.current_frame.get();
        if current_frame != -1 {
            if current_frame + 1 >= frame_count {
                return;
            }
            let current = &frames[current_frame as usize];
            let next = &frames[(current_frame + 1) as usize];
            let fraction =
                (self.time.get() - current.time.get()) / (next.time.get() - current.time.get());
            let mut color = current.color.get();
            let next_color = next.color.get();
            let mix = |from: u8, to: u8| {
                FloatConversion::float_to_int(
                    f32::from(from) + (i32::from(to) - i32::from(from)) as f32 * fraction,
                ) as u8
            };
            color.r = mix(color.r, next_color.r);
            color.g = mix(color.g, next_color.g);
            color.b = mix(color.b, next_color.b);
            light.set_color_color(color);
            light.set_falloff(
                (current.range.get() + (next.range.get() - current.range.get()) * fraction)
                    * self.light_range.get(),
            );
        } else if last.last.get() == -1 {
            light.stop_animation();
        } else {
            light.set_color_color(last.color.get());
            light.set_falloff(last.range.get() * self.light_range.get());
        }
    }
    pub fn stop(&self) {
        let animation = self.animation.borrow_mut().take();
        if let Some(animation) = animation {
            let frames = self.frames.borrow_mut().take();
            animation.give_back(frames.expect("There is no AnimationFrame[] where one is needed."));
        }
    }
}
