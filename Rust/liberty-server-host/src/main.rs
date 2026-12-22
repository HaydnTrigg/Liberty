#[cfg(not(target_arch = "wasm32"))]
mod program;

#[cfg(not(target_arch = "wasm32"))]
fn main() {
    std::process::exit(program::main());
}

#[cfg(target_arch = "wasm32")]
fn main() {}
