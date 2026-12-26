# =============================================================================
# generate_salt_crust.py
# 역할: 소금 사막 땅 질감(salt-crust)을 코드로 만든다. 알맞은 CC0 사진 질감이 없어서 직접 그린다.
#       말라붙은 소금 호수 바닥: 크기가 제각각인 갈라진 판, 군데군데 끊긴 금, 부드러운 얼룩, 잔 결정 알갱이.
# 결과: <출력폴더>/{albedo,normal,ao}.jpg (1024px, 끊김 없이 반복)
# 실행: python3 Tools/textures/generate_salt_crust.py [출력폴더]   (numpy, scipy, pillow 필요)
#       출력폴더를 안 적으면 Assets/_Project/Art/Textures/Regions/salt-crust
#
# 왜 이렇게 바꿨나: 예전 질감은 크기가 같은 육각형 판이 빈틈없이 깔려서 딱딱한 타일처럼 보였다.
#   - 판 크기를 두 종류(큰 판, 잔 조각)로 섞고, 점을 균등하게 펴지 않아 크기가 들쭉날쭉하게 했다.
#   - 금은 무늬 잡음으로 일그러뜨리고, 군데군데 사라지게(끊긴 금) 했다.
#   - 판 가장자리 솟음은 약하게, 판 안쪽은 부드러운 얼룩으로 색이 조금씩 다르게 했다.
# 눈 피로 방지 (CLAUDE.md 11번): 소금은 새하얗지 않게 따뜻한 회백색, 무늬 대비는 낮게.
# =============================================================================
import os
import sys
import numpy as np
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import gaussian_filter

SIZE = 1024
SEED = 20261214
DEFAULT_OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Art", "Textures", "Regions", "salt-crust")
OUT = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
rng = np.random.default_rng(SEED)


def periodic_noise(sigma):
    """끊김 없이 반복되는 0~1 부드러운 잡음 (sigma가 클수록 큼직한 얼룩)"""
    noise = gaussian_filter(rng.random((SIZE, SIZE)), sigma=sigma, mode="wrap")
    return (noise - noise.min()) / (noise.max() - noise.min())


ys, xs = np.mgrid[0:SIZE, 0:SIZE] / SIZE

# 금이 곧은 선이 되지 않게 좌표를 잡음으로 일그러뜨린다 (끊김 없이 반복되는 잡음이라 이음매도 맞는다)
warp_x = (periodic_noise(40) - 0.5) * 0.10 + (periodic_noise(12) - 0.5) * 0.03
warp_y = (periodic_noise(40) - 0.5) * 0.10 + (periodic_noise(12) - 0.5) * 0.03
wx = (xs + warp_x) % 1.0
wy = (ys + warp_y) % 1.0
coords = np.stack([wx.ravel(), wy.ravel()], axis=1)


def voronoi_edge(cells, jitter_seed):
    """판 경계까지 거리(0 = 금 위). 점을 그냥 흩뿌려 판 크기가 들쭉날쭉하다 (고르게 펴지 않는다)."""
    local = np.random.default_rng(jitter_seed)
    points = local.random((cells * cells, 2))
    tiled = np.concatenate([points + np.array([dx, dy]) for dx in (-1, 0, 1) for dy in (-1, 0, 1)])
    distances, owner = cKDTree(tiled).query(coords, k=2)
    # 판마다 다른 밝기 값(0~1): 같은 판이면 같은 값이라 판마다 색이 조금씩 다르다
    cell_tone = local.random(len(tiled))[owner[:, 0]]
    return ((distances[:, 1] - distances[:, 0]) * cells).reshape(SIZE, SIZE), cell_tone.reshape(SIZE, SIZE)


big_edge, big_tone = voronoi_edge(7, SEED + 1)     # 큰 판 (한 장 7개 안팎)
small_edge, small_tone = voronoi_edge(19, SEED + 2)  # 잔 조각 판

# 어느 쪽 무늬를 쓸지: 큼직한 얼룩 잡음으로 정한다 (잔 조각이 모인 자리와 큰 판 자리가 번갈아)
patch = periodic_noise(70)
use_small = np.clip((patch - 0.52) * 8.0, 0, 1)
edge = big_edge * (1 - use_small) + small_edge * use_small
cell_tone = big_tone * (1 - use_small) + small_tone * use_small

# 금이 보이는 정도: 군데군데 끊기고 약해진다 (모든 판이 닫힌 타일처럼 보이지 않게)
presence = np.clip((periodic_noise(30) - 0.22) * 4.0, 0, 1)
width = 0.03 + 0.03 * periodic_noise(25)          # 금 폭도 자리마다 다르게
crack = np.exp(-(edge / width) ** 2) * presence
rim = np.exp(-(edge / (width * 3.4)) ** 2) * presence * (0.4 + 0.6 * periodic_noise(20))

# 높이: 판 가장자리 살짝 솟음 + 금 파임 + 부드러운 기복 + 잔 결정 알갱이
height = rim * 0.45 - crack * 0.9 + (cell_tone - 0.5) * 0.35
height += periodic_noise(45) * 0.5 + periodic_noise(9) * 0.3 + periodic_noise(2.4) * 0.3 + periodic_noise(1.0) * 0.25
height = gaussian_filter(height, 0.7, mode="wrap")
height = (height - height.min()) / (height.max() - height.min())

# 색: 따뜻한 회백색 바탕 + 큼직한 얼룩(밝은 소금 / 약간 누런 흙빛) + 금 속 흙빛. 대비는 낮게
base = np.array([226, 220, 212], dtype=float)
bright = np.array([240, 237, 231], dtype=float)
earthy = np.array([196, 184, 168], dtype=float)
tone = periodic_noise(55)
tone2 = periodic_noise(14)
albedo = base[None, None, :] * np.ones((SIZE, SIZE, 1))
albedo = albedo + (bright - base) * (np.clip((tone - 0.45) * 2.2, 0, 1))[..., None] * 0.7
albedo = albedo + (earthy - base) * (np.clip((0.5 - tone) * 2.0, 0, 1) * 0.5 + tone2 * 0.15)[..., None] * 0.6
albedo = albedo + (cell_tone[..., None] - 0.5) * 16
albedo = albedo + (earthy - albedo) * (crack * 0.6)[..., None]
albedo += (periodic_noise(0.8)[..., None] - 0.5) * 20   # 결정 알갱이 느낌의 잔 얼룩
albedo = np.clip(albedo, 0, 255).astype(np.uint8)

# 노멀맵 (OpenGL 방식, 유니티와 같다): 높이 기울기에서 계산. 세기는 약하게
strength = 3.2
gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
normal = np.stack([-gx, gy, np.ones_like(gx)], axis=-1)
normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
normal_img = ((normal * 0.5 + 0.5) * 255).astype(np.uint8)

# 틈새 그늘: 주변보다 낮은 곳일수록 어둡게
cavity = gaussian_filter(height, 5, mode="wrap") - height
ao = np.clip(1.0 - np.clip(cavity, 0, None) * 3.0, 0.62, 1.0)
ao_img = (ao * 255).astype(np.uint8)

os.makedirs(OUT, exist_ok=True)
Image.fromarray(albedo).save(os.path.join(OUT, "albedo.jpg"), quality=88)
Image.fromarray(normal_img).save(os.path.join(OUT, "normal.jpg"), quality=90)
Image.fromarray(ao_img, mode="L").save(os.path.join(OUT, "ao.jpg"), quality=88)
print("saved", os.path.abspath(OUT))
