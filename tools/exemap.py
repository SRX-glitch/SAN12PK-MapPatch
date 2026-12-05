"""와룡패치 실행 파일(CostModZ)의 코드 주소를 다른 판 실행 파일(일본판 San12PK.exe 등)의 주소로 옮긴다.

기준 exe 에서 그 자리의 명령 몇 개를 뜯어, 절대 주소·호출 거리처럼 판마다 달라지는 부분만 가린 서명을 만들고
대상 exe 의 .text 에서 그 서명이 «정확히 한 곳»에 있을 때만 주소를 돌려준다.
"""
import re, struct
from capstone import Cs, CS_ARCH_X86, CS_MODE_32


class Mapper:
    def __init__(s, ref, tgt):
        s.ref, s.tgt = ref, tgt
        s.md = Cs(CS_ARCH_X86, CS_MODE_32); s.md.detail = True
        n, va, vs, ra, rs = tgt.sec('.text')
        s.text, s.tbase = tgt.d[ra:ra + rs], tgt.base + va
        s.same = ref.d == tgt.d

    def sig(s, va, size):
        """va 부터 size 바이트 이상을 덮는 명령들의 (바이트, 가림) 목록"""
        o = s.ref.va2off(va)
        out = bytearray(); mask = bytearray()
        for ins in s.md.disasm(s.ref.d[o:o + size + 32], va):
            b = bytearray(ins.bytes); m = bytearray(b'\1' * len(b))
            enc = ins.disp_offset, ins.disp_size, ins.imm_offset, ins.imm_size
            if ins.mnemonic in ('call', 'jmp') or ins.mnemonic.startswith('j'):
                if ins.imm_size == 4:
                    m[ins.imm_offset:ins.imm_offset + 4] = bytes(4)
            else:
                for off, sz in ((enc[0], enc[1]), (enc[2], enc[3])):
                    if sz == 4 and off:
                        v = struct.unpack_from('<I', b, off)[0]
                        if 0x400000 <= v < 0x40000000:          # 절대 주소
                            m[off:off + 4] = bytes(4)
            out += b; mask += m
            if len(out) >= size:
                break
        return bytes(out), bytes(mask)

    def code(s, va, before=24, after=40):
        """기준 exe 의 코드 주소 va -> 대상 exe 의 주소. 앞쪽 문맥은 명령 경계를 모르므로 뒤쪽 서명만 쓰고,
        모자라면 길이를 늘린다."""
        if s.same:
            return va
        for size in (after, 64, 96, 160):
            b, m = s.sig(va, size)
            pat = b''.join(re.escape(bytes([x])) if k else b'.' for x, k in zip(b, m))
            hits = [h.start() for h in re.finditer(pat, s.text, re.S)]
            if len(hits) == 1:
                return s.tbase + hits[0]
            if not hits:
                break
        raise ValueError('주소 %x 를 대상 실행 파일에서 못 찾음(후보 %d곳)' % (va, len(hits)))
