#![allow(dead_code)]

#[path = "../game_a2_check/out.rs"]
mod out;
mod players;
mod server;
mod space;

use out::Out;

fn main() {
    let filter: Vec<String> = std::env::args().skip(1).collect();
    let mut out = Out::new(filter);
    server::run(&mut out);
    players::run(&mut out);
    space::run(&mut out);
    print!("{}", out.text);
}
