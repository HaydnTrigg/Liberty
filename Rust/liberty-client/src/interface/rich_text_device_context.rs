use liberty_platform::interop::gdi;
use std::cell::Cell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct RichTextDeviceContext {
    pub this: Weak<Self>,
    pub device_context: Cell<isize>,
    pub bitmap: Cell<isize>,
    pub previous_object: Cell<isize>,
    pub width: Cell<i32>,
    pub height: Cell<i32>,
}

impl RichTextDeviceContext {
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            device_context: Cell::new(0),
            bitmap: Cell::new(0),
            previous_object: Cell::new(0),
            width: Cell::new(-1),
            height: Cell::new(-1),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn delete(&self) {
        self.release();
    }
    pub fn create(&self, width: i32, height: i32) {
        if width != self.width.get() || height != self.height.get() {
            self.release();
            self.width.set(width);
            self.height.set(height);
            let screen = gdi::get_dc(0);
            self.device_context.set(gdi::create_compatible_dc(screen));
            if self.device_context.get() != 0 {
                self.bitmap.set(gdi::create_compatible_bitmap(
                    screen,
                    self.width.get(),
                    self.height.get(),
                ));
                if self.bitmap.get() != 0 {
                    self.previous_object.set(gdi::select_object(
                        self.device_context.get(),
                        self.bitmap.get(),
                    ));
                }
            }
            gdi::release_dc(0, screen);
        }
    }
    pub fn release(&self) {
        if self.device_context.get() != 0 {
            if self.previous_object.get() != 0 {
                gdi::select_object(self.device_context.get(), self.previous_object.get());
            }
            if self.bitmap.get() != 0 {
                gdi::delete_object(self.bitmap.get());
            }
            gdi::delete_dc(self.device_context.get());
        }
        self.width.set(-1);
        self.height.set(-1);
        self.previous_object.set(0);
        self.bitmap.set(0);
        self.device_context.set(0);
    }
}
