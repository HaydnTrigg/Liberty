use liberty_engine::mathematics::Vector;
use liberty_files::ini::IniReader;

pub struct IniReaderExtensions;

pub trait IniReaderExtensionsTrait {
    fn get_vector(&self) -> Vector;
    fn get_number(&self, index: u32) -> f64;
}

impl IniReaderExtensionsTrait for IniReader {
    fn get_vector(&self) -> Vector {
        Vector::new(self.get_float(0), self.get_float(1), self.get_float(2))
    }
    fn get_number(&self, index: u32) -> f64 {
        self.get_float(index) as f64
    }
}
