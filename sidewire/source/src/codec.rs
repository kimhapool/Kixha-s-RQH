//! Independent, bounded blocks. Never share a compression context between files.
use crate::lanes::PIECE;
use anyhow::{Result, ensure};
use lz4_flex::block::{compress_into, decompress_into, get_maximum_output_size};

#[derive(Default)]
pub struct Encoder {
    scratch: Vec<u8>,
    misses: u8,
    bypass: usize,
}
impl Encoder {
    pub fn pack<'a>(&'a mut self, block: &[u8]) -> Option<&'a [u8]> {
        if self.bypass > 0 {
            self.bypass = self.bypass.saturating_sub(block.len());
            return None;
        }
        if block.len() < 512 || block.len() > PIECE {
            return None;
        }
        let bound = get_maximum_output_size(block.len()) + 4;
        if self.scratch.len() < bound {
            self.scratch.resize(bound, 0)
        }
        self.scratch[..4].copy_from_slice(&(block.len() as u32).to_be_bytes());
        let n = compress_into(block, &mut self.scratch[4..]).ok()? + 4;
        if n > block.len() - block.len() / 32 {
            self.misses = self.misses.saturating_add(1);
            if self.misses >= 3 {
                self.bypass = 256 * 1024;
            }
            return None;
        }
        self.misses = 0;
        Some(&self.scratch[..n])
    }
}
pub fn unpack<'a>(bytes: &[u8], scratch: &'a mut Vec<u8>) -> Result<&'a [u8]> {
    ensure!((5..=PIECE).contains(&bytes.len()), "compressed block");
    let len = u32::from_be_bytes(bytes[..4].try_into()?) as usize;
    ensure!(bytes.len() < len && len <= PIECE, "expanded size");
    scratch.resize(len, 0);
    ensure!(
        decompress_into(&bytes[4..], scratch)? == len,
        "invalid block"
    );
    Ok(scratch)
}
#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn bounded_decoding() -> Result<()> {
        let data = vec![9; PIECE];
        let mut enc = Encoder::default();
        let mut scratch = Vec::new();
        let packed = enc.pack(&data).unwrap();
        assert_eq!(unpack(packed, &mut scratch)?, data);
        assert!(unpack(&packed[..packed.len() / 2], &mut scratch).is_err());
        assert!(unpack(&[255; 16], &mut scratch).is_err());
        assert!(unpack(&[0; 4], &mut scratch).is_err());
        assert!(scratch.len() <= PIECE);
        Ok(())
    }
    #[test]
    fn incompressible_and_mixed() {
        let mut enc = Encoder::default();
        let mut data = vec![0; PIECE];
        ring::rand::SecureRandom::fill(&ring::rand::SystemRandom::new(), &mut data).unwrap();
        for _ in 0..3 {
            assert!(enc.pack(&data).is_none());
        }
        assert_ne!(enc.bypass, 0);
        data.fill(0);
        assert!((0..12).any(|_| enc.pack(&data).is_some()));
    }
}
