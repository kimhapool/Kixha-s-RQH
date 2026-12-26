# SAR v1

SAR is a standalone format. Its encoder and decoder live in src/codec.rs. It uses familiar dictionary matching and canonical Huffman coding with its own command layout and two separate byte streams. It does not wrap ZIP, 7z or an external compression library. Incompatibility is a file format property. It does not provide secrecy.

## Container

All fixed integers are unsigned little-endian unless specified. The 33-byte header contains magic 53 41 52 1A 0D 0A 01 00, a one-byte flag (0 plain, 1 password), a random 16-byte salt and the 64-bit absolute index offset. Entry data follows in catalog order. The final 32 bytes are BLAKE3(header || stored index).

The index is UTF-8 JSON before optional encryption. It stores the compression level and ordered entries with name, dir, size, stored, modified (signed Unix seconds) and hash (lowercase BLAKE3 of the original file, empty for directories). Parent directories come before their children. Names use / separators. No absolute paths, Windows device names, traversal, duplicates or links. The current implementation limits the index to 64 MiB and 300,000 entries.

Files are split at 1 MiB boundaries, without inter-block references. Each block starts with its 32-bit payload length. A directory or empty file occupies no blocks. Stored size includes all length words and tags. A decrypted payload as long as the expected original block is raw. A shorter payload is compressed. Larger payloads are invalid.

## Block grammar

Unsigned variable integers use little-endian groups of 7 bits, with bit 7 set for continuation. Each compressed block holds a command stream then a literal stream. For each stream, write a variable integer of twice its decoded byte length plus a flag. For flag 0, append the stream verbatim. For flag 1, append the variable encoded length then that many encoded bytes. The first 128 encoded bytes hold canonical code lengths for 256 symbols, even symbol in the high nibble. Zero means absent. Maximum length is 14. Assign codes by increasing length then symbol. Bits are MSB first, with zero padding to a byte boundary.

Commands below 128 consume command + 1 literal bytes. For other commands, bits 6–5 give the number of following distance bytes. Bits 4–0 plus four give match length. For length 35 add a variable integer extension before reading the distance. A width of zero reuses the previous match distance. Otherwise read a little-endian integer and add one. Copy from that distance behind the output cursor, allowing overlap. Both streams must be exhausted at the expected decoded length.

## Optional password protection

Argon2id v19 with 19,456 KiB, 2 passes and 1 lane derives a 32-byte key from the UTF-8 password and salt. XChaCha20-Poly1305 appends a 16-byte tag. The nonce is salt followed by the 64-bit absolute block length-word offset, or zero for the index. Associated data is the eight magic bytes for a block and the entire finalized header for the index. No password recovery. The header and record lengths remain visible. Plain archives have corruption checks only. No independent security audit has been performed.

