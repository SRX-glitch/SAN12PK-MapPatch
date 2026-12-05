"""삼국지12 PK 신맵 빌더 — 도시(변형)별로 전용 파일 칸을 만들어 연결한다.

  python newmap.py build      newmaps.json 대로 아카이브·exe 를 다시 만든다(원본 백업에서 매번 새로)
  python newmap.py revert     exe 와 아카이브를 원본으로 되돌린다

newmaps.json 예:  {"29": {"clone": 29, "Color": "../export/v29_color_TEST.png"}}
  clone  = 내용을 복제해 올 변형 번호(구조 14종 전부)
  Color  = 원화 PNG(3072x2688)로 바꿔 넣기 (선택)
  그 밖에 XY, Z, MiniMap, MidMap, MapInfo, Stage, CellDepth, Bmp2World, GFlat, GStairs, Grids, ObjS12, ObjLZP
  키에 원시 파일 경로를 주면 그 파일을 그대로 넣는다.
"""
import json, os, shutil, struct, sys
from keystone import Ks, KS_ARCH_X86, KS_MODE_32
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.argv, _argv = [sys.argv[0]], sys.argv
import s12map, exemap
sys.argv = _argv

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = s12map.ROOT
EXE = s12map.EXE
ARC = os.path.join(ROOT, 'resfiles_newmap.bin')     # 새 맵 전용 아카이브(게임 폴더)
OLD_ARC = os.path.join(ROOT, 'resfiles_spitem0_pk.bin')
ORIG = os.path.join(HERE, '..', 'backup', 'orig')
CFG = os.environ.get('SAN12_CFG') or os.path.join(HERE, '..', 'newmaps.json')
OUT = os.environ.get('SAN12_OUT')        # 주면 게임 폴더 대신 이 폴더에 아카이브·exe 를 만든다(패치 묶음용)
if OUT:
    os.makedirs(OUT, exist_ok=True)
    ARC = os.path.join(OUT, os.path.basename(ARC))

ARC_BASE = 0x714            # 새 아카이브의 전역 ID 시작 (0x712=DLC 칸, 0x713=«파일 없음» 표시값은 피한다)
VA_NAMEPTR16 = 0x1e34db8 + 16 * 4   # 17번째 아카이브 이름 포인터(원래 spitem0: 문서 폴더에서 여는 DLC라 이 설치엔 없음)
VA_BASE16 = 0x1e34e40
NPAD = 256                  # 엔트리 수를 넉넉히(읽기 함수가 «전체 파일 수»와 비교)
VA_BASE_END = 0x1e34e44     # 시작번호 표의 끝값(0x713) — 늘려야 새 ID 가 이 아카이브로 풀린다
VA_BASETBL = 0x1e360d8      # 변형 -> 기본맵번호
VA_TBL = {'Color': 0x1e361a0, 'XY': 0x1e36268, 'Z': 0x1e36330, 'MiniMap': 0x1e363f8, 'MidMap': 0x1e364b0}
VA_INFOTBL = 0x1e37b98
CAVE = 0x37556000           # .yingxue 끝쪽 빈 공간 (와룡패치 exe). 그 구역이 없는 판은 새 구역을 덧붙인다
REF_EXE = 'San12PK CostModZ.exe'   # 아래 주소 상수들의 기준이 되는 판
TYPES = ['Color', 'XY', 'Z', 'MiniMap', 'MidMap', 'MapInfo', 'Stage', 'CellDepth', 'Bmp2World',
         'GFlat', 'GStairs', 'Grids', 'ObjS12', 'ObjLZP']
HOOKED = ['CellDepth', 'Bmp2World', 'Stage', 'GFlat', 'GStairs', 'Grids', 'MapInfo', 'ObjS12', 'ObjLZP']


def cf_num(c):
    """clone 값이 대전맵("cf1"~"cf5")이면 그 번호, 아니면 None"""
    return int(c[2:]) if isinstance(c, str) and c.lower().startswith('cf') else None


def source_ids(g, v):
    """변형 v 가 원래 쓰는 14종 파일의 전역 ID. v 가 "cfN" 이면 대전맵(변형 44+N) — 중간맵은 없다(None)"""
    b = cf_num(v)
    if b:
        lo = b <= 3
        d = {k: g.tbl[k][44 + b] for k in ('Color', 'XY', 'Z', 'MiniMap', 'MapInfo')}
        d.update(MidMap=None, Stage=(0x53 if lo else 0x264) + b, CellDepth=(0x44 if lo else 0x262) + b,
                 Bmp2World=(0x32 if lo else 0x266) + b, GFlat=(0x47 if lo else 0x25c) + b,
                 GStairs=(0x4a if lo else 0x25e) + b, Grids=(0x4d if lo else 0x260) + b,
                 ObjS12=0x256 + b, ObjLZP=0x251 + b)
        return d
    b = g.fbase[v]
    d = {k: g.tbl[k][v] for k in ('Color', 'XY', 'Z', 'MiniMap', 'MidMap', 'MapInfo')}
    if v == 14:   # 낙양 특례(코드에 박힌 Fixed 파일)
        d.update(Stage=0x212, CellDepth=0x218, Bmp2World=0x217, GFlat=0x215, GStairs=0x216, Grids=0x214)
    else:
        d.update(Stage=0x45c + b, CellDepth=0x3c3 + b, Bmp2World=0x2d0 + b,
                 GFlat=0x3de + b, GStairs=0x3f9 + b, Grids=0x414 + b)
    d.update(ObjS12=0x6b2 + b, ObjLZP=0x697 + b)
    return d


