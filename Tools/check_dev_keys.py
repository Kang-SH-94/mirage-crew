# =============================================================================
# check_dev_keys.py  (자동 검사, GitHub Actions에서 PR마다 돈다)
# 역할: F1~F12 키를 읽는 스크립트가 스위치(DevTools.Enabled)를 확인하는지 본다.
# 왜: F11(판 끝내기), F12(가방 채우기) 같은 시험 키가 정식 빌드에 남아 있던 적이 있다.
#     화면에는 아무 표시가 없어서 사람이 눈치채기 어렵다.
# 고치는 법: 키를 읽는 함수 맨 앞에 `if (!DevTools.Enabled) return;`을 넣는다.
# 실행: python3 Tools/check_dev_keys.py   (문제가 있으면 목록을 찍고 실패로 끝난다)
# =============================================================================
import pathlib
import re
import sys

ROOT = pathlib.Path("Assets/_Project/Scripts")
FUNCTION_KEY = re.compile(r"\bf(?:1[0-2]|[1-9])Key\b|\bKey\.F(?:1[0-2]|[1-9])\b")
# 함수 시작 줄 (들여쓰기 4칸 + 이름 + 괄호). 이 저장소의 들여쓰기 규칙에 기댄다.
METHOD_START = re.compile(r"^ {4}(?! )[\w<>\[\], ]+\(.*\)\s*$")

problems = []
for path in sorted(ROOT.rglob("*.cs")):
    if "Editor" in path.parts:
        continue  # 에디터 코드는 빌드에 들어가지 않는다
    guarded = False
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        code = line.split("//")[0]
        if METHOD_START.match(code):
            guarded = False  # 새 함수가 시작되면 확인도 새로 해야 한다
        if "DevTools.Enabled" in code:
            guarded = True
        if FUNCTION_KEY.search(code) and not guarded:
            problems.append(f"{path}:{number}")

if problems:
    print("DevTools.Enabled를 확인하지 않고 F1~F12 키를 읽는 곳 (정식 빌드에 시험 키가 남음):")
    for line in problems:
        print("  " + line)
    sys.exit(1)
print("개발용 키 검사 통과")
