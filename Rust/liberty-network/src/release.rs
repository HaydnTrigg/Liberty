pub const RELEASE: u32 = match option_env!("LIBERTY_RELEASE") {
    Some(text) => match u32::from_str_radix(text, 10) {
        Ok(number) => number,
        Err(_) => panic!("LIBERTY_RELEASE must be a whole number"),
    },
    None => 0,
};
