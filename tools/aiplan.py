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

# 변형 -> 고칠 내용
PLANS = {
    # 진양: 지점 7(서북 길목 110,90 — 병법진 고지 북서쪽, 전선 5층) 을 새 관문(99,98) 자리의 «바깥 성문» 지점으로 돌린다.
    # 표시·+0x34 는 다른 맵의 바깥 성문(장안 지점 4, 한중 지점 4: 0x10ca / 남향 3)을 본뜸. 5층 가중치 2 -> 6 (같은 층의 지점 4·5 는 1 씩 → 병력의 3/4).
    # (진양이 한중 맵으로 바뀌면서 뺌 — 성벽·관문판 진양으로 돌아가면 되살릴 것)
    # 6: [P(7, 99, 98, L={5: 6}, fl=0x10ca, f34=3)],
}

def main():
    cfg = json.load(open(newmap.CFG, encoding='utf-8'))
    g = aidump.g
    for v, plan in PLANS.items():
        c = cfg[str(v)]
        b = newmap.cf_num(c.get('clone', v))
        m = c.get('AiMap', 27 + b - 1 if b else c.get('fbase', g.fbase[v]) - 1)
        old = aidump.B[m * 600:m * 600 + 600]; new = bytearray(old)
        for k, ed in plan:
            r = bytearray(new[k * 60:k * 60 + 60]); ed(r); new[k * 60:k * 60 + 60] = r
        c['AiPatch'] = [[i, new[i]] for i in range(600) if new[i] != old[i]]
        print('변형 %d: 자료 %d, %d바이트 고침 %s' % (v, m, len(c['AiPatch']), c['AiPatch']))
    json.dump(cfg, open(newmap.CFG, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)

if __name__ == '__main__':
    main()
