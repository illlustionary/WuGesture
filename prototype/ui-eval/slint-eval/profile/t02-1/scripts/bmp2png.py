#!/usr/bin/env python3
"""Minimal stdlib-only BMP (32bpp BI_RGB, bottom-up) -> PNG converter for T0.2-1 evidence shots.

Usage: python bmp2png.py <in.bmp> <out.png> [--crop x,y,w,h] [--max-width N] [--scale-diff <in2.bmp>]

No third-party modules. RGB only (alpha ignored).
"""
import sys, struct, zlib


def read_bmp(path):
    data = open(path, "rb").read()
    assert data[:2] == b"BM", "not a BMP"
    offset = struct.unpack_from("<I", data, 10)[0]
    w, h = struct.unpack_from("<ii", data, 18)
    bpp = struct.unpack_from("<H", data, 28)[0]
    comp = struct.unpack_from("<I", data, 30)[0]
    assert bpp in (24, 32), f"unsupported bpp {bpp}"
    assert comp == 0, f"unsupported compression {comp}"
    topdown = h < 0
    h = abs(h)
    bpp_bytes = bpp // 8
    stride = ((w * bpp_bytes + 3) // 4) * 4
    rows = []
    for y in range(h):
        src_y = y if topdown else (h - 1 - y)
        base = offset + src_y * stride
        row = bytearray(w * 3)
        for x in range(w):
            p = base + x * bpp_bytes
            b, g, r = data[p], data[p + 1], data[p + 2]
            row[x * 3] = r
            row[x * 3 + 1] = g
            row[x * 3 + 2] = b
        rows.append(row)
    return w, h, rows


def write_png(path, w, h, rows):
    def chunk(tag, payload):
        c = struct.pack(">I", len(payload)) + tag + payload
        return c + struct.pack(">I", zlib.crc32(tag + payload) & 0xFFFFFFFF)

    raw = bytearray()
    for row in rows:
        raw.append(0)
        raw.extend(row)
    png = b"\x89PNG\r\n\x1a\n"
    png += chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0))
    png += chunk(b"IDAT", zlib.compress(bytes(raw), 9))
    png += chunk(b"IEND", b"")
    open(path, "wb").write(png)


def crop(rows, x, y, cw, ch):
    out = []
    for yy in range(y, min(y + ch, len(rows))):
        out.append(rows[yy][x * 3:(x + cw) * 3])
    return out


def nearest(rows, src_w, factor):
    if factor <= 1:
        return rows, src_w
    out = []
    for r in rows[::factor]:
        nr = bytearray()
        for x in range(0, len(r) // 3, factor):
            nr.extend(r[x * 3:x * 3 + 3])
        out.append(nr)
    return out, (src_w + factor - 1) // factor


def main():
    args = sys.argv[1:]
    if len(args) < 2:
        print(__doc__)
        sys.exit(2)
    src, dst = args[0], args[1]
    w, h, rows = read_bmp(src)
    if "--crop" in args:
        x, y, cw, ch = [int(v) for v in args[args.index("--crop") + 1].split(",")]
        rows = crop(rows, x, y, cw, ch)
        w = min(cw, w - x)
        h = len(rows)
    if "--scale" in args:
        f = int(args[args.index("--scale") + 1])
        rows, w = nearest(rows, w, f)
        h = len(rows)
    if "--max-width" in args:
        mw = int(args[args.index("--max-width") + 1])
        if w > mw:
            f = (w + mw - 1) // mw
            rows, w = nearest(rows, w, f)
            h = len(rows)
    write_png(dst, w, h, rows)
    # Report nonblack + mean luma for sanity
    nb = 0
    total = 0
    lsum = 0.0
    for r in rows:
        for i in range(0, len(r), 3):
            rr, gg, bb = r[i], r[i + 1], r[i + 2]
            l = 0.2126 * rr + 0.7152 * gg + 0.0722 * bb
            lsum += l
            total += 1
            if l > 8:
                nb += 1
    print(f"PNG {dst} {w}x{h} nonblack_pct={nb / max(1, total) * 100:.2f} mean_luma={lsum / max(1, total):.2f}")


if __name__ == "__main__":
    main()
