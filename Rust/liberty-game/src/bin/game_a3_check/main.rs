#![allow(dead_code)]

mod ai;
mod geometry;
mod out;

use out::Out;

fn main() {
    liberty_game::common::Side::Server.run(run);
}

fn run() {
    let filter: Vec<String> = std::env::args().skip(1).collect();
    let mut out = Out::new(filter);
    geometry::run(&mut out);
    ai::run(&mut out);
    print!("{}", out.text);
}
