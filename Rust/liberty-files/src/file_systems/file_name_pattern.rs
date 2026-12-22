use liberty_platform::to_upper_ordinal;

const DOS_STAR: char = '<';
const DOS_QM: char = '>';
const DOS_DOT: char = '"';

pub(crate) fn matches(pattern: &str, name: &str) -> bool {
    let expression = translate(pattern);
    let expression: Vec<char> = expression.chars().map(to_upper_ordinal).collect();
    let name: Vec<char> = name.chars().map(to_upper_ordinal).collect();
    matches_at(&expression, &name)
}

fn translate(expression: &str) -> String {
    if expression.is_empty() || expression == "*" || expression == "*.*" {
        return "*".to_string();
    }
    let characters: Vec<char> = expression.chars().collect();
    let mut translated: Vec<char> = Vec::with_capacity(characters.len());
    for (index, &character) in characters.iter().enumerate() {
        match character {
            '.' => {
                if index >= 1 && index == characters.len() - 1 && characters[index - 1] == '*' {
                    let last = translated.len() - 1;
                    translated[last] = DOS_STAR;
                } else if index < characters.len() - 1
                    && (characters[index + 1] == '?' || characters[index + 1] == '*')
                {
                    translated.push(DOS_DOT);
                } else {
                    translated.push('.');
                }
            }
            '?' => translated.push(DOS_QM),
            _ => translated.push(character),
        }
    }
    translated.into_iter().collect()
}

fn matches_at(expression: &[char], name: &[char]) -> bool {
    let Some((&first, rest)) = expression.split_first() else {
        return name.is_empty();
    };
    match first {
        '*' => (0..=name.len()).any(|skip| matches_at(rest, &name[skip..])),
        DOS_STAR => {
            let limit = name
                .iter()
                .rposition(|&character| character == '.')
                .map_or(name.len(), |last| last + 1);
            (0..=limit).any(|skip| matches_at(rest, &name[skip..]))
        }
        DOS_QM => match name.first() {
            Some(&character) if character != '.' => matches_at(rest, &name[1..]),
            _ => matches_at(rest, name),
        },
        DOS_DOT => match name.first() {
            Some('.') => matches_at(rest, &name[1..]),
            None => matches_at(rest, name),
            _ => false,
        },
        _ => name.first() == Some(&first) && matches_at(rest, &name[1..]),
    }
}
