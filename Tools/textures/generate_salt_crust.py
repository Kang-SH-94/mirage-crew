# =============================================================================
# generate_salt_crust.py
# 역할: 소금 사막 땅 질감(salt-crust)을 코드로 만든다. 알맞은 CC0 사진 질감이 없어서 직접 그린다.
#       말라붙은 소금 호수 바닥의 "다각형 무늬"(가장자리가 조금 솟은 육각형 판)를 흉내 낸다.
# 결과: Assets/_Project/Art/Textures/Regions/salt-crust/{albedo,normal,ao}.jpg (1024px, 끊김 없이 반복)
# 실행: python3 Tools/textures/generate_salt_crust.py   (numpy, scipy, pillow 필요)
#
# 눈 피로 방지 (CLAUDE.md 11번): 소금은 새하얗지 않게 따뜻한 회백색, 무늬 대비는 낮게.
# =============================================================================
import os
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter

SIZE = 1024
CELLS = 11            # 한 장(땅 4m)에 다각형 약 11개 = 판 하나 약 1.2m
SEED = 20261213
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Art", "Textures", "Regions", "salt-crust")

rng = np.random.default_rng(SEED)

# 끊김 없이 반복되게: 점을 3x3으로 복사해 가장자리 너머 이웃까지 계산한다
count = CELLS * CELLS
points = rng.random((count, 2))
# 점을 고르게 펴서(로이드 완화 3번) 판 크기가 비슷한 육각형에 가깝게 만든다. 너무 뾰족한 조각이 생기지 않게
for _ in range(3):
    grid = (np.stack(np.mgrid[0:128, 0:128], axis=-1).reshape(-1, 2) + 0.5) / 128
    copies = np.concatenate([points + np.array([dx, dy]) for dx in (-1, 0, 1) for dy in (-1, 0, 1)])
    _, owner = cKDTree(copies).query(grid)
    owner = owner % count
    for i in range(count):
        mine = grid[owner == i]
        if len(mine):
            # 반복 경계를 넘는 점은 가까운 쪽 복사본으로 옮겨 평균을 낸다
            delta = (mine - points[i] + 0.5) % 1.0 - 0.5
            points[i] = (points[i] + delta.mean(axis=0)) % 1.0
tiled = np.concatenate([points + np.array([dx, dy]) for dx in (-1, 0, 1) for dy in (-1, 0, 1)])
tree = cKDTree(tiled)

ys, xs = np.mgrid[0:SIZE, 0:SIZE] / SIZE
coords = np.stack([xs.ravel(), ys.ravel()], axis=1)
distances, _ = tree.query(coords, k=2)
edge = (distances[:, 1] - distances[:, 0]).reshape(SIZE, SIZE) * CELLS  # 0 = 판 경계

def periodic_noise(scale, sigma):
    noise = rng.random((SIZE, SIZE))
    return gaussian_filter(noise, sigma=sigma, mode="wrap") * scale

# 높이: 경계에서 솟은 능선(소금이 밀려 올라온 자리) + 판 안쪽은 아주 조금 오목 + 잔 결정 알갱이
ridge = np.exp(-(edge / 0.09) ** 2)
crack = np.exp(-(edge / 0.018) ** 2)                # 능선 꼭대기의 가는 금
# 능선 폭은 판마다 조금씩 다르게(잡음), 판 안쪽은 부드럽게 오목
wobble = 1.0 + (periodic_noise(1.0, 18.0) - 0.5) * 3.0
ridge = np.exp(-(edge / (0.09 * wobble)) ** 2)
height = ridge * 0.9 - crack * 0.5 - 0.25 * (1 - np.exp(-edge / 0.35))
height += periodic_noise(1.0, 2.0) * 0.6 + periodic_noise(1.0, 10.0) * 1.2
height = gaussian_filter(height, 0.8, mode="wrap")
height = (height - height.min()) / (height.max() - height.min())

# 색: 차가운 쪽 회백색 (따뜻하면 모래처럼 보인다). 능선은 조금 밝게, 오목한 판 가운데·금은 흙빛이 비친다
base = np.array([234, 232, 228], dtype=float)
grime = np.array([192, 186, 178], dtype=float)
blotch = periodic_noise(1.0, 24.0)
blotch = (blotch - blotch.min()) / (blotch.max() - blotch.min())
mix = np.clip(0.55 - height * 0.6 + crack * 0.5 + blotch * 0.25, 0, 1)[..., None]
albedo = base * (1 - mix * 0.45) + grime * (mix * 0.45)
albedo += (periodic_noise(1.0, 0.7)[..., None] - 0.5) * 10  # 결정 반짝임 대신 아주 작은 얼룩
albedo = np.clip(albedo, 0, 255).astype(np.uint8)

# 노멀맵 (OpenGL 방식, 유니티와 같다): 높이 기울기에서 계산. 세기는 약하게
strength = 3.0
gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
normal = np.stack([-gx, gy, np.ones_like(gx)], axis=-1)
normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
normal_img = ((normal * 0.5 + 0.5) * 255).astype(np.uint8)

# 틈새 그늘: 주변보다 낮은 곳일수록 어둡게
cavity = gaussian_filter(height, 6, mode="wrap") - height
ao = np.clip(1.0 - np.clip(cavity, 0, None) * 4.0, 0.55, 1.0)
ao_img = (ao * 255).astype(np.uint8)

os.makedirs(OUT, exist_ok=True)
Image.fromarray(albedo).save(os.path.join(OUT, "albedo.jpg"), quality=88)
Image.fromarray(normal_img).save(os.path.join(OUT, "normal.jpg"), quality=90)
Image.fromarray(ao_img, mode="L").save(os.path.join(OUT, "ao.jpg"), quality=88)
print("saved", os.path.abspath(OUT))
