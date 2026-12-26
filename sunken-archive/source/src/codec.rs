//! SAR block codec. No external compressor or decompressor.
use anyhow::{Result, bail, ensure};
use std::{cmp::Reverse, collections::BinaryHeap};
pub const BLOCK: usize = 1 << 20;
const HASH: usize = 1 << 17;

fn var(mut n: usize, out: &mut Vec<u8>) {
    while n >= 128 {
        out.push(n as u8 | 128);
        n >>= 7
    }
    out.push(n as u8);
}
fn take(s: &mut &[u8], n: usize) -> Result<Vec<u8>> {
    ensure!(s.len() >= n, "블록이 잘렸습니다");
    let v = s[..n].to_vec();
    *s = &s[n..];
    Ok(v)
}
fn byte(s: &mut &[u8]) -> Result<usize> {
    let (&v, t) = s
        .split_first()
        .ok_or_else(|| anyhow::anyhow!("잘린 코드"))?;
    *s = t;
    Ok(v as usize)
}
fn number(s: &mut &[u8]) -> Result<usize> {
    let mut n = 0;
    for b in [0, 7, 14, 21] {
        let v = byte(s)?;
        n |= (v & 127) << b;
        if v < 128 {
            return Ok(n);
        }
    }
    bail!("잘못된 길이")
}

// Canonical prefix codes in symbol order, limited to 14 bits.
fn codes(lengths: &[u8; 256]) -> Option<[u32; 256]> {
    let mut code = 0u32;
    let mut table = [0; 256];
    for len in 1..=14 {
        code <<= 1;
        for (i, &l) in lengths.iter().enumerate() {
            if l == len {
                if code >= 1 << len {
                    return None;
                }
                table[i] = code;
                code += 1;
            }
        }
    }
    Some(table)
}
fn entropy(src: &[u8]) -> Option<Vec<u8>> {
    if src.len() < 256 {
        return None;
    }
    let mut freq = [0usize; 256];
    for &v in src {
        freq[v as usize] += 1;
    }
    let mut heap = BinaryHeap::new();
    for (i, &n) in freq.iter().enumerate() {
        if n != 0 {
            heap.push(Reverse((n, i)))
        }
    }
    let mut parent = [0usize; 512];
    let mut next = 256;
    while heap.len() > 1 {
        let Reverse((a, x)) = heap.pop()?;
        let Reverse((b, y)) = heap.pop()?;
        parent[x] = next;
        parent[y] = next;
        heap.push(Reverse((a + b, next)));
        next += 1;
    }
    let mut lens = [0u8; 256];
    let mut bits = 0;
    for (i, &n) in freq.iter().enumerate() {
        if n == 0 {
            continue;
        }
        let mut j = i;
        let mut len = 0;
        while parent[j] != 0 {
            j = parent[j];
            len += 1;
            if len > 14 {
                return None;
            }
        }
        lens[i] = len.max(1);
        bits += n * lens[i] as usize;
    }
    if 132 + bits.div_ceil(8) >= src.len() {
        return None;
    }
    let table = codes(&lens)?;
    let mut out = Vec::with_capacity(128 + bits.div_ceil(8));
    for p in lens.as_chunks::<2>().0 {
        out.push((p[0] << 4) | p[1])
    }
    let (mut buf, mut used) = (0u32, 0);
    for &v in src {
        let i = v as usize;
        buf = (buf << lens[i]) | table[i];
        used += lens[i];
        while used >= 8 {
            used -= 8;
            out.push((buf >> used) as u8)
        }
    }
    if used != 0 {
        out.push((buf << (8 - used)) as u8)
    }
    Some(out)
}
fn stream(data: &[u8], out: &mut Vec<u8>, allow: bool) {
    if let Some(v) = allow.then(|| entropy(data)).flatten() {
        var(data.len() * 2 + 1, out);
        var(v.len(), out);
        out.extend(v)
    } else {
        var(data.len() * 2, out);
        out.extend_from_slice(data)
    }
}
fn unstream(s: &mut &[u8]) -> Result<Vec<u8>> {
    let tag = number(s)?;
    let size = tag >> 1;
    ensure!(size <= BLOCK, "스트림 크기 오류");
    if tag & 1 == 0 {
        return take(s, size);
    }
    let n = number(s)?;
    ensure!(n >= 128 && n <= s.len(), "코드표 크기 오류");
    let (data, rest) = s.split_at(n);
    *s = rest;
    let mut lens = [0; 256];
    for (i, &v) in data[..128].iter().enumerate() {
        lens[i * 2] = v >> 4;
        lens[i * 2 + 1] = v & 15
    }
    ensure!(!lens.contains(&15), "코드 길이 오류");
    let table = codes(&lens).ok_or_else(|| anyhow::anyhow!("코드표 오류"))?;
    let mut lut = vec![(0u8, 0u8); 1 << 14];
    for (i, &len) in lens.iter().enumerate() {
        if len > 0 {
            let first = (table[i] << (14 - len)) as usize;
            lut[first..first + (1 << (14 - len))].fill((i as u8, len))
        }
    }
    let mut out = Vec::with_capacity(size);
    let mut pos = 128 * 8;
    for _ in 0..size {
        let k = pos / 8;
        ensure!(k < n, "잘린 비트열");
        let w = ((data[k] as usize) << 16)
            | ((*data.get(k + 1).unwrap_or(&0) as usize) << 8)
            | (*data.get(k + 2).unwrap_or(&0) as usize);
        let (v, len) = lut[(w >> (10 - pos % 8)) & 16383];
        ensure!(len != 0, "잘못된 비트열");
        out.push(v);
        pos += len as usize;
    }
    ensure!(pos.div_ceil(8) == n, "비트열 길이 오류");
    Ok(out)
}

