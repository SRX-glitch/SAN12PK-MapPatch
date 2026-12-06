"""규칙 엔진(SystemCLS.dll) 연결을 와룡패치 판(San12PK CostModZ.exe)에서 2014년판 San12PK CostMOD.exe 로 옮긴다.
CostMOD 에는 SystemCLS.dll 을 불러오는 코드가 없어 rules/CLS/Scenario0/*.cls 스크립트(예: 포로보물몰수)가 무시된다.
   python cls_port.py <게임 폴더> [--check] [--revert]
 - 원천: ../backup/orig/San12PK CostModZ.exe (원본 Z), ../backup/orig/San12PK CostMOD.exe (원본 M, 대조용)
 - 대상: <게임 폴더>/San12PK CostMOD.exe (맵 패치가 적용된 상태여도 된다). 적용 전 사본을 .precls 로 남긴다.
 - SystemCLS.dll 이 게임 폴더에 없으면 SAN12_CLSDLL(없으면 스팀 폴더)에서 복사한다.
옮기는 것 (ANALYSIS 67절):
 1. 코드 덩어리 0x3716e880~0x37170620 (M 에서는 전부 0) — 엔진을 부르는 받침 코드 + 엔진이 게임 쪽으로 부르는 함수
 2. 게임 본체(.text) 연결 14곳 — Z 와 M 이 다른 바이트만 Z 것으로
 3. 추가 구역 안 연결 2곳 — 분기 대상만 바꾸면 되는 곳(0x3716b4a5, 0x37167af0)
옮기지 않은 것: 이벤트 2~8(전투 계산 쪽, 두 판의 코드 배치가 달라 자리를 다시 짜야 함), 화면 그리기 쪽 4곳(규칙 엔진과 무관)."""
import os, sys, shutil, hashlib

HERE = os.path.dirname(os.path.abspath(__file__))
ZP = os.path.join(HERE, '../backup/orig/San12PK CostModZ.exe')
MP = os.path.join(HERE, '../backup/orig/San12PK CostMOD.exe')
SO, SV = 0x1b64000, 0x37166000                     # 추가 구역(.yingxue / .NewSec): 파일 오프셋, 가상 주소
def off(v): return v - SV + SO if v >= SV else v - 0x401000 + 0x400

BLOCK = (0x3716e880, 0x37170620)
# (주소, 길이, 설명) — 이 창 안에서 Z 와 M 이 다른 바이트만 옮긴다
SITES = [
    (0x44edaf, 9, '이벤트 0'), (0x44ee36, 5, '이벤트 1'), (0x446812, 5, '이벤트 0x80'),
    (0x48afc4, 5, '이벤트 9'), (0x48b3e5, 5, '이벤트 10'), (0x49372e, 5, '이벤트 0x11'),
    (0x4ac952, 6, '엔진 되부름용(포획 처리)'), (0x4ad314, 6, '엔진 되부름용(포획 처리)'),
    (0x52b3a7, 7, '이벤트 0x42'), (0x532d87, 6, '저장/불러오기 [c00c]'), (0x536139, 6, '저장/불러오기 [c008]'),
    (0x5fdb56, 6, '이벤트 0x10000'), (0x682758, 5, 'SystemCLS.dll 불러오기'), (0x712652, 5, '이벤트 0x41'),
    (0x3716b4a5, 5, '시나리오 시작 + 이벤트 0x40'), (0x37167af0, 5, '이벤트 0x10'),
]

def plan(z, m, t):
    """(오프셋, 새 바이트, 설명) 목록. 대상이 원본 M 도 Z 도 아닌 바이트를 갖고 있으면 멈춘다."""
    ops = []
    a, b = off(BLOCK[0]), off(BLOCK[1])
    assert m[a:b] == bytes(b - a), '원본 M 의 덩어리 자리가 비어 있지 않다'
    if t[a:b] != z[a:b]:
        assert t[a:b] == bytes(b - a), '대상의 덩어리 자리(0x%x~0x%x)를 다른 것이 쓰고 있다' % BLOCK
        ops.append((a, z[a:b], '코드 덩어리 %d바이트' % (b - a)))
    for va, n, desc in SITES:
        o = off(va)
        for i in range(o, o + n):
            if z[i] == m[i]: continue
            if t[i] == z[i]: continue
            assert t[i] == m[i], '0x%x(%s): 대상 바이트가 원본과 다르다 — 다른 패치가 건드린 자리' % (va + i - o, desc)
            ops.append((i, z[i:i + 1], desc))
        # 창 바로 바깥은 두 판이 같아야 한다(옮긴 명령이 앞뒤 코드와 맞물리는지)
        assert z[o - 6:o] == m[o - 6:o] or va >= SV, '0x%x 앞쪽 코드가 두 판에서 다르다' % va
        assert z[o + n:o + n + 6] == m[o + n:o + n + 6] or va >= SV, '0x%x 뒤쪽 코드가 두 판에서 다르다' % va
    return ops

def main():
    args = [x for x in sys.argv[1:] if not x.startswith('--')]
    game = args[0]
    exe = os.path.join(game, 'San12PK CostMOD.exe'); bak = exe + '.precls'
    if '--revert' in sys.argv:
        assert os.path.exists(bak), '.precls 사본이 없다'
        shutil.copyfile(bak, exe); print('되돌림:', exe); return
    z = open(ZP, 'rb').read(); m = open(MP, 'rb').read(); t = bytearray(open(exe, 'rb').read())
    assert hashlib.sha1(z).hexdigest() == '098477909799dd6681a8455967695c7111dfaa4d', '원본 CostModZ 가 아니다'
    assert hashlib.sha1(m).hexdigest().startswith('6d7f4d1ab775'), '원본 CostMOD 가 아니다'
    ops = plan(z, m, t)
    nb = sum(len(b) for _, b, _ in ops)
    print('바꿀 곳 %d개, %d바이트' % (len(ops), nb))
    seen = []
    for _, b, d in ops:
        if d not in seen: seen.append(d)
    for d in seen: print('  -', d)
    if not ops: print('이미 이식되어 있다.')
    if '--check' in sys.argv: return
    if ops:
        if not os.path.exists(bak): shutil.copyfile(exe, bak)
        for o, b, _ in ops: t[o:o + len(b)] = b
        open(exe, 'wb').write(t)
        assert not plan(z, m, t)
        print('이식 완료:', exe, '(적용 전 사본 .precls)')
    dll = os.path.join(game, 'SystemCLS.dll')
    if not os.path.exists(dll):
        src = os.environ.get('SAN12_CLSDLL', 'D:/SteamLibrary/steamapps/common/San12WPK/SystemCLS.dll')
        assert os.path.exists(src), 'SystemCLS.dll 을 찾지 못했다: ' + src
        shutil.copyfile(src, dll); print('SystemCLS.dll 복사:', src)
    cls = os.path.join(game, 'rules', 'CLS', 'Scenario0')
    print('스크립트:', [f for f in os.listdir(cls) if f.lower().endswith('.cls')] if os.path.isdir(cls) else '폴더 없음')

if __name__ == '__main__':
    main()
