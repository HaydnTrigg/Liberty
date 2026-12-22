mod data_file;
mod file_name_pattern;
mod file_system;
mod general_result;

#[cfg(not(target_arch = "wasm32"))]
mod native;

#[cfg(target_arch = "wasm32")]
pub mod web;

pub use data_file::DataFile;
pub use file_system::FileSystem;
pub use general_result::GeneralResult;
