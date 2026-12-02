"""전국 한눈 바탕 굽기 (Claude, 2026-11-30 01:13 사용자: 「한반도 내에 있다는 느낌은 잘 들지가 않네 … 지도 지형이 나타나지가 않아서 그런가」).
전국 바탕 32 m 조각(hongdal-nb-0-*)은 땅과 바다가 같은 밝기(약 30)라 멀리서 반도 꼴이 안 보이고, 멀리서 보면 조각이 수백 장이라 앱 캐시(96장)를 넘어 위쪽 띠만 그려진다.
→ 조각 762장을 256 m 한 장(2,560 × 2,432)으로 줄여 붙이고, 바다는 어두운 남빛 · 남쪽 땅은 지형 음영을 살린 밝은 회색 · 해안선과 시도 경계를 그린다.
   북한 · 일본 · 중국 땅은 조각에서 바다(30 고른 빛)가 아닌 곳으로 가려 더 어둡게 둔다.
입력: Resources/HongdalNation(조각 · 공간 json) · 시군구 경계 geojson(vuski/admdongkor ver20261001 · 통계청 SGIS 공공누리 제1유형 · CC BY 4.0 — 전국 바탕과 같은 출처)
사용: python3 make_nation_overview.py <HongdalNation 폴더> <시군구 geojson> <결과 .bytes>"""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw
SRC, GEO, OUT = sys.argv[1:4]
space = json.load(open(os.path.join(SRC, 'hongdal-nation-base-space.json'), encoding='utf-8'))
L0 = space['levels'][0]; F = space['frame']
COLS, ROWS, TILE, MPP = L0['columns'], L0['rows'], L0['tile'], L0['metresPerPixel']
K = 8; T = TILE // K; W, H = COLS * T, ROWS * T; M = MPP * K            # 256 m/px
X0, Y1 = space['x0'], space['y1']; OW, OS, MX, MY = F['originLongitude'], F['originLatitude'], F['metresPerDegreeLongitude'], F['metresPerDegreeLatitude']
lum = np.full((H, W), 30.0, np.float32); sea = np.ones((H, W), np.float32)
for i, j in L0['tiles']:
    p = os.path.join(SRC, f"{space['tilePrefix']}-0-{i}-{j}.bytes")
    if not os.path.exists(p): continue
    a = np.asarray(Image.open(p).convert('L')).astype(np.float32)
    flat = (np.abs(a - 30) <= 0.5).astype(np.float32)
    lum[j * T:(j + 1) * T, i * T:(i + 1) * T] = a.reshape(T, K, T, K).mean(axis=(1, 3))
    sea[j * T:(j + 1) * T, i * T:(i + 1) * T] = flat.reshape(T, K, T, K).mean(axis=(1, 3))
px = lambda lon, lat: (((lon - OW) * MX - X0) / M, (Y1 - (lat - OS) * MY) / M)
mask = Image.new('L', (W, H), 0); ids = Image.new('L', (W, H), 0)
dm, di = ImageDraw.Draw(mask), ImageDraw.Draw(ids)
sidos = {}
for f in json.load(open(GEO, encoding='utf-8'))['features']:
    code = str(f['properties']['district_code']); sid = sidos.setdefault(code[:2], len(sidos) + 1)
    g = f['geometry']; polys = [g['coordinates']] if g['type'] == 'Polygon' else g['coordinates']
    for poly in polys:
        for k, ring in enumerate(poly):
            pts = [px(x, y) for x, y in ring]
            if len(pts) < 3: continue
            dm.polygon(pts, fill=0 if k else 255); di.polygon(pts, fill=0 if k else sid)
m = np.asarray(mask) > 127; sid = np.asarray(ids).astype(np.int16)
# 색
sea_c = np.array([15, 22, 31], np.float32); far_c = np.array([27, 30, 33], np.float32)
t = np.clip((lum - 12) / 32, 0, 1)[..., None]
land = np.array([52, 57, 58], np.float32) * (1 - t) + np.array([104, 108, 102], np.float32) * t
rgb = np.where(m[..., None], land, np.where((sea < 0.55)[..., None], far_c, sea_c))
def edge(a):
    e = np.zeros_like(a, bool)
    e[1:, :] |= a[1:, :] != a[:-1, :]; e[:-1, :] |= a[1:, :] != a[:-1, :]; e[:, 1:] |= a[:, 1:] != a[:, :-1]; e[:, :-1] |= a[:, 1:] != a[:, :-1]
    return e
coast = edge(m) & m
border = edge(sid) & m & ~coast & (sid > 0)
rgb[border] = rgb[border] * 0.45 + np.array([150, 160, 160]) * 0.55
rgb[coast] = np.array([150, 176, 182], np.float32)
Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).save(OUT, 'JPEG', quality=86, optimize=True)
print('overview', W, H, M, 'm/px', os.path.getsize(OUT), 'bytes', 'sido', len(sidos), 'land px', int(m.sum()))
