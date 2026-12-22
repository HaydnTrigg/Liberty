use std::cell::RefCell;
use std::io::{Cursor, Write};
use std::rc::{Rc, Weak};

#[derive(Default)]
pub struct MD5Hash {
    pub this: Weak<Self>,
    state: RefCell<Vec<u32>>,
    message: RefCell<Cursor<Vec<u8>>>,
}

const SHIFTS: [u32; 64] = [
    7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 7, 12, 17, 22, 5, 9, 14, 20, 5, 9, 14, 20, 5, 9,
    14, 20, 5, 9, 14, 20, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 4, 11, 16, 23, 6, 10, 15,
    21, 6, 10, 15, 21, 6, 10, 15, 21, 6, 10, 15, 21,
];

const SINES: [u32; 64] = [
    0xd76aa478, 0xe8c7b756, 0x242070db, 0xc1bdceee, 0xf57c0faf, 0x4787c62a, 0xa8304613, 0xfd469501,
    0x698098d8, 0x8b44f7af, 0xffff5bb1, 0x895cd7be, 0x6b901122, 0xfd987193, 0xa679438e, 0x49b40821,
    0xf61e2562, 0xc040b340, 0x265e5a51, 0xe9b6c7aa, 0xd62f105d, 0x02441453, 0xd8a1e681, 0xe7d3fbc8,
    0x21e1cde6, 0xc33707d6, 0xf4d50d87, 0x455a14ed, 0xa9e3e905, 0xfcefa3f8, 0x676f02d9, 0x8d2a4c8a,
    0xfffa3942, 0x8771f681, 0x6d9d6122, 0xfde5380c, 0xa4beea44, 0x4bdecfa9, 0xf6bb4b60, 0xbebfbc70,
    0x289b7ec6, 0xeaa127fa, 0xd4ef3085, 0x04881d05, 0xd9d4d039, 0xe6db99e5, 0x1fa27cf8, 0xc4ac5665,
    0xf4292244, 0x432aff97, 0xab9423a7, 0xfc93a039, 0x655b59c3, 0x8f0ccc92, 0xffeff47d, 0x85845dd1,
    0x6fa87e4f, 0xfe2ce6e0, 0xa3014314, 0x4e0811a1, 0xf7537e82, 0xbd3af235, 0x2ad7d2bb, 0xeb86d391,
];

fn md5_digest(message: &[u8]) -> [u8; 16] {
    let mut state = [0x67452301u32, 0xefcdab89, 0x98badcfe, 0x10325476];
    let mut data = message.to_vec();
    let bit_length = (message.len() as u64).wrapping_mul(8);
    data.push(0x80);
    while data.len() % 64 != 56 {
        data.push(0);
    }
    data.extend_from_slice(&bit_length.to_le_bytes());
    for block in data.as_chunks::<64>().0 {
        let mut words = [0u32; 16];
        for (index, word) in words.iter_mut().enumerate() {
            *word = u32::from_le_bytes([
                block[index * 4],
                block[index * 4 + 1],
                block[index * 4 + 2],
                block[index * 4 + 3],
            ]);
        }
        let [mut a, mut b, mut c, mut d] = state;
        for round in 0..64 {
            let (f, g) = match round / 16 {
                0 => ((b & c) | (!b & d), round),
                1 => ((d & b) | (!d & c), (5 * round + 1) % 16),
                2 => (b ^ c ^ d, (3 * round + 5) % 16),
                _ => (c ^ (b | !d), (7 * round) % 16),
            };
            let rotated = a
                .wrapping_add(f)
                .wrapping_add(SINES[round])
                .wrapping_add(words[g])
                .rotate_left(SHIFTS[round]);
            a = d;
            d = c;
            c = b;
            b = b.wrapping_add(rotated);
        }
        state[0] = state[0].wrapping_add(a);
        state[1] = state[1].wrapping_add(b);
        state[2] = state[2].wrapping_add(c);
        state[3] = state[3].wrapping_add(d);
    }
    let mut digest = [0u8; 16];
    for (index, word) in state.iter().enumerate() {
        digest[index * 4..index * 4 + 4].copy_from_slice(&word.to_le_bytes());
    }
    digest
}

