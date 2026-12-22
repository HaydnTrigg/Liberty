#![allow(dead_code)]

mod core;
mod equipment;
mod out;
mod simulation;

use out::Out;

fn main() {
    let filter: Vec<String> = std::env::args().skip(1).collect();
    let mut out = Out::new(filter);
    core::run(&mut out);
    equipment::run(&mut out);
    simulation::run(&mut out);
    print!("{}", out.text);
}
