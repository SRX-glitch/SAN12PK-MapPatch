"""LZP2 해제 (exe 0x5485e0). 머리 16바이트: 'LZP2', float 1.01, u32 해제 크기, u32 압축 크기."""
import struct, sys

def unpack(b):
    assert b[:4] == b'LZP2'
    size = struct.unpack_from('<I', b, 8)[0]
    out = bytearray(size); o = 0; i = 16
    while True:
        c = b[i]; i += 1
        if c == 0:
            break
        if c & 0x80:                       # 되참조: 길이 3~18, 거리 1~2048
            d = ((c & 7) << 8 | b[i]) + 1; i += 1
            n = ((c >> 3) & 15) + 3
            for k in range(n):
                out[o] = out[o - d]; o += 1
        elif c & 0x40:                     # 한 바이트 채움
            n = ((c & 0x3f) << 8 | b[i]) + 4
            out[o:o + n] = bytes([b[i + 1]]) * n; o += n; i += 2
        else:                              # 그대로 복사
            out[o:o + c] = b[i:i + c]; o += c; i += c
    assert o == size, (o, size)
    return bytes(out)

def pack(d):
    """채움(같은 바이트 4개 이상)과 그대로 복사만 쓰는 단순 압축. 원본보다 크지만 엔진은 그대로 읽는다."""
    import numpy as np
    a = np.frombuffer(d, np.uint8)
    cut = np.flatnonzero(np.diff(a)) + 1
    st = np.concatenate([[0], cut]); ln = np.diff(np.concatenate([st, [len(a)]]))
    out = bytearray(b'LZP2' + struct.pack('<fII', 1.01, len(d), 0))
    lit = bytearray()
    def flush():
        for k in range(0, len(lit), 63):
            c = lit[k:k + 63]; out.append(len(c)); out.extend(c)
        lit.clear()
    for s_, n in zip(st.tolist(), ln.tolist()):
        if n < 4:
            lit.extend(d[s_:s_ + n]); continue
        flush(); v = d[s_]
        while n >= 4:
            m = min(n, 0x3fff + 4)
            if n - m in (1, 2, 3): m = n - 4 if n - 4 >= 4 else m
            out.append(0x40 | (m - 4) >> 8); out.append((m - 4) & 255); out.append(v); n -= m
        lit.extend(bytes([v]) * n)
    flush(); out.append(0)
    struct.pack_into('<I', out, 12, len(out) - 16)
    return bytes(out)


def split(d, nrec):
    """해제된 데이터 -> (색 스프라이트 목록 [h,w,4 BGRA], 레코드별 깊이 그림 목록 [h,w] u32)"""
    import numpy as np
    n = struct.unpack_from('<I', d)[0]; o = 4; C = []; D = []
    for i in range(n):
        w, h = struct.unpack_from('<II', d, o); o += 8
        C.append(np.frombuffer(d, np.uint8, w * h * 4, o).reshape(h, w, 4)); o += w * h * 4
    for i in range(nrec):
        w, h = struct.unpack_from('<II', d, o); o += 8
        D.append(np.frombuffer(d, '<u4', w * h, o).reshape(h, w)); o += w * h * 4
    assert o == len(d), (o, len(d))
    return C, D


def join(C, D):
    import numpy as np
    out = [struct.pack('<I', len(C))]
    for a in C:
        out += [struct.pack('<II', a.shape[1], a.shape[0]), np.ascontiguousarray(a).tobytes()]
    for a in D:
        out += [struct.pack('<II', a.shape[1], a.shape[0]), np.ascontiguousarray(a, '<u4').tobytes()]
    return b''.join(out)


if __name__ == '__main__':
    import s12map
    g = s12map.Game()
    d = unpack(g.read(int(sys.argv[1], 0)))
    open(sys.argv[2], 'wb').write(d)
    print(len(d))
