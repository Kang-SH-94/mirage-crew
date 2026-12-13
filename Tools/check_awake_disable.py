# =============================================================================
# check_awake_disable.py  (자동 검사, GitHub Actions에서 PR마다 돈다)
# 역할: Awake에서 `enabled = false;`로 스크립트를 끄면서 Start도 가진 스크립트를 찾는다.
# 왜: Unity는 꺼진 스크립트의 Start를 "처음 켜질 때"까지 미룬다. Awake에서 끄면 Start 안의 알림 등록
#     (event +=)이나 번호 등록이 영영 안 돌 수 있다. 오류도 안 나서 눈치채기 어렵다.
#     (2026-12-13 테스트: 획득 카드, "+N 골드", 상자 금액, 몬스터 안내가 화면에 안 뜸)
# 고치는 법: `enabled = false;`를 Start 맨 앞으로 옮긴다.
# 실행: python3 Tools/check_awake_disable.py   (문제가 있으면 목록을 찍고 실패로 끝난다)
# =============================================================================
import pathlib
import re
import sys

ROOT = pathlib.Path("Assets/_Project/Scripts")


def method_body(source, name):
    match = re.search(r"void\s+" + name + r"\s*\(\s*\)\s*\{", source)
    if match is None:
        return None
    index = match.end()
    depth = 1
    while depth and index < len(source):
        if source[index] == "{":
            depth += 1
        elif source[index] == "}":
            depth -= 1
        index += 1
    return source[match.end():index - 1]


problems = []
for path in sorted(ROOT.rglob("*.cs")):
    source = path.read_text(encoding="utf-8")
    awake = method_body(source, "Awake")
    if awake is None or method_body(source, "Start") is None:
        continue
    # Awake 바로 안쪽(들여쓰기 8칸)의 `enabled = false;`만 본다. if 안의 오류 처리용 끄기는 괜찮다.
    if re.search(r"^ {8}enabled\s*=\s*false;", awake, re.MULTILINE):
        problems.append(str(path))

if problems:
    print("Awake에서 끄는데 Start가 있는 스크립트 (Start가 안 불릴 수 있음):")
    for line in problems:
        print("  " + line)
    print("고치는 법: enabled = false; 를 Start 맨 앞으로 옮긴다 (CLAUDE.md 2번).")
    sys.exit(1)
print("Awake 끄기 검사 통과")
