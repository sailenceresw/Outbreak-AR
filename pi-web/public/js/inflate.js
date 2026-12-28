// Unpacks gzip on the phone itself, so the models stay small on every host and on phones without DecompressionStream.
const LENGTHS = [3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31, 35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258];
const LENGTH_BITS = [0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0];
const DISTANCES = [1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193, 257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577];
const DISTANCE_BITS = [0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6, 7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13];
const ORDER = [16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15];
const LONGEST = 15;

// a table as long as the longest code: look at that many bits and get the symbol and how many bits it used
function table(sizes) {
  const found = new Uint16Array(1 << LONGEST);
  let code = 0;
  for (let size = 1; size <= LONGEST; size++) {
    for (let symbol = 0; symbol < sizes.length; symbol++) {
      if (sizes[symbol] !== size) continue;
      let turned = 0;
      for (let bit = 0; bit < size; bit++) turned |= ((code >> bit) & 1) << (size - 1 - bit);
      for (let at = turned; at < found.length; at += 1 << size) found[at] = (symbol << 4) | size;
      code++;
    }
    code <<= 1;
  }
  return found;
}
const plain = () => [table([...Array(144).fill(8), ...Array(112).fill(9), ...Array(24).fill(7), ...Array(8).fill(8)]), table(Array(30).fill(5))];

const isGzip = (data) => data[0] === 0x1f && data[1] === 0x8b;

// Returns the unpacked bytes. Anything that isn't gzip (a host may have unpacked it already) comes back as it was.
export function inflate(data) {
  if (!isGzip(data)) return data;
  if (data[3] !== 0) throw new Error('gzip with extras is not supported');
  const out = new Uint8Array(new DataView(data.buffer, data.byteOffset).getUint32(data.length - 4, true));
  let from = 10, held = 0, bits = 0, to = 0;
  const need = (count) => { while (bits < count) { held |= (data[from++] || 0) << bits; bits += 8; } };
  const take = (count) => {
    need(count);
    const value = held & ((1 << count) - 1);
    held >>>= count;
    bits -= count;
    return value;
  };
  const next = (codes) => {
    need(LONGEST);
    const hit = codes[held & 0x7fff], size = hit & 15;
    if (!size) throw new Error('damaged file');
    held >>>= size;
    bits -= size;
    return hit >> 4;
  };
  const dynamic = () => {
    const words = take(5) + 257, ways = take(5) + 1, count = take(4) + 4, small = Array(19).fill(0), sizes = [];
    for (let i = 0; i < count; i++) small[ORDER[i]] = take(3);
    const codes = table(small);
    while (sizes.length < words + ways) {
      const symbol = next(codes);
      if (symbol < 16) sizes.push(symbol);
      else {
        const value = symbol === 16 ? sizes.at(-1) : 0;
        let again = symbol === 16 ? 3 + take(2) : symbol === 17 ? 3 + take(3) : 11 + take(7);
        while (again--) sizes.push(value);
      }
    }
    return [table(sizes.slice(0, words)), table(sizes.slice(words))];
  };
  for (let last = false; !last;) {
    last = take(1) === 1;
    const kind = take(2);
    if (kind === 0) {
      // stored as it is, from the next whole byte
      from -= bits >> 3;
      held = bits = 0;
      const size = data[from] | (data[from + 1] << 8);
      out.set(data.subarray(from + 4, from + 4 + size), to);
      from += 4 + size;
      to += size;
      continue;
    }
    const [words, ways] = kind === 1 ? plain() : dynamic();
    for (let symbol = next(words); symbol !== 256; symbol = next(words)) {
      if (symbol < 256) { out[to++] = symbol; continue; }
      const size = LENGTHS[symbol - 257] + take(LENGTH_BITS[symbol - 257]), way = next(ways);
      const back = DISTANCES[way] + take(DISTANCE_BITS[way]);
      if (back > to || to + size > out.length) throw new Error('damaged file');
      for (let i = 0; i < size; i++, to++) out[to] = out[to - back];
    }
  }
  if (to !== out.length) throw new Error('damaged file');
  return out;
}