fn hash(data: &[u8], i: usize) -> usize {
    let v = u32::from_le_bytes(data[i..i + 4].try_into().unwrap());
    (v.wrapping_mul(0x9e3779b1) >> 15) as usize
}
fn literal(mut n: usize, ops: &mut Vec<u8>) {
    while n != 0 {
        let count = n.min(128);
        ops.push((count - 1) as u8);
        n -= count
    }
}
pub fn pack(data: &[u8], level: u8) -> Vec<u8> {
    if level == 0 || data.len() < 12 {
        return data.to_vec();
    }
    let depth = match level {
        1 => 1,
        2 => 6,
        _ => 42,
    };
    let mut head = vec![u32::MAX; HASH];
    let mut prev = vec![u32::MAX; if depth > 1 { data.len() } else { 0 }];
    let (mut cmd, mut plain) = (Vec::new(), Vec::new());
    let (mut i, mut anchor, mut last) = (0, 0, 0);
    while i + 4 <= data.len() {
        let key = hash(data, i);
        let mut j = head[key] as usize;
        if depth > 1 {
            prev[i] = head[key]
        }
        head[key] = i as u32;
        let (mut best, mut dist) = (3, 0);
        for _ in 0..depth {
            if j >= i || i + best >= data.len() {
                break;
            }
            if data[i + best] == data[j + best] && data[i..i + 4] == data[j..j + 4] {
                let mut n = 4;
                while i + n + 8 <= data.len() && data[i + n..i + n + 8] == data[j + n..j + n + 8] {
                    n += 8
                }
                while i + n < data.len() && data[i + n] == data[j + n] {
                    n += 1
                }
                if n > best {
                    best = n;
                    dist = i - j;
                    if n >= 256 {
                        break;
                    }
                }
            }
            if depth == 1 {
                break;
            }
            j = prev[j] as usize;
        }
        if best == 3 || (best == 4 && dist > 65536 && dist != last) {
            i += 1;
            continue;
        }
        literal(i - anchor, &mut cmd);
        plain.extend_from_slice(&data[anchor..i]);
        let width = if last == dist {
            0
        } else if dist <= 256 {
            1
        } else if dist <= 65536 {
            2
        } else {
            3
        };
        cmd.push(128 | (width as u8) << 5 | (best - 4).min(31) as u8);
        if best >= 35 {
            var(best - 35, &mut cmd)
        }
        cmd.extend_from_slice(&(dist - 1).to_le_bytes()[..width]);
        last = dist;
        let end = i + best;
        if depth > 1 {
            let step = if level == 2 { 3 } else { 1 };
            for k in (i + 1..end.min(data.len() - 3)).step_by(step) {
                let h = hash(data, k);
                prev[k] = head[h];
                head[h] = k as u32;
            }
        }
        i = end;
        anchor = i;
    }
    literal(data.len() - anchor, &mut cmd);
    plain.extend_from_slice(&data[anchor..]);
    let mut out = Vec::new();
    stream(&cmd, &mut out, level > 1);
    stream(&plain, &mut out, level > 1);
    if out.len() >= data.len() {
        data.to_vec()
    } else {
        out
    }
}

pub fn unpack(mut s: &[u8], size: usize) -> Result<Vec<u8>> {
    ensure!(size <= BLOCK && s.len() <= size, "블록 크기 오류");
    if s.len() == size {
        return Ok(s.to_vec());
    }
    let ops = unstream(&mut s)?;
    let plain = unstream(&mut s)?;
    ensure!(s.is_empty(), "추가 데이터 오류");
    let mut p = &ops[..];
    let mut q = &plain[..];
    let mut out = Vec::with_capacity(size);
    let mut dist = 0;
    while !p.is_empty() {
        let tag = byte(&mut p)?;
        if tag < 128 {
            let n = tag + 1;
            ensure!(n <= q.len() && n <= size - out.len(), "리터럴 오류");
            out.extend_from_slice(&q[..n]);
            q = &q[n..];
        } else {
            let width = (tag >> 5) & 3;
            let mut n = (tag & 31) + 4;
            if n == 35 {
                n += number(&mut p)?
            }
            if width != 0 {
                dist = 1;
                for k in 0..width {
                    dist += byte(&mut p)? << (k * 8)
                }
            }
            ensure!(
                dist != 0 && dist <= out.len() && n <= size - out.len(),
                "반복 참조 오류"
            );
            let mut span = dist;
            while n > 0 {
                let a = out.len() - span;
                let count = n.min(span);
                out.extend_from_within(a..a + count);
                span += count;
                n -= count
            }
        }
    }
    ensure!(out.len() == size && q.is_empty(), "복원 크기 오류");
    Ok(out)
}

#[test]
fn roundtrip() {
    let mut seed = 1u32;
    for n in [0, 1, 4, 11, 12, 35, 128, 512, 4097, 65536, BLOCK] {
        for mask in [0, 3, 31, 255] {
            let d: Vec<_> = (0..n)
                .map(|_| {
                    seed = seed.wrapping_mul(1664525).wrapping_add(1013904223);
                    (seed >> 24) as u8 & mask
                })
                .collect();
            for level in 0..=3 {
                let v = pack(&d, level);
                assert_eq!(unpack(&v, n).unwrap(), d);
            }
        }
    }
}
