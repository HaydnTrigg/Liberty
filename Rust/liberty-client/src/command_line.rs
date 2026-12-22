use std::cell::RefCell;
use std::rc::Rc;
use std::rc::Weak;

#[derive(Default)]
pub struct CommandLine {
    pub this: Weak<Self>,
    pub words: RefCell<Vec<String>>,
}

impl CommandLine {
    pub const MAX_WORDS: i32 = 16;
    pub const MAX_LINE_LENGTH: i32 = 511;
    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| Self {
            this: this.clone(),
            words: RefCell::new(Default::default()),
        })
    }
    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }
    pub fn count(&self) -> u32 {
        self.words.borrow().len() as u32
    }
    pub fn parse(&self, line: &str) {
        let mut words: Vec<String> = Vec::new();
        let mut text = vec![0u16; CommandLine::MAX_LINE_LENGTH as usize + 1];
        let units: Vec<u16> = line.encode_utf16().collect();
        let copied = units.len().min(CommandLine::MAX_LINE_LENGTH as usize);
        text[..copied].copy_from_slice(&units[..copied]);
        let mut position = 0usize;
        loop {
            while text[position] == b' ' as u16 || text[position] == b'\t' as u16 {
                position += 1;
            }
            let word_start = position;
            let mut length = 0usize;
            let mut character = text[position];
            while character != 0 {
                position += 1;
                if character == b' ' as u16 || character == b'\t' as u16 {
                    break;
                }
                if character == b'"' as u16 {
                    let mut quoted;
                    loop {
                        quoted = text[position];
                        if quoted == 0 {
                            break;
                        }
                        position += 1;
                        if quoted == b'"' as u16 {
                            break;
                        }
                        text[word_start + length] = quoted;
                        length += 1;
                    }
                    if quoted == 0 {
                        break;
                    }
                } else {
                    text[word_start + length] = character;
                    length += 1;
                }
                character = text[position];
            }
            text[word_start + length] = 0;
            if text[word_start] == 0 || words.len() == CommandLine::MAX_WORDS as usize {
                break;
            }
            words.push(String::from_utf16_lossy(
                &text[word_start..word_start + length],
            ));
        }
        *self.words.borrow_mut() = words;
    }
}
