# =============================================================================
# check_generated_ignored.py  (자동 검사, GitHub Actions에서 PR마다 돈다)
# 역할: 에디터 메뉴(Build Test Map, Build Expedition Map 등)가 파일을 만들어 넣는 폴더가
#       모두 .gitignore에 들어 있는지 확인한다.
# 왜: 결과물 폴더가 .gitignore에 없으면, 사용자가 받아오기 → 메뉴 실행 → Play만 해도
#     GitHub Desktop 변경 목록에 "버려야 할 파일"이 생긴다 (2026-12-13 테스트: HUD 그림 Art/UI/Hud).
# 방법: Scripts/Editor 아래 `const string ...Folder/Path = "Assets/..."` 상수를 모두 모아,
#       그 폴더 안의 가상 파일 하나를 git check-ignore로 물어본다.
#       원본을 읽기만 하는 경로(올려 둔 글꼴, 사진 질감)는 아래 SOURCE_PATHS에 적어 뺀다.
# 실행: python3 Tools/check_generated_ignored.py   (문제가 있으면 목록을 찍고 실패로 끝난다)
# =============================================================================
import pathlib
import re
import subprocess
import sys

EDITOR_ROOT = pathlib.Path("Assets/_Project/Scripts/Editor")

# 결과물이 아니라 git에 올린 원본을 읽는 경로. 새 원본 경로를 쓰면 여기에 이유와 함께 더한다.
SOURCE_PATHS = {
    "Assets/_Project/Art/Fonts/Jua-Regular.ttf",   # 올려 둔 글꼴 (OFL)
    "Assets/_Project/Art/Textures/Regions",        # CC0 사진 질감 원본 jpg (.meta만 무시)
    "Assets/_Project/Art/Textures/Regions/",
}

CONSTANT = re.compile(r'const\s+string\s+\w*(?:Folder|Path)\s*=\s*"(Assets/[^"]+)"')

problems = []
for source in sorted(EDITOR_ROOT.rglob("*.cs")):
    text = source.read_text(encoding="utf-8")
    for match in CONSTANT.finditer(text):
        path = match.group(1)
        if path in SOURCE_PATHS:
            continue
        # 파일 경로(확장자 있음)는 그대로, 폴더면 그 안의 가상 파일로 묻는다.
        name = path.rsplit("/", 1)[-1]
        # 씬 폴더는 씬 파일(.unity)만 결과물이라 .unity로 묻는다.
        extension = ".unity" if "/Scenes" in path else ".asset"
        probe = path if "." in name else path.rstrip("/") + "/probe" + extension
        result = subprocess.run(["git", "check-ignore", "-q", "--no-index", probe])
        if result.returncode != 0:
            problems.append(f"{source}: {path}")

if problems:
    print("결과물 폴더인데 .gitignore에 없는 경로:")
    for line in problems:
        print("  " + line)
    print("고치는 법: 결과물이면 .gitignore에 폴더를 넣고 폴더 .meta만 올린다 (CLAUDE.md 4번).")
    print("원본이면 이 스크립트의 SOURCE_PATHS에 이유와 함께 더한다.")
    sys.exit(1)
print("결과물 폴더 .gitignore 검사 통과")
