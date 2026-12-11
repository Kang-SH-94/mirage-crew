# Mirage Crew (미라지 크루)

1~8명이 랜덤으로 생성된 오지를 지역별로 돌파해 탈출하는 협동 탐험 게임.
매 지역마다 누군가는 자기도 모르게 환각에 걸려 있고, 원정대 안에는 정글이 만든 가짜 대원 "신기루"가 섞여 있을 수 있다.

- 기획서: https://claude.ai/artifact/SVZN8ca1HcCYPLDeeNwU1Z
- 엔진: Unity 6.7 LTS (C#)
- 플랫폼: PC (Steam)

## 폴더 구조 (Assets/_Project)

| 폴더 | 내용 |
| --- | --- |
| Scripts/Core | 게임 흐름, 판 진행, 지역 전환 |
| Scripts/Player | 이동, 조작, 카메라 |
| Scripts/Traps | 함정 움직임(종류별)과 발동 효과(흙먼지, 소리) |
| Scripts/Hallucination | 환각 배정과 가짜 오브젝트 표시 |
| Scripts/Network | 멀티플레이 연결 |
| Scripts/UI | 화면 UI |
| Scripts/World | 맵에 놓이는 것 (풀 그리기 등) |
| Scripts/Editor | 에디터 전용 도구 (게임 빌드에 안 들어감) |
| Scenes | 씬 |
| Prefabs | 프리팹 |
| Art | 모델, 텍스처, 머티리얼, 셰이더, 후처리 설정 (코드로 만든 것 + 무료 에셋) |
| Audio | 효과음, 음악 |
| Localization | 번역표 (Resources/Strings.csv: 한/영/일/중) |
| Tests/EditMode | 자동 테스트 (Window → General → Test Runner에서 실행) |

## 현재 단계

프로토타입 1단계: 혼자 걸어다니는 작은 맵, 함정과 보물 몇 개.
테스트 맵은 Unity 메뉴 `Mirage Crew → Build Test Map`으로 만든다. 씬·머티리얼·메시는 이 메뉴가 만드는 결과물이라 git에 올리지 않는다 (처음 받으면 한 번 누르면 생긴다).

## 환각 시스템 (1차)

- 지역이 시작될 때 50% 확률로 내가 환각에 걸린다 (본인은 모른다). 다음 지역에서 다시 정한다.
- 환각에 걸리면 진짜 함정 일부가 안 보이고(밟으면 아프다), 가짜 함정·보물이 진짜와 똑같은 모양으로 보인다.
- 가짜를 만지면 천천히 줄어들며 사라진다. 가짜만 아주 살짝 흔들린다 (설정에서 끌 수 있다).
- 정답은 `HallucinationAuthority`(서버 역할)만 안다. 화면 쪽 `HallucinationView`는 받은 목록만 그린다.
- 개발용 키: F7 흔들림 켜기/끄기, F8 환각 모드 바꾸기(확률대로 → 무조건 걸림 → 무조건 안 걸림), F9 정답 보기.