def ensure_backup():
    os.makedirs(ORIG, exist_ok=True)
    for p in (EXE, OLD_ARC):
        b = os.path.join(ORIG, os.path.basename(p))
        if not os.path.exists(b):
            shutil.copy2(p, b)
    return os.path.join(ORIG, os.path.basename(EXE)), os.path.join(ORIG, os.path.basename(OLD_ARC))


def patch_ops(put, chk, C, P, cave, cfg, newid, is_ref=False):
    """exe 에 가하는 모든 변경. put(주소, 바이트)·chk(주소, 원래 바이트 hex) 로만 exe 를 건드리고,
    주소는 C(기준판 코드 주소)·P(자료 표)·cave(빈 구역 시작)에서만 나온다 — 그래서 판과 무관하게 같은 절차다."""
    put(P['BASE_END'], struct.pack('<I', 0x10000))
    put(P['BASE16'], struct.pack('<I', ARC_BASE))
    put(cave + 0xf00, os.path.basename(ARC).encode() + bytes(1))
    put(P['NAMEPTR16'], struct.pack('<I', cave + 0xf00))
    # 열기/읽기 함수의 «ID >= 0x713 이면 실패»(jae) 를 «ID == 0x713 이면 실패»(je) 로
    for va, old, new in ((0x548df9, '73', '74'), (0x548e96, '0f83', '0f84'), (0x548f5c, '73', '74'), (0x548fc3, '73', '74')):
        va = C(va)
        chk(va, old)
        put(va, bytes.fromhex(new))
    for (v, t), i in newid.items():
        if t in VA_TBL:
            put(P[t] + 4 * v, struct.pack('<I', i))

    # 대전맵을 복제한 변형은 기본맵번호도 대전맵 번호로(맵별 하드코딩 분기가 대전맵과 같아지게). 파일 고르기는 전부 덮어쓰기 표가 맡는다
    for v, c in cfg.items():
        b = c.get('fbase', cf_num(c.get('clone', v)))
        if b:
            put(P['BASETBL'] + 4 * v, struct.pack('<I', b))
    # 전장 확인 화면의 거점 아이콘 사각형(변형별 덮어쓰기): 표 CAVE+0x900, 자료 CAVE+0x1800~
    ICT, ICD = cave + 0x900, cave + 0x1800
    for k, (v, c) in enumerate(sorted((v, c) for v, c in cfg.items() if 'Icons' in c)):
        assert k < 8 and len(c['Icons']) == 48
        put(ICD + 192 * k, struct.pack('<48i', *c['Icons']))
        put(ICT + 4 * v, struct.pack('<I', ICD + 192 * k))

    # (읽는 곳은 둘: 전투 0x43a59a = 훅 kt, 전장 확인 화면 0x497313 = 훅 k2)
    # 거점 종류: 원래는 파일 0x29d 의 변형별 6칸(0~8 = 도시 시설 거점, 4장 묶음 / 9 = 중립 진, 3장 묶음)을 읽는다.
    # 대전맵의 거점은 전부 3장 묶음의 진이므로, 대전맵을 복제한 변형은 대전(변형 45~49)처럼 전부 9 로 둔다.
    # (안 그러면 진이 시설로 취급돼 내 진영 그림이 꺼지고, 점령해도 파괴 상태가 되며, 옆 레코드인 본진 그림까지 꺼진다)
    KT, KTD = cave + 0xa00, cave + 0xb40                # 표(변형별 포인터), 자료(변형당 int 6개, 최대 40개)
    kk = 0
    for v, c in sorted(cfg.items()):
        kinds = c.get('Kyoten') or ([9] * 6 if c.get('Kyoten9', bool(cf_num(c.get('clone', v)))) else None)
        if kinds:
            assert len(kinds) == 6 and kk < 38
            put(KTD + 24 * kk, struct.pack('<6i', *kinds))
            put(KT + 4 * v, struct.pack('<I', KTD + 24 * kk)); kk += 1
    # 관문(주 성문): 원래는 기본맵 14·15·18·21·22 에만 «주 성문» 번호가 있다(0x43ae00, 낙양은 성문 1). 주 성문은 [성문+0x68]=1 이 되어
    # 살아 있는 병법진(성문 보호)이 있어도 피해가 깎이지 않고(0x48f442~), 체력은 전투 설정 [+0x54f4] 를 쓴다.
    # cfg "MainGate": 성문 번호 → 그 변형의 주 성문으로 지정. 표 CAVE+0xac0 (변형별 1B, 번호+1)
    MG = cave + 0xac0
    # cfg "Kanmon": [성문 번호…] → 그 성문들도 주 성문 표시([+0x68]=1)를 받는다(여러 개 가능). 표 CAVE+0x9c0 (변형별 비트마스크 1B)
    # cfg "GateHP": {성문 번호: 내구} → 전투 시작 때의 성문 내구를 덮어쓴다. 표 CAVE+0x1600 (변형당 u16 4개, 0 = 그대로)
    KM, GHP = cave + 0x9c0, cave + 0x1600
    for v, c in cfg.items():
        if 'MainGate' in c:
            put(MG + v, bytes([c['MainGate'] + 1]))
        if c.get('Kanmon'):
            put(KM + v, bytes([sum(1 << k for k in c['Kanmon'])]))
        for k, hp in (c.get('GateHP') or {}).items():
            assert 0 <= int(k) < 4 and 0 < hp < 65536
            put(GHP + v * 8 + int(k) * 2, struct.pack('<H', hp))

    # 성문 없는 맵: 게임은 «성문 없는 맵»을 변형 번호로만 안다 — 0x428d00 이 변형 45~49(대전)·39 일 때만 1 을 돌려주고,
    # AI 는 그게 0 인 맵에서 바깥 방어선이 비면([AI+0x1900]==0) «성문이 뚫렸다»고 보고 「城門突破」 연출(전투 이벤트 11, 0x428450)을 띄운다.
    # 대전맵을 복제한 도시 변형은 성문이 없으므로 대전 변형처럼 다루게 한다. 표 CAVE+0xed0 (변형별 1B). cfg "NoGate" 로 강제 가능.
    NG = cave + 0xed0
    for v, c in cfg.items():
        ng_ = c.get('NoGate', int(bool(cf_num(c.get('clone', v)))))     # 1 = 대전맵처럼, 2 = 운남(변형 39)처럼
        if ng_:
            put(NG + v, bytes([int(ng_)]))

    # AI 자료: 0x426d30 이 파일 0x29a(4B)·0x29b(600B)를 «기본맵번호-1 (+대전이면 27)» 번째로 읽는다(맵별 AI 자료 32벌).
    # 대전맵을 복제한 도시 변형은 기본맵번호가 대전맵 번호(1~5)라 엉뚱하게 bf01~05 의 AI 자료를 읽게 된다 → 변형별로 번호를 직접 지정.
    # 표 CAVE+0xaf0 (변형별 1B, 번호+1). cfg "AiMap" 으로 강제 가능.
    AIX = cave + 0xaf0
    for v, c in cfg.items():
        b = cf_num(c.get('clone', v))
        k = c.get('AiMap', 27 + b - 1 if b else None)
        if k is not None:
            put(AIX + v, bytes([k + 1]))

    # 성벽 위 수비 자리 덧붙이기(시험용, ANALYSIS 55절): 게임은 성문 지점 ±6~16칸의 윗면만 «성벽 위 수비 자리»로 등록한다(0x427478~).
    # cfg "WallSlots": [[칸 x, 칸 y, 지점 번호], ...] → 등록이 끝난 뒤 그 칸들을 덧붙인다(배열 용량 = 성문 표시 0x40/0x80 수 × 3 을 넘기지 않는 만큼만).
    # 표 CAVE+0x1540 (변형별 포인터), 목록 CAVE+0x1780~0x17ff (x+64, y+64, 지점 번호 각 4B, x=0 으로 끝)
    # ⛔ CAVE+0x600~0x81c 는 G3 표(변형당 3칸)다 — v0.30 은 이 표를 0x700 에 두어 겹쳤고, 계 등 22개 맵에서 전투 진입 때 튕겼다(57절).
    WST, WSD = cave + 0x1540, cave + 0x1780           # 표 0x1540~0x15f4 (코드는 0x1000~0x1540 안에 들어야 한다)
    wsn = 0
    for v, c in sorted(cfg.items()):
        if c.get('WallSlots'):
            blob = b''.join(struct.pack('<3i', x + 64, y + 64, k) for x, y, k in c['WallSlots']) + bytes(4)
            assert wsn + len(blob) <= 0x80, 'WallSlots 자리 부족'
            put(WSD + wsn, blob); put(WST + 4 * v, struct.pack('<I', WSD + wsn)); wsn += len(blob)

    # AI 작전 자료 고치기: 0x426d30 이 읽어 온 600B(지점 10개 × 60B) 위에 변형별 «(오프셋 u16, 값 u8)» 목록을 덧쓴다.
    # cfg "AiPatch": [[오프셋, 값], ...] (tools/aiplan.py 가 만든다). 표 CAVE+0x820 (변형별 포인터), 목록 CAVE+0x1e00~ (0xffff 로 끝)
    AIPTS = int(os.environ.get('SAN12_AIPTS') or 0)      # 시험용: 1 = 자리만 만들기, 2 = AI 지점 16칸
    # 16칸일 때 AiPatch 의 오프셋은 «16칸 배치»(칸 15 = 공격 본진, 9~14 = 추가 칸) 기준이고 0~959 까지 쓴다
    APT, APD = cave + 0x820, cave + 0x1e00              # 목록은 CAVE+0x1e00~0x2000 (512B). 아이콘 자료(ICD)는 8개까지만
    apn = 0
    for v, c in sorted(cfg.items()):
        if c.get('AiPatch'):
            blob = b''.join(struct.pack('<HB', o, b) for o, b in c['AiPatch']) + bytes([255, 255])
            assert all(0 <= o < (960 if AIPTS >= 2 else 600 - 4) for o, _ in c['AiPatch']) and apn + len(blob) <= 0x200, 'AiPatch 자리 부족'
            put(APD + apn, blob)
            put(APT + 4 * v, struct.pack('<I', APD + apn)); apn += len(blob)

    # 케이브 앞쪽 = 덮어쓰기 표(0 이면 원래 계산), 뒤쪽 = 코드
    T = {'CellDepth': cave, 'Bmp2World': cave + 0x100, 'Stage': cave + 0x200, 'MapInfo': cave + 0x300,
         'ObjS12': cave + 0x400, 'ObjLZP': cave + 0x500, 'G3': cave + 0x600}
    VA_BASETBL_, VA_INFOTBL_ = P['BASETBL'], P['INFOTBL']
    G3 = {'GFlat': 0, 'GStairs': 1, 'Grids': 2}
    for (v, t), i in newid.items():
        if t in G3:
            put(T['G3'] + 4 * (3 * v + G3[t]), struct.pack('<I', i))
        elif t in T:
            put(T[t] + 4 * v, struct.pack('<I', i))
    CODE = cave + 0x1000
    # 2단계: 파일에서 읽은 지점 10개(600B) 가운데 지점 9(공격 본진)를 칸 15 로 옮기고 칸 9~14 를 0 으로 채운다(그 뒤에 AiPatch 를 덧쓴다)
    AP2 = '''pushad
         mov esi, [ebx + 0xc]
         lea edi, [esi + 900]
         add esi, 540
         mov edx, esi
         mov ecx, 15
         .byte 0xf3, 0xa5
         mov edi, edx
         xor eax, eax
         mov ecx, 90
         rep stosd
         popad''' if AIPTS >= 2 else ''
    CF = '''cf:  mov ecx, [eax + 0xc]
         test ecx, ecx
         je cf9
         lea edx, [ecx + 0x3c0]
    cf1: and dword ptr [ecx + 0x28], 0xff4fffff
         add ecx, 0x3c
         cmp ecx, edx
         jb cf1
    cf9: ret''' if AIPTS >= 2 else ''
    def HPO(t):                                   # 성문 내구 대입의 공통 꼬리: ecx = 값, esi = 성문, edi = 성문 번호. cfg "GateHP" 가 있으면 그 값
        return f"""mov eax, [{C(0x418205) + 2}]
         mov eax, [eax]
         mov eax, [eax + 0x7788c]
         cmp eax, 0x2d
         jae hp{t}
         lea eax, [edi + eax*4]
         movzx eax, word ptr [eax*2 + {GHP}]
         test eax, eax
         je hp{t}
         mov ecx, eax
    hp{t}: mov [esi + 0x5c], ecx
         push {C(0x441043)}
         ret"""
    asm = f'''
    cd:  mov edx, [eax*4 + {T['CellDepth']}]
         test edx, edx
         jz cd0
         mov eax, edx
         ret
    cd0: cmp eax, 0xe
         jne cd1
         mov eax, 0x218
         ret
    cd1: mov eax, [eax*4 + {VA_BASETBL_}]
         add eax, 0x3c3
         ret
    bw:  mov edx, [eax*4 + {T['Bmp2World']}]
         test edx, edx
         jz bw0
         mov eax, edx
         ret
    bw0: cmp eax, 0xe
         jne bw1
         mov eax, 0x217
         ret
    bw1: mov eax, [eax*4 + {VA_BASETBL_}]
         add eax, 0x2d0
         ret
    st:  mov edx, [eax*4 + {T['Stage']}]
         test edx, edx
         jz st0
         mov eax, edx
         ret
    st0: cmp eax, 0xe
         jne st1
         mov eax, 0x212
         ret
    st1: mov eax, [eax*4 + {VA_BASETBL_}]
         add eax, 0x45c
         ret
    g3:  lea ecx, [eax + eax*2]
         add ecx, edx
         mov ecx, [ecx*4 + {T['G3']}]
         test ecx, ecx
         jz g30
         mov eax, ecx
         push {C(0x4311c1)}
         ret
    g30: cmp eax, 0xe
         jne g31
         push {C(0x4311a8)}
         ret
    g31: push {C(0x4311cf)}
         ret
    mi:  mov ebx, [ecx*4 + {T['MapInfo'] + 0xb4}]
         test ebx, ebx
         jnz mi1
         mov ebx, [eax*4 + {VA_INFOTBL_}]
    mi1: push {C(0x43e6f4)}
         ret
    os:  mov eax, [ebx*4 + {T['ObjS12']}]
         test eax, eax
         jnz os1
         mov eax, [ebx*4 + {VA_BASETBL_}]
         add eax, 0x6b2
    os1: push {C(0x438417)}
         ret
    ol:  push ecx
         mov ecx, [eax*4 + {T['ObjLZP']}]
         test ecx, ecx
         jz ol0
         mov eax, ecx
         pop ecx
         push {C(0x43898b)}
         ret
    ol0: pop ecx
         mov eax, [eax*4 + {VA_BASETBL_}]
         add eax, 0x697
         push {C(0x43898b)}
         ret
    of:  mov ecx, [eax*4 + {T['ObjS12']}]
         test ecx, ecx
         jz of0
         mov eax, ecx
         ret
    of0: mov eax, [eax*4 + {VA_BASETBL_}]
         add eax, 0x6b2
         ret
    gh:  mov eax, [ebp - 4]
         mov ecx, [eax]
         add eax, 4
         mov [ebp - 4], eax
         test ecx, ecx
         jg gh1
         mov ecx, [ebp + 8]
         mov ecx, [ecx + 0x54e8]
    gh1: {HPO('a')}
    ic:  mov eax, [ebx + 0x1e0]
         cmp eax, 0x2d
         jae ic0
         mov ecx, [eax*4 + {ICT}]
         test ecx, ecx
         jz ic0
         push {C(0x49742d)}
         ret
    ic0: push {C(0x497408)}
         ret
    kt:  cmp ebx, 0x2d
         jae kt0
         mov eax, [ebx*4 + {KT}]
         test eax, eax
         je kt0
         mov ecx, [eax]
         mov [ebp - 0x1c], ecx
         mov ecx, [eax + 4]
         mov [ebp - 0x18], ecx
         mov ecx, [eax + 8]
         mov [ebp - 0x14], ecx
         mov ecx, [eax + 12]
         mov [ebp - 0x10], ecx
         mov ecx, [eax + 16]
         mov [ebp - 0xc], ecx
         mov ecx, [eax + 20]
         mov [ebp - 8], ecx
         push {C(0x43a5de)}
         ret
    kt0: lea ecx, [ebx - 0x2d]
         mov eax, 9
         push {C(0x43a576)}
         ret
    fh:  mov eax, [ebp - 0xc]
         mov edx, [eax]
         test edx, edx
         jg fh1
         mov ecx, [ebx + 0x3c]
         cmp ecx, 0x2d
         jae fh1
         cmp dword ptr [ecx*4 + {KT}], 0
         je fh1
         mov ecx, [ebp + 8]
         mov edx, [ecx + 0x54f8]
    fh1: add eax, 4
         push {C(0x4410f8)}
         ret
    k2:  cmp edi, 0x2d
         jae k20
         mov eax, [edi*4 + {KT}]
         test eax, eax
         je k20
         mov ecx, [eax]
         mov [ebp - 0x20], ecx
         mov ecx, [eax + 4]
         mov [ebp - 0x1c], ecx
         mov ecx, [eax + 8]
         mov [ebp - 0x18], ecx
         mov ecx, [eax + 12]
         mov [ebp - 0x14], ecx
         mov ecx, [eax + 16]
         mov [ebp - 0x10], ecx
         mov ecx, [eax + 20]
         mov [ebp - 0xc], ecx
         push {C(0x497354)}
         ret
    k20: lea esi, [ebp - 0x54]
         mov eax, {C(0x549030)}
         call eax
         push {C(0x497313)}
         ret
    mg:  mov ecx, [edi + 0x7788c]
         cmp ecx, 0x2d
         jae mg0
         movzx edx, byte ptr [ecx + {KM}]
         movzx ecx, byte ptr [ecx + {MG}]
         test ecx, ecx
         je mgk
         lea eax, [ecx - 1]
    mgk: mov ecx, [edi + 0x77894]
         bt edx, ecx
         jnc mg0
         mov eax, ecx
    mg0: cmp [edi + 0x77894], eax
         push {C(0x43a2c0)}
         ret
    ai:  lea esi, [ecx + eax]
         mov eax, [ebp + 0xc]
         cmp eax, 0x2d
         jae ai0
         movzx eax, byte ptr [eax + {AIX}]
         test eax, eax
         je ai0
         lea esi, [eax - 1]
    ai0: mov eax, 0x29a
         push {C(0x426edb)}
         ret
    ap:  {AP2}
         mov eax, [ebp + 0xc]
         cmp eax, 0x2d
         jae ap9
         mov eax, [eax*4 + {APT}]
         test eax, eax
         je ap9
         push esi
         mov esi, [ebx + 0xc]
    ap1: movzx ecx, word ptr [eax]
         cmp ecx, 0xffff
         je ap2
         mov dl, [eax + 2]
         mov [esi + ecx], dl
         add eax, 3
         jmp ap1
    ap2: pop esi
    ap9: lea ecx, [ebp - 0xe0]
         push {C(0x426f5f)}
         ret
    {CF}
    ng:  lea ecx, [eax - 0x2d]
         cmp ecx, 4
         jbe ng1
         cmp eax, 0x27
         je ng1
         cmp eax, 0x2d
         jae ng0
         cmp byte ptr [eax + {NG}], 0
         setne al
         movzx eax, al
         ret
    ng0: xor eax, eax
         ret
    ng1: mov eax, 1
         ret
    ne:  mov ecx, [eax + 0x3c]
         cmp ecx, 0x27
         je ne0
         cmp ecx, 0x2d
         jae ne1
         cmp byte ptr [ecx + {NG}], 0
         jne ne0
    ne1: cmp dword ptr [eax + 0x398], 0
         jne ne0
         push {C(0x428477)}
         ret
    ne0: push {C(0x42849b)}
         ret
    n9:  mov eax, [eax + 0x3c]
         cmp eax, 0x27
         je n9y
         cmp eax, 0x2d
         jae n9n
         cmp byte ptr [eax + {NG}], 2
         jne n9n
    n9y: push {C(0x4271a8)}
         ret
    n9n: push {C(0x4273ca)}
         ret
    nf:  push eax
         mov eax, [esi + 0x3c]
         cmp eax, 0x27
         je nfy
         cmp eax, 0x2d
         jae nfn
         cmp byte ptr [eax + {NG}], 2
         jne nfn
    nfy: pop eax
         push {C(0x48ee80)}
         ret
    nfn: pop eax
         push {C(0x48ee76) + 0x14}
         ret
    mh:  mov eax, [edx + 0x54f4]
         test eax, eax
         jg mh1
         mov eax, [edx + 0x54e8]
    mh1: mov ecx, eax
         {HPO('b')}
        ws:  mov dword ptr [ebp - 0xa4], 1
         mov eax, [ebp + 0xc]
         cmp eax, 0x2d
         jae ws9
         mov esi, [eax*4 + {WST}]
         test esi, esi
         je ws9
    ws1: mov ecx, [esi]
         test ecx, ecx
         je ws9
         mov eax, [ebx + 0x18e4]
         lea eax, [eax + eax*2]
         mov edx, [ebx + 0x18ec]
         cmp edx, eax
         jae ws9
         lea eax, [edx*8]
         sub eax, edx
         mov edi, [ebx + 0x18]
         lea edi, [edi + eax*4 + 0x14]
         imul ecx, ecx, 0x32
         shl ecx, 10
         mov [edi], ecx
         mov ecx, [esi + 4]
         imul ecx, ecx, 0x32
         shl ecx, 10
         mov [edi + 4], ecx
         mov eax, [ebx + 0x14]
         mov ecx, [esi + 8]
         mov [eax + edx*8], ecx
         inc dword ptr [ebx + 0x18ec]
         add esi, 12
         jmp ws1
    ws9: push {C(0x4277f7)}
         ret
    '''
    ks = Ks(KS_ARCH_X86, KS_MODE_32)
    # 라벨 주소를 얻으려고 라벨마다 따로 어셈블한다
    code, labels, cur = b'', {}, None
    blocks, name = {}, None
    for line in asm.strip().splitlines():
        s = line.strip()
        head = s.split(':')[0]
        if ':' in s and head in ('cd', 'bw', 'st', 'g3', 'mi', 'os', 'ol', 'of', 'gh', 'ic', 'kt', 'fh', 'k2', 'mg', 'mh', 'ai', 'ap', 'cf', 'ng', 'ne', 'n9', 'nf', 'ws'):
            name = head
            blocks[name] = []
        blocks[name].append(s)
    for name, lines in blocks.items():
        labels[name] = CODE + len(code)
        enc, _ = ks.asm('\n'.join(lines), labels[name])
        code += bytes(enc) + b'\xcc' * 4
    assert len(code) <= 0x540, '케이브 코드가 WallSlots 표(CAVE+0x1540)를 침범'
    put(CODE, code)

    def jmp(site, target, size):
        rel = target - (site + 5)
        put(site, b'\xe9' + struct.pack('<i', rel) + b'\x90' * (size - 5))

    sites = [(0x43122c, 'cd', 5, '83f80e7506'), (0x43128c, 'bw', 5, '83f80e7506'), (0x4312ec, 'st', 5, '83f80e7506'),
             (0x4311a3, 'g3', 5, '83f80e7527'), (0x43e6ed, 'mi', 7, '8b1c85987be301'),
             (0x43840b, 'os', 7, '8b049dd860e301'), (0x43897f, 'ol', 7, '8b0485d860e301'),
             (0x49c0c5, 'of', 7, '8b0485d860e301'),
             # 보조 성문 체력: 전투 설정의 칸이 비어 있으면(성문을 늘린 맵) 첫 보조 성문 값을 쓴다
             (0x441035, 'gh', 14, '8b45fc8b0883c004894e5c8945fc'),
             (0x497402, 'ic', 6, '8b83e0010000'),
             (0x43a56e, 'kt', 8, '8d4bd3b809000000'),
             # 전장 확인 화면도 거점 종류(0x29d)를 변형 번호로 읽는다 — 같은 덮어쓰기 표를 쓰게 한다
             (0x49730b, 'k2', 8, '8d75ace81d1d0b00'),
             # 강화진(종류 6~8) 내구: 전투 설정의 배열 [+0x54f8~] 을 «만난 순서대로» 하나씩 쓴다(0x4410f0). 배열은 원래 도시의
             # 강화진 수만큼만 차 있어서, 강화진이 더 많은 맵을 넣으면 뒤쪽 강화진이 내구 0(파괴 그림)으로 시작한다
             # → 거점 종류를 덮어쓴 변형에서 빈 칸이면 첫 칸 값을 쓴다
             (0x4410f0, 'fh', 8, '8b45f48b1083c004'),
             (0x43a2ba, 'mg', 6, '398794780700'),
             (0x44102a, 'mh', 9, '8b82f454000089465c'),
             (0x426ed3, 'ai', 8, '8d3401b89a020000'),
             (0x426f59, 'ap', 6, '8d8d20ffffff'),
             (0x428d08, 'ng', 6, '8d48d383f904'),
             (0x428468, 'ne', 15, '83783c27742d83b898030000007524'),
             # 변형 39(운남, 성문 없는 도시 맵) 전용 분기 둘: 운남 맵을 복제한 변형(NoGate 2)도 같이 탄다
             (0x42719e, 'n9', 10, '83783c270f8522020000'),
             (0x48ee76, 'nf', 10, '837e3c270f85c5020000'),
             # 성벽 위 수비 자리 덧붙이기(cfg "WallSlots")
             (0x4277ed, 'ws', 10, 'c7855cffffff01000000')]
    # (시험용, SAN12_AIPTS=1) AI 지점 확장 1단계 — 지점 수는 10 그대로, 자리만 만든다.
    # 진영별 지휘 객체(생성자 0x418260, 파생 13종)는 지점 10×80B 표를 +0x20~+0x340 에, 바로 뒤 +0x340~+0xf48 에
    # 부대 기록 표(0x1c×110 = 0xc08B, 0x420140 이 채움)를 박아 두어 지점 표를 늘릴 자리가 없다.
    # → 부대 기록 표를 객체 뒤(+0x1000)로 옮기고 할당 크기를 0x1c08 로 키운다(전부 같은 길이의 상수 교체).
    #   그 표를 변위로 짚는 곳은 6곳뿐(생성자·초기화·0x420140), 객체 크기는 할당 13곳의 push 뿐이다(0xf50/0xf54/0xfe0).
    if AIPTS:
        T2 = 0x1000
        for va, old in ((0x42465f, 0xf54), (0x42469a, 0xfe0), (0x4246d5, 0xf50), (0x424710, 0xf50), (0x42474b, 0xf50),
                        (0x424786, 0xf54), (0x4247c1, 0xf54), (0x4247fc, 0xf50), (0x424837, 0xf54), (0x424872, 0xf54),
                        (0x4248ad, 0xf50), (0x4248e8, 0xf54), (0x424923, 0xf50)):
            va = C(va)
            chk(va, (b'h' + struct.pack('<I', old)).hex())
            put(va + 1, struct.pack('<I', T2 + 0xc08))
        for va, op, d in ((0x4182bc, '8d88', 0x340), (0x41851b, '8d86', 0x340), (0x42015d, '8d87', 0x340),
                          (0x4201de, '8d9f', 0x344), (0x420325, '8d9c87', 0x340), (0x420377, '8db497', 0x340)):
            va = C(va)
            chk(va, op + struct.pack('<I', d).hex())
            put(va + len(op) // 2, struct.pack('<I', d - 0x340 + T2))
    # (시험용, SAN12_AIPTS=2) 2단계 — AI 지점 10 → 16칸. 공격 본진은 «마지막 칸»(9 → 15)으로 재정의한다(ANALYSIS 36·42절).
    if AIPTS >= 2:
        for va, old, new in (
                (0x426dfc, '6858020000', '68c0030000'),            # 지점 표 크기 600 → 960
                (0x426e28, '6818010000', '68c0010000'),            # 보조 표 크기 0x1c×10 → ×16
                (0x426e32, 'ba0a000000', 'ba10000000'),
                (0x426f7d, '83f80a', '83f810'), (0x427857, '83f80a', '83f810'), (0x428261, '83fe0a', '83fe10'),
                (0x4283fc, '83fa0a', '83fa10'), (0x41a1dd, '83f90a', '83f910'),
                (0x42082f, 'c74424180a000000', 'c744241810000000'), (0x423958, 'c74424180a000000', 'c744241810000000'),
                (0x42715b, '81f958020000', '81f9c0030000'), (0x4271d6, '81fe58020000', '81fec0030000'),
                (0x42738b, '81ff58020000', '81ffc0030000'), (0x4277e2, '3d58020000', '3dc0030000'),
                (0x42833a, '81ff58020000', '81ffc0030000'),
                (0x427a46, '81fe1c020000', '81fe84030000'), (0x4286a7, '81ff1c020000', '81ff84030000'),   # 본진 앞까지
                (0x419f56, '83ff09', '83ff0f'), (0x422110, '83ff09', '83ff0f'), (0x425a1a, '83fb09', '83fb0f'),
                (0x418c6f, '83ff09', '83ff0f'), (0x418c90, '83ff09', '83ff0f'),                         # 배정 지점 == 본진?
                (0x418de2, '83f809', '83f80f'), (0x418e0b, '83f809', '83f80f'),
                (0x4288d6, '83e0f783c009', '83e0f183c00f'),        # 공격 측 부대의 기본 배정 지점: 9 → 15
                (0x418270, 'bf09000000', 'bf0f000000'),            # 지휘 객체: 지점별 80B 기록 초기화 10 → 16회
                (0x417ab7, 'b920030000', 'b900050000'), (0x4182a8, 'ba20030000', 'ba00050000'),         # 그 표 지우기 0x320 → 0x500
                (0x418504, 'b920030000', 'b900050000'), (0x41b29d, 'b920030000', 'b900050000'),
                (0x429ac9, 'b920030000', 'b900050000')):
            va = C(va)
            chk(va, old)
            put(va, bytes.fromhex(new))
        # 지점 10개의 표시를 풀어 쓴 코드로 지우는 함수 → 16칸을 도는 반복문으로
        sites.append((0x428d20, 'cf', 8, '8b480cbaffff4fff'))
    for site, lab, size, expect in sites:
        site = C(site)
        if is_ref:
            chk(site, expect)
        jmp(site, labels[lab], size)
    return len(code)


def build():
    exe0, arc0 = ensure_backup()
    cfg = {int(k): v for k, v in json.load(open(CFG, encoding='utf-8')).items()}
    g = s12map.Game()                      # 표는 현재 exe 에서 읽지만 아래에서 원본 기준으로 다시 읽는다
    s12map.EXE = exe0
    g = s12map.Game()

    # --- 1. 아카이브: 원본 엔트리 + 새 엔트리 ---
    if not OUT and os.path.getsize(OLD_ARC) != os.path.getsize(arc0):
        shutil.copy2(arc0, OLD_ARC)         # 예전 빌드가 건드린 DLC 아카이브를 원본으로
    a = b'LINK' + struct.pack('<3I', 0, 1, 0)
    n0 = 0
    blobs = []
    newid = {}                              # (변형, 종류) -> 전역 ID
    for v, c in sorted(cfg.items()):
        assert 0 <= v < 45, '야전 변형(0~44)만 지원'
        src = source_ids(g, c.get('clone', v))
        for t in TYPES:
            if t == 'Color' and t in c:
                im = Image.open(os.path.join(HERE, c[t]))
                assert im.size == (s12map.W, s12map.H), im.size
                data = s12map.img_to_rgb565(im)
            elif t in c:
                data = open(os.path.join(HERE, c[t]), 'rb').read()
            else:
                assert src[t] is not None, '%s 파일을 따로 줘야 합니다(변형 %d)' % (t, v)
                data = g.read(src[t])
            newid[v, t] = ARC_BASE + len(blobs)
            blobs.append(data)
    nreal = len(blobs)
    blobs += [b''] * (NPAD - len(blobs))
    hdr = 16 + 8 * len(blobs)
    out, tab, pos = [], [], (hdr + 15) & ~15
    pad0 = pos - hdr
    for b in blobs:
        tab.append((pos, len(b)))
        p = (-len(b)) & 15
        out.append(b + b'\0' * p)
        pos += len(b) + p
    with open(ARC, 'wb') as f:
        f.write(a[:4] + struct.pack('<I', len(blobs)) + a[8:16])
        f.write(b''.join(struct.pack('<II', *t) for t in tab) + b'\0' * pad0)
        for b in out:
            f.write(b)

    # --- 2. exe: 원본에서 다시 패치 ---
    pe = s12map.PE(exe0)
    ref = s12map.PE(os.path.join(ORIG, REF_EXE))
    is_ref = pe.d == ref.d
    cave = CAVE
    if os.environ.get('SAN12_NEWSEC') or not pe.sec('.yingxue'):   # SAN12_NEWSEC: 자동 대응 결과와 대조할 때
        # 케이브로 쓸 구역이 없는 판(일본판): 실행 가능한 새 구역 0x2000 을 덧붙인다(뒤에 붙은 서명은 떼어 낸다)
        d0 = bytearray(pe.d)
        e = struct.unpack_from('<I', d0, 0x3c)[0]
        ns, osz = struct.unpack_from('<H', d0, e + 6)[0], struct.unpack_from('<H', d0, e + 20)[0]
        opt = e + 24
        tab = opt + osz
        assert tab + 40 * (ns + 1) <= min(x[3] for x in pe.secs), '구역 표에 빈 칸이 없음'
        name, va, vs, ra, rs = pe.secs[-1]
        nva, nra = (va + vs + 0xfff) & ~0xfff, (ra + rs + 0x1ff) & ~0x1ff
        d0[tab + 40 * ns:tab + 40 * ns + 40] = b'.s12map' + bytes(1) + struct.pack('<IIII', 0x2000, nva, 0x2000, nra) + bytes(12) + struct.pack('<I', 0x60000020)
        struct.pack_into('<H', d0, e + 6, ns + 1)
        struct.pack_into('<I', d0, opt + 56, nva + 0x2000)          # SizeOfImage
        struct.pack_into('<II', d0, opt + 96 + 8 * 4, 0, 0)         # 서명 디렉터리 비움
        struct.pack_into('<I', d0, opt + 64, 0)                     # 체크섬
        d0 = d0[:nra] + bytes(0x2000)
        tmp = os.path.join(OUT or ORIG, '_tmp_' + os.path.basename(EXE))
        open(tmp, 'wb').write(d0)
        pe = s12map.PE(tmp)
        os.remove(tmp)
        cave = pe.base + nva
    M = exemap.Mapper(ref, s12map.PE(exe0))
    C = M.code                                 # 기준판 코드 주소 -> 이 판의 주소
    # 자료 표의 주소는 내용으로 찾은 위치에서 계산(기준판에서는 상수와 같아야 한다)
    n_arc = len(g.arch)
    va_names = pe.off2va(g.off_names)
    va_base = va_names + 4 * n_arc + 4
    P = dict(NAMEPTR16=va_names + 64, BASE16=va_base + 64, BASE_END=va_base + 68,
             BASETBL=pe.off2va(g.off_tbl - 180), INFOTBL=pe.off2va(g.off_info),
             Color=pe.off2va(g.off_tbl) + 20, XY=pe.off2va(g.off_tbl) + 220, Z=pe.off2va(g.off_tbl) + 420,
             MiniMap=pe.off2va(g.off_tbl) + 620, MidMap=pe.off2va(g.off_tbl + 804))
    if is_ref:
        assert (P['NAMEPTR16'], P['BASE16'], P['BASE_END'], P['BASETBL'], P['INFOTBL']) ==             (VA_NAMEPTR16, VA_BASE16, VA_BASE_END, VA_BASETBL, VA_INFOTBL) and all(P[k] == VA_TBL[k] for k in VA_TBL), P
    assert n_arc == 17 and g.arch[16].startswith('resfiles_spitem0'), g.arch
    d = bytearray(pe.d)

    def put(va, data):
        o = pe.va2off(va)
        d[o:o + len(data)] = data

    def chk(va, old):
        o = pe.va2off(va)
        assert bytes(d[o:o + len(old) // 2]).hex() == old, hex(va)

    ncode = patch_ops(put, chk, C, P, cave, cfg, newid, is_ref)
    o = pe.va2off(cave)
    assert not any(pe.d[o:o + 0x2000]), '케이브 자리가 비어 있지 않음'
    open(os.path.join(OUT, os.path.basename(EXE)) if OUT else EXE, 'wb').write(d)

    sys.stdout.reconfigure(encoding='utf-8')
    print('새 아카이브 %s: 파일 %d개, 크기 %.1f MB' % (os.path.basename(ARC), nreal, os.path.getsize(ARC) / 2**20))
    for v in sorted(cfg):
        print('변형 %d(%s) <- %s:' % (v, s12map.NAMES[v], cfg[v].get('clone', v)), ' '.join('%s=%x' % (t, newid[v, t]) for t in TYPES))
    print('exe 패치 완료, 케이브 코드 %d 바이트' % ncode)


def revert():
    for p in (EXE, OLD_ARC):
        b = os.path.join(ORIG, os.path.basename(p))
        if os.path.exists(b):
            shutil.copy2(b, p)
    if os.path.exists(ARC):
        os.remove(ARC)
    sys.stdout.reconfigure(encoding='utf-8')
    print('원본으로 되돌림')


if __name__ == '__main__':
    {'build': build, 'revert': revert}[sys.argv[1]]()
