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

## 현재 단계

프로토타입 1단계: 혼자 걸어다니는 작은 맵, 함정과 보물 몇 개.
테스트 맵은 Unity 메뉴 `Mirage Crew → Build Test Map`으로 만든다.
