# =============================================================================
# generate_salt_rock.py
# 역할: 소금 첨탑·소금 덩이용 질감(salt-rock)을 코드로 만든다. 다각형 금 없이 거칠고 알갱이진 결정 소금 + 세로로 흐른 바람 결.
#       (땅 질감 salt-crust를 세로 기둥에 감으면 다각형 금이 휘어 붙어서 어색했다)
# 결과: <출력폴더>/{albedo,normal}.jpg (1024px, 끊김 없이 반복)
# 실행: python3 Tools/textures/generate_salt_rock.py [출력폴더]   (numpy, scipy, pillow 필요)
#       출력폴더를 안 적으면 Assets/_Project/Art/Textures/Regions/salt-rock
# =============================================================================
import os
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

SIZE = 1024
DEFAULT_OUT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "_Project", "Art", "Textures", "Regions", "salt-rock")
OUT = sys.argv[1] if len(sys.argv) > 1 else DEFAULT_OUT
rng = np.random.default_rng(20261214)


def noise(sigma_x, sigma_y):
    """끊김 없이 반복되는 0~1 잡음. sigma_y가 크면 세로로 길게 흐른다."""
    n = gaussian_filter(rng.random((SIZE, SIZE)), sigma=(sigma_y, sigma_x), mode="wrap")
    return (n - n.min()) / (n.max() - n.min())


# 높이: 세로로 흐른 바람 결(가늘고 길게) + 중간 덩어리 + 거친 알갱이
height = noise(1.5, 22) * 0.8 + noise(6, 30) * 0.7 + noise(14, 14) * 0.6 + noise(1.0, 1.0) * 0.45
height = (height - height.min()) / (height.max() - height.min())

# 색: 따뜻한 회백색, 결 사이 오목한 곳은 흙빛이 조금 비친다. 대비는 낮게
light = np.array([238, 232, 222], dtype=float)
dark = np.array([196, 184, 168], dtype=float)
t = np.clip(1.0 - height * 1.3 + (noise(18, 18) - 0.5) * 0.5, 0, 1)[..., None]
albedo = light * (1 - t * 0.6) + dark * (t * 0.6)
albedo += (noise(0.7, 0.7)[..., None] - 0.5) * 16
albedo = np.clip(albedo, 0, 255).astype(np.uint8)

strength = 4.0
gx = (np.roll(height, -1, axis=1) - np.roll(height, 1, axis=1)) * strength
gy = (np.roll(height, -1, axis=0) - np.roll(height, 1, axis=0)) * strength
normal = np.stack([-gx, gy, np.ones_like(gx)], axis=-1)
normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
normal_img = ((normal * 0.5 + 0.5) * 255).astype(np.uint8)

os.makedirs(OUT, exist_ok=True)
Image.fromarray(albedo).save(os.path.join(OUT, "albedo.jpg"), quality=88)
Image.fromarray(normal_img).save(os.path.join(OUT, "normal.jpg"), quality=90)
print("saved", os.path.abspath(OUT))
