"""맵별 AI 작전 자료(파일 0x29b)를 고친 내용을 newmaps.json 의 "AiPatch"(오프셋·값 목록)로 적는다.  python aiplan.py
지점 레코드(60B): +0 x, +4 y, +8 층별 가중치(8B), +0x10 층별 우선순위(8B), +0x18 층별 공격측 허용(8B),
                  +0x20 경로 순번(8B), +0x28 표시, +0x2c 짝 지점, +0x30, +0x34 성문 방향(0 서 1 동 2 북 3 남)"""
import json, struct
import aidump, newmap

def P(k, x=None, y=None, L=None, pri=None, atk=None, fl=None, f30=None, f34=None):
    """지점 k 를 고친다. L/pri/atk 는 {층: 값}"""
    def ed(r):
        if x is not None: struct.pack_into('<2i', r, 0, x, y)
        for off, dd in ((8, L), (0x10, pri), (0x18, atk)):
            for layer, val in (dd or {}).items(): r[off + layer] = val
        if fl is not None: struct.pack_into('<i', r, 0x28, fl)
        if f30 is not None: struct.pack_into('<i', r, 0x30, f30)
        if f34 is not None: struct.pack_into('<i', r, 0x34, f34)
    return k, ed

def MV(src, dst):
    """지점 src 를 칸 dst 로 통째로 옮기고 src 는 빈 칸으로(16칸 배치에서만: dst 는 9~14 의 추가 칸)"""
    return ('mv', src, dst)

# 변형 -> 고칠 내용
PLANS = {
    # 진양: 지점 7(서북 길목 110,90 — 병법진 고지 북서쪽, 전선 5층) 을 새 관문(99,98) 자리의 «바깥 성문» 지점으로 돌린다.
    # 표시·+0x34 는 다른 맵의 바깥 성문(장안 지점 4, 한중 지점 4: 0x10ca / 남향 3)을 본뜸. 5층 가중치 2 -> 6 (같은 층의 지점 4·5 는 1 씩 → 병력의 3/4).
    # (진양이 한중 맵으로 바뀌면서 뺌 — 성벽·관문판 진양으로 돌아가면 되살릴 것)
    # 6: [P(7, 99, 98, L={5: 6}, fl=0x10ca, f34=3)],
    # 소패(← 대전 팔진): 원본 팔진 자료는 ① 남쪽 진(지점 7)의 층 가중치가 전부 0 이라 병력 배분에서 빠지고
    # ② 진 지점에 «점령 대상»(0x20) 표시가 없어 이미 차지한 진에도 계속 병력을 배정한다.
    # → 지점 7 을 이웃 진(지점 5·6)과 같은 2층에 올리고, 중립 진 지점 1·4·6·7 에 0x20 을 준다(대전 도하의 진 지점과 같은 방식).
    #   강릉은 같은 맵을 원본 자료 그대로 쓰므로 비교 기준이 된다.
    9: [P(1, fl=0x20), P(4, fl=0x20), P(6, fl=0x20), P(7, L={2: 1}, atk={2: 1}, fl=0x20),
        # 추가 칸 시험: 북서 진(지점 4)과 남쪽 진(지점 7)을 늘어난 칸 10·9 로 옮긴다. AI 가 이 두 진을 전처럼 공략하면 추가 칸이 동작하는 것.
        MV(4, 10), MV(7, 9)],
}

def main():
    cfg = json.load(open(newmap.CFG, encoding='utf-8'))
    g = aidump.g
    for v, plan in PLANS.items():
        c = cfg[str(v)]
        b = newmap.cf_num(c.get('clone', v))
        m = c.get('AiMap', 27 + b - 1 if b else c.get('fbase', g.fbase[v]) - 1)
        f = aidump.B[m * 600:m * 600 + 600]
        old = f[:540] + bytes(360) + f[540:]          # 16칸 배치: 게임 쪽 훅이 지점 9 를 칸 15 로 옮긴 뒤의 모습
        new = bytearray(old)
        for it in plan:
            if it[0] == 'mv':
                _, a, b = it
                assert 9 <= b <= 14 and not any(new[b * 60:b * 60 + 60])
                assert not any(struct.unpack_from('<2i', new, q * 60 + 0x2c)[j] == a for q in range(16) for j in (0, 1)
                               if q != a and any(new[q * 60:q * 60 + 8])), '다른 지점이 번호로 가리키는 지점은 못 옮긴다'
                new[b * 60:b * 60 + 60] = new[a * 60:a * 60 + 60]; new[a * 60:a * 60 + 60] = bytes(60)
            else:
                k, ed = it
                r = bytearray(new[k * 60:k * 60 + 60]); ed(r); new[k * 60:k * 60 + 60] = r
        c['AiPatch'] = [[i, new[i]] for i in range(960) if new[i] != old[i]]
        print('변형 %d: 자료 %d, %d바이트 고침 %s' % (v, m, len(c['AiPatch']), c['AiPatch']))
    json.dump(cfg, open(newmap.CFG, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

if __name__ == '__main__':
    main()
