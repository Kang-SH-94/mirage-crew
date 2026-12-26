# =============================================================================
# check_meta_files.py  (자동 검사, GitHub Actions에서 PR마다 돈다)
# 역할: 저장소에 올라간 Assets/_Project 아래 모든 파일·폴더에 짝이 되는 .meta가 같이 올라갔는지,
#       반대로 주인 없는 .meta(지운 파일의 흔적)가 남아 있지 않은지 확인한다.
# 왜: .meta 안에는 Unity가 에셋을 알아보는 번호(GUID)가 들어 있다. .meta가 빠진 채로 올라가면
#     다른 PC에서 Unity가 새 번호를 만들고, 그 에셋을 쓰던 씬·프리팹의 연결이 조용히 끊긴다
#     (업데이트 뒤 "아무것도 안 바꿨는데 깨지는" 대표적인 원인).
# 예외: .gitignore로 일부러 올리지 않는 것(에디터 메뉴가 만드는 Generated 폴더, 지역 텍스처 .meta 등)은
#       짝이 없어도 괜찮다. git이 "무시하는 경로"라고 답하면 문제로 세지 않는다.
# 실행: python3 Tools/check_meta_files.py   (문제가 있으면 목록을 찍고 실패로 끝난다)
# =============================================================================
import subprocess
import sys

ROOT = "Assets/_Project"


def git_lines(args, stdin_text=None):
    result = subprocess.run(["git"] + args, input=stdin_text, capture_output=True, text=True)
    return [line for line in result.stdout.splitlines() if line]


tracked_files = set(git_lines(["ls-files", "--", ROOT]))

# 올라간 파일들의 모든 상위 폴더도 "있는 것"으로 친다 (git은 폴더 자체를 기록하지 않기 때문).
tracked_folders = set()
for path in tracked_files:
    parts = path.split("/")
    for depth in range(len(parts) - 1, 2, -1):  # Assets/_Project 자체는 빼고 그 아래만
        tracked_folders.add("/".join(parts[:depth]))
existing = tracked_files | tracked_folders

# 짝이 없는 후보를 먼저 모은다.
# 이름이 점(.)으로 시작하는 파일(.gitkeep 등)은 Unity가 숨은 파일로 보고 .meta를 만들지 않는다.
missing_meta = sorted(p + ".meta" for p in existing
                      if not p.endswith(".meta") and not p.split("/")[-1].startswith(".")
                      and p + ".meta" not in tracked_files)
orphan_meta = sorted(p for p in tracked_files if p.endswith(".meta") and p[:-5] not in existing)

# 후보 가운데 .gitignore가 일부러 빼 둔 경로는 정상이다. 한 번에 물어봐서 빠르게 처리한다.
# 폴더 규칙("Generated/"처럼 / 로 끝나는 것)은 끝에 / 를 붙여 물어야 맞으므로 두 모양으로 다 묻는다.
candidates = missing_meta + [p[:-5] for p in orphan_meta]
questions = candidates + [p + "/" for p in candidates]
answers = git_lines(["check-ignore", "--no-index", "--stdin"], "\n".join(questions) + "\n") if candidates else []
ignored = {a.rstrip("/") for a in answers}

problems = []
problems += [".meta 없음: " + p[:-5] for p in missing_meta if p not in ignored]
problems += ["주인 없는 .meta: " + p for p in orphan_meta if p[:-5] not in ignored]

if problems:
    print("\n".join(problems))
    print(f"\n{len(problems)}개 문제. Unity를 한 번 열어 만든 .meta를 같이 올리거나, 지운 파일의 .meta도 같이 지운다.")
    sys.exit(1)
print(f"meta 파일 검사 통과 (올라간 파일 {len(tracked_files)}개)")
