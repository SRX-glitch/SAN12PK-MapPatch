"""시나리오 파일(Scenario*.dat) 구획 풀기/다시 암호화. 근거: ANALYSIS.md 76절.
사용: python s12scen.py <Scenario파일> [구획을 풀어 놓을 폴더]   (원본은 읽기만 함)"""
import os, struct, sys

M = 0xffffffff

def crypt(b):
    """반에디터 0x407410 과 같은 XOR. 같은 함수로 풀고 다시 암호화한다."""
    b = bytearray(b); s = 0xe0a; i = 0; n = len(b)
    while i < n:
        s = (s * 0x6c078965 + 0x3039) & M
        two = n - i > 1 and s & 0x10000
        if n - i > 1:
            s = (s * 0x6c078965 + 0x3039) & M
        if two:
            b[i] ^= (s >> 16) & 255; b[i + 1] ^= s >> 24; i += 2
        else:
            b[i] ^= ((s >> 24) ^ (s >> 16)) & 255; i += 1
    return bytes(b)

def load(path):
    """[(구획 번호, 시작, 끝, 푼 자료)]"""
    d = open(path, 'rb').read()
    if d[:4] != b'ILNK': raise ValueError('ILNK 파일이 아님')
    n = struct.unpack_from('<I', d, 4)[0]
    o = list(struct.unpack_from('<%dI' % n, d, 8)) + [len(d)]
    ids = struct.unpack_from('<%dI' % (n - 1), d, o[0])
    return [(i, a, b, crypt(d[a:b])) for i, a, b in zip(ids, o[1:], o[2:])]

if __name__ == '__main__':
    out = sys.argv[2] if len(sys.argv) > 2 else None
    raw = open(sys.argv[1], 'rb').read()
    for i, a, b, x in load(sys.argv[1]):
        assert crypt(x) == raw[a:b]
        print('%#04x  %#08x  %d바이트' % (i, a, b - a))
        if out:
            os.makedirs(out, exist_ok=True); open(os.path.join(out, '%02x.bin' % i), 'wb').write(x)