fn is_ascii_hex_digit(unit: u16) -> bool {
    matches!(unit, 0x30..=0x39 | 0x41..=0x46 | 0x61..=0x66)
}

impl MD5Hash {
    const DIGEST_SIZE: i32 = 16;

    pub fn new() -> Rc<Self> {
        Rc::new_cyclic(|this| MD5Hash {
            this: this.clone(),
            state: RefCell::new(vec![0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476]),
            message: RefCell::new(Cursor::new(Vec::new())),
        })
    }

    pub fn rc(&self) -> Rc<Self> {
        self.this
            .upgrade()
            .expect("The object is no longer shared.")
    }

    pub fn xor_reversed(&self, other: &Rc<MD5Hash>) {
        let size = MD5Hash::DIGEST_SIZE as usize;
        let mut mine = [0u8; 16];
        let mut theirs = [0u8; 16];
        {
            let state = self.state.borrow();
            let other_state = other.state.borrow();
            for index in 0..4 {
                mine[index * 4..index * 4 + 4].copy_from_slice(&state[index].to_le_bytes());
                theirs[index * 4..index * 4 + 4].copy_from_slice(&other_state[index].to_le_bytes());
            }
        }
        for index in 0..size {
            mine[index] ^= theirs[size - 1 - index];
        }
        let mut state = self.state.borrow_mut();
        for index in 0..4 {
            state[index] = u32::from_le_bytes([
                mine[index * 4],
                mine[index * 4 + 1],
                mine[index * 4 + 2],
                mine[index * 4 + 3],
            ]);
        }
    }

    pub fn add_data(&self, data: &[u8]) {
        self.message
            .borrow_mut()
            .write_all(data)
            .expect("A memory stream cannot fail.");
    }

    pub fn compute_value(&self) {
        let digest = {
            let message = self.message.borrow();
            md5_digest(message.get_ref())
        };
        let mut state = self.state.borrow_mut();
        for index in 0..4 {
            state[index] = u32::from_le_bytes([
                digest[index * 4],
                digest[index * 4 + 1],
                digest[index * 4 + 2],
                digest[index * 4 + 3],
            ]);
        }
    }

    pub fn as_string(&self) -> String {
        let state = self.state.borrow();
        format!(
            "{:08x}-{:08x}-{:08x}-{:08x}",
            state[0], state[1], state[2], state[3]
        )
    }

    pub fn from_string(&self, hash: &str) {
        let hash: Vec<u16> = hash.encode_utf16().collect();
        let mut position = 0usize;
        for index in 0..4 {
            if index > 0 {
                if position >= hash.len() || hash[position] != b'-' as u16 {
                    return;
                }
                position += 1;
            }
            while position < hash.len()
                && (hash[position] == b' ' as u16 || (0x09..=0x0D).contains(&hash[position]))
            {
                position += 1;
            }
            let mut negative = false;
            if position < hash.len()
                && (hash[position] == b'-' as u16 || hash[position] == b'+' as u16)
            {
                negative = hash[position] == b'-' as u16;
                position += 1;
            }
            if position + 1 < hash.len()
                && hash[position] == b'0' as u16
                && (hash[position + 1] | 0x20) == b'x' as u16
            {
                position += 2;
            }
            let start = position;
            let mut value: u64 = 0;
            while position < hash.len() && is_ascii_hex_digit(hash[position]) {
                let digit = hash[position];
                let number = if (0x30..=0x39).contains(&digit) {
                    (digit - 0x30) as u64
                } else {
                    ((digit | 0x20) - b'a' as u16 + 10) as u64
                };
                value = (value * 16 + number).min(u32::MAX as u64 + 1);
                position += 1;
            }
            if position == start {
                return;
            }
            let word = if value > u32::MAX as u64 {
                u32::MAX
            } else if negative {
                0u32.wrapping_sub(value as u32)
            } else {
                value as u32
            };
            self.state.borrow_mut()[index] = word;
        }
    }

    pub fn has_same_state(&self, other: &Rc<MD5Hash>) -> bool {
        *self.state.borrow() == *other.state.borrow()
    }
}
