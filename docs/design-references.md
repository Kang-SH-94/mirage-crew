# 설계 전에 조사한 참고 자료

새 화면·시스템을 만들기 전에 다른 게임과 자료를 조사하고 핵심을 남긴다 (CLAUDE.md 3번). 새 항목은 맨 위에 추가한다.

## 가방(인벤토리) 화면 — 2026-12-12
- 출처: [Video Game Inventory UX Design (Acagamic)](https://acagamic.com/newsletter/2023/03/21/how-to-unlock-the-secrets-of-video-game-inventory-ux-design/), [GamesRadar: 인벤토리 화면 개선](https://www.gamesradar.com/this-is-how-to-improve-video-game-inventory-screens-sort-of), [Unity 인벤토리 개발 가이드(DEV)](https://dev.to/raiden_studio/how-to-create-an-inventory-system-in-unity-a-comprehensive-guide-for-game-developers-adn)
- 핵심: ① 보기 좋음보다 쓰기 편함이 먼저 (자주 쓰는 물건은 바로 닿게) ② 분류 없는 긴 목록은 나쁜 예 — 칸/분류로 나눈다 ③ 모든 물건에 그림 + 이름 + 설명(툴팁) ④ 소모/사용은 한 번에, 개수 한도가 눈에 보이게 ⑤ 쓴 뒤 즉시 피드백.
- 우리가 따른 것: 줄마다 그림·이름·개수(들고 있는 수/한도)·설명·[사용] 버튼, 보물은 따로 한 줄 요약(분류), 쓸 필요 없으면 버튼 비활성(낭비 방지), 사용 직후 화면 안내 글. 단축키는 화면 아래 한 줄에 표시.
- 한계: 검색에서 Valheim·PEAK·Deep Rock Galactic 화면 자체를 다룬 자료는 못 찾았다. 일반 원칙만 반영했고, 해당 게임 화면 비교는 다음 조사 때 보강한다.

## 2차 함정 4종 (이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창) — 2026-12-13
- 출처: [Spelunky 2 함정 목록 (fandom)](https://spelunky.fandom.com/wiki/Sticky_Trap_(2)), [Spelunky 2 화살 함정 피하기 (Attack of the Fanboy)](https://attackofthefanboy.com/guides/spelunky-2-how-to-avoid-arrow-traps/), [Lethal Company 위험도 설명 (PC Invasion)](https://www.pcinvasion.com/hazard-levels-in-lethal-company-explained/), [Deep Rock Galactic 지역 순위 (TheGamer)](https://www.thegamer.com/deep-rock-galactic-every-biome-hoxxes-iv-ranked/)
- 핵심: ① Spelunky 화살 함정은 "생김새로 방향을 알 수 있고(입이 화살 방향)" 즉사가 아니며, 물건을 던져 미리 터뜨릴 수 있다 ② 밟는 곳과 터지는 곳이 떨어진 장치(화살·통나무·굴러오는 바위)가 많다 ③ 협동 게임 함정은 "누가 걸렸나"보다 "무리에게 어떤 일이 생기나"가 재미.
- 우리가 따른 것: 벽 창 = 벽의 틈 줄이 방향 단서, 딸깍 뒤 0.35초 예고, 즉사 없음. 굴러오는 바위·벽 창은 밟는 곳과 맞는 곳을 3m 넘게 떨어뜨려 "뒤사람이 밟으면 앞사람이 맞는" 의심을 만든다(게임 본질 = 심리전). 포자 버섯은 연막(구름 속 행동이 안 보임), 이빨 덫은 한 사람을 묶어 "기다려 줄까"를 고르게 한다. 맞는 장치는 환각으로 숨지 않는다(보이지 않는 것에 이유 없이 맞지 않게).

## G 소금 사막 (신기루 호수) — 2026-12-13
- 출처: [Salar de Uyuni (Wikipedia)](https://en.wikipedia.org/wiki/Salar_de_Uyuni), [Incahuasi Island (Wikipedia)](https://en.wikipedia.org/wiki/Incahuasi_Island), [Mirage (Wikipedia)](https://en.wikipedia.org/wiki/Mirage), [Bonneville Salt Flats (Wikipedia)](https://en.wikipedia.org/wiki/Bonneville_Salt_Flats)
- 핵심: ① 소금 평원 바닥은 다각형(육각형에 가까운) 소금 껍질 무늬 ② 평원 한가운데 바위섬(인카와시 섬)이 유일한 높은 땅이라 멀리서 길잡이가 된다 ③ 소금 캐는 사람들이 소금 덩어리를 쌓아 두고 썰매로 나른다 ④ 더운 날 아래쪽 신기루는 멀리서 물웅덩이처럼 보이고 가까이 가면 사라진다.
- 우리가 따른 것: 직접 만든 다각형 소금 질감(낮은 대비), 둥근 바위섬 6개를 랜드마크로, 소금 블록 광부 야영지·썰매, 돌탑 대신 소금 블록 이정표. 신기루 물은 60m→22m에서 사라지고 진짜 짠물 웅덩이는 똑같이 생겼지만 남아 있다(걸어가 봐야 안다 = 확인할지 믿을지 고르는 순간). 길은 바닥 색 차이를 작게 두고 이정표로 찾게 했다.
