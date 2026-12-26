# 설계 전에 조사한 참고 자료

새 화면·시스템을 만들기 전에 다른 게임과 자료를 조사하고 핵심을 남긴다 (CLAUDE.md 3번). 새 항목은 맨 위에 추가한다.

## 가방(인벤토리) 화면 2차: 칸 격자 + 내 대원 모습 — 2026-12-13
- 출처: 사용자가 보낸 마인크래프트 인벤토리 화면(왼쪽 캐릭터 모습, 조합 칸, 아래 칸 격자), 위 1차 조사의 원칙들. Valheim 화면 자체 자료는 이번에도 검색에서 모드(InventorySlots: 칸 격자 + 툴팁 고정) 소개만 나왔다([Thunderstore InventorySlots](https://thunderstore.io/c/valheim/p/sighsorry/InventorySlots/v/1.4.1/)).
- 핵심: ① 칸 격자는 "몇 칸 남았나"가 한눈에 보인다 ② 내 캐릭터 모습이 보이면 "내 짐"이라는 느낌이 산다 ③ 설명은 고른 칸 하나만 크게 보여 주면 목록보다 덜 붐빈다(툴팁 고정과 같은 생각) ④ 한 번 누르면 보기, 두 번 누르면 쓰기.
- 우리가 따른 것: 마인크래프트 배치(왼쪽 모습, 오른쪽 위 칸, 아래 격자)만 빌리고 겉모습은 우리 배낭(가죽 덮개·버클 끈·천·바늘땀, 해 질 녘 톤)으로. 조합 칸 자리는 설명 쪽지. 도구 9칸(개수/한도 + 단축키 딱지), 보물은 한 칸에 하나(자루가 얼마나 찼는지 보이게). 쓸 수 없는 물건은 [사용] 대신 "어디서 쓰는지" 한 줄.
- 심리전: 내 가방 창은 나만 본다. 소매치기 장갑·진실의 가루 개수가 남에게 드러나지 않는 것은 그대로다.

## 가방(인벤토리) 화면 — 2026-12-12
- 출처: [Video Game Inventory UX Design (Acagamic)](https://acagamic.com/newsletter/2023/03/21/how-to-unlock-the-secrets-of-video-game-inventory-ux-design/), [GamesRadar: 인벤토리 화면 개선](https://www.gamesradar.com/this-is-how-to-improve-video-game-inventory-screens-sort-of), [Unity 인벤토리 개발 가이드(DEV)](https://dev.to/raiden_studio/how-to-create-an-inventory-system-in-unity-a-comprehensive-guide-for-game-developers-adn)
- 핵심: ① 보기 좋음보다 쓰기 편함이 먼저 (자주 쓰는 물건은 바로 닿게) ② 분류 없는 긴 목록은 나쁜 예 — 칸/분류로 나눈다 ③ 모든 물건에 그림 + 이름 + 설명(툴팁) ④ 소모/사용은 한 번에, 개수 한도가 눈에 보이게 ⑤ 쓴 뒤 즉시 피드백.
- 우리가 따른 것: 줄마다 그림·이름·개수(들고 있는 수/한도)·설명·[사용] 버튼, 보물은 따로 한 줄 요약(분류), 쓸 필요 없으면 버튼 비활성(낭비 방지), 사용 직후 화면 안내 글. 단축키는 화면 아래 한 줄에 표시.
- 한계: 검색에서 Valheim·PEAK·Deep Rock Galactic 화면 자체를 다룬 자료는 못 찾았다. 일반 원칙만 반영했고, 해당 게임 화면 비교는 다음 조사 때 보강한다.

## 2차 함정 4종 (이빨 덫, 굴러오는 바위, 포자 버섯, 벽 창) — 2026-12-13
- 출처: [Spelunky 2 함정 목록 (fandom)](https://spelunky.fandom.com/wiki/Sticky_Trap_(2)), [Spelunky 2 화살 함정 피하기 (Attack of the Fanboy)](https://attackofthefanboy.com/guides/spelunky-2-how-to-avoid-arrow-traps/), [Lethal Company 위험도 설명 (PC Invasion)](https://www.pcinvasion.com/hazard-levels-in-lethal-company-explained/), [Deep Rock Galactic 지역 순위 (TheGamer)](https://www.thegamer.com/deep-rock-galactic-every-biome-hoxxes-iv-ranked/)
- 핵심: ① Spelunky 화살 함정은 "생김새로 방향을 알 수 있고(입이 화살 방향)" 즉사가 아니며, 물건을 던져 미리 터뜨릴 수 있다 ② 밟는 곳과 터지는 곳이 떨어진 장치(화살·통나무·굴러오는 바위)가 많다 ③ 협동 게임 함정은 "누가 걸렸나"보다 "무리에게 어떤 일이 생기나"가 재미.
- 우리가 따른 것: 벽 창 = 벽의 틈 줄이 방향 단서, 딸깍 뒤 0.35초 예고, 즉사 없음. 굴러오는 바위·벽 창은 밟는 곳과 맞는 곳을 3m 넘게 떨어뜨려 "뒤사람이 밟으면 앞사람이 맞는" 의심을 만든다(게임 본질 = 심리전). 포자 버섯은 연막(구름 속 행동이 안 보임), 이빨 덫은 한 사람을 묶어 "기다려 줄까"를 고르게 한다. 맞는 장치는 환각으로 숨지 않는다(보이지 않는 것에 이유 없이 맞지 않게).

## 넓은 던전·동굴·유적 (지역당 약 15분) — 2026-12-13
- 출처: [Spelunky 레벨 생성 해설 (Tiny Subversions, Darius Kazemi)](https://tinysubversions.com/spelunkyGen/), [미로 생성 "자라는 나무" 방식 (Jamis Buck)](https://weblog.jamisbuck.com/2011/1/27/maze-generation-growing-tree-algorithm), Deep Rock Galactic 동굴(큰 방을 굴로 잇고 곁굴은 막다른 보상), Valheim 지하 묘지(방·복도·막다른 방의 보물)
- 핵심: ① 격자 칸마다 방을 두고 "반드시 이어지는 본길"을 먼저 판 뒤 곁가지를 붙이면 늘 끝까지 갈 수 있다 ② 깊이 우선만 쓰면 한 줄 길, 무작위 선택을 섞으면 갈림길·막다른 방이 생긴다 ③ 막다른 곳에 보상을 두면 "갈지 말지"를 고르게 된다.
- 우리가 따른 것: 던전 = 5×6 칸 "자라는 나무"(절반은 최근 방, 절반은 아무 방) + 고리 길 3개, 막다른 방 = 상자·비싼 보물 + 그 앞 함정. 같은 맵 씨앗이면 같은 던전(버그 재현). 심리전: 막다른 방은 본길에서 안 보여서 "누가 혼자 상자를 열고 왔나"를 아무도 모른다.
- 넓은 동굴: Deep Rock Galactic(큰 방을 좁은 굴로 잇고, 방마다 다른 표지: 빛 구멍·빛나는 버섯), Spelunky 2의 "돌아오는 굴"(표시 없는 지름길). 따른 것: 큰 방 둘(천장 빛 구멍) + 버섯 동굴(청록 빛 무리) = 랜드마크 셋, 막다른 곁굴 셋에 상자, 표시 없는 돌아오는 굴 하나. 심리전: 돌아오는 굴은 아는 사람만 써서 몰래 앞질러 상자를 먼저 열 수 있다.
- 넓은 유적: Breath of the Wild 레벨 디자인 해설(GDC 2017 "Breaking Conventions", 멀리서 보이는 높은 표지 + 언덕이 시야를 가려 다음 표지를 감추는 "삼각형 규칙"), Valheim 숲속 돌 고리·무너진 탑(보상 있는 작은 유적 터가 흩어진 숲). 따른 것: 숲 위로 보이는 오벨리스크·망루·수로 기둥 줄을 길잡이로, 둥근 언덕으로 다음 장소를 가리고, 막다른 유적 터(돌 고리·숨은 공터·언덕 사당)에 보상. 심리전: 숲과 기둥이 시야를 끊어서 누가 어느 갈림길에서 무엇을 챙겼는지 모른다.
- 1인칭 손·조준점 (2026-12-12): PEAK는 E로 상호작용하고 조준점이 화면 UI라 상황에 따라 바뀐다(조준점 모드 사례: thunderstore.io/c/peak/p/Nixi/RescueClawCrosshairMod). 사용자 설명대로 손은 평소 화면 밖, 손이 닿는 물건을 보면 조준점이 손 모양으로 바뀐다(AimHandIcon). 랜턴은 장비라 기본 맨손.
- 랜턴·어둠 (2026-12-12): Phasmophobia는 어둠 속에서 정신력이 빨리 닳고 밝은 곳에서는 느리게 닳는다 ([ScreenRant](https://screenrant.com/phasmophobia-sanity-effect-guide/)). 따라서 어둠 불안(DarkUnease): 불 없이 어두운 곳에 오래 있으면 시야 가장자리가 어두워지고, 불을 들면 빨리 가라앉는다. Colina: Legacy는 손전등으로 숨은 글자·단서를 드러낸다 → 랜턴 불빛으로 가짜 확인(LATER).

## 수호 석상 모양·흉내 상자 (2026-12-12)
- 출처: [Remnant 2 Stalking Statue](https://remnant2.wiki.fextralife.com/Stalking+Statue)(안 볼 때만 다가오고 공격 예고 동작이 약점), [TV Tropes: Living Motion Detector](https://tvtropes.org/pmwiki/pmwiki.php/Main/LivingMotionDetector), 수·당 무덤 문지기상([대만 중앙연구원 박물관](https://museum.sinica.edu.tw/en/collection/34/item/414/): 넓은 소매 옷에 갑옷, 칼을 몸 앞에 세워 두 손으로 잡음), 왕릉 무인석([Google Arts & Culture 장군석](https://artsandculture.google.com/asset/장군석/DwEn639ALZdnPA)).
- 핵심: 움직이는 석상이 무섭게 읽히려면 먼저 "진짜 조각상"으로 보여야 한다. 실제 문지기상은 사람 비율에 곧게 서서 칼자루에 두 손을 얹는다. 팔을 앞으로 뻗은 자세는 조각상이 아니라 좀비로 읽힌다.
- 우리가 따른 것: 투구·넓은 소매 옷·칼을 세운 문지기 자세, 한 덩어리로 깎은 돌(작은 이음 폭으로 또렷한 주름). 심리전: 똑같은 장식 석상 사이에 섞여서 "어느 것이 움직였나"를 모른다. 흉내 상자는 곁의 진짜 상자와 크기까지 같다.

## G 소금 사막 (신기루 호수) — 2026-12-13
- 출처: [Salar de Uyuni (Wikipedia)](https://en.wikipedia.org/wiki/Salar_de_Uyuni), [Incahuasi Island (Wikipedia)](https://en.wikipedia.org/wiki/Incahuasi_Island), [Mirage (Wikipedia)](https://en.wikipedia.org/wiki/Mirage), [Bonneville Salt Flats (Wikipedia)](https://en.wikipedia.org/wiki/Bonneville_Salt_Flats)
- 핵심: ① 소금 평원 바닥은 다각형(육각형에 가까운) 소금 껍질 무늬 ② 평원 한가운데 바위섬(인카와시 섬)이 유일한 높은 땅이라 멀리서 길잡이가 된다 ③ 소금 캐는 사람들이 소금 덩어리를 쌓아 두고 썰매로 나른다 ④ 더운 날 아래쪽 신기루는 멀리서 물웅덩이처럼 보이고 가까이 가면 사라진다.
- 우리가 따른 것: 직접 만든 다각형 소금 질감(낮은 대비), 둥근 바위섬 6개를 랜드마크로, 소금 블록 광부 야영지·썰매, 돌탑 대신 소금 블록 이정표. 신기루 물은 60m→22m에서 사라지고 진짜 짠물 웅덩이는 똑같이 생겼지만 남아 있다(걸어가 봐야 안다 = 확인할지 믿을지 고르는 순간). 길은 바닥 색 차이를 작게 두고 이정표로 찾게 했다.

## 이야기 전달·첫 구간 튜토리얼 — 2026-12-13
- 출처: [PC Gamer: 사람들이 건너뛰는 튜토리얼은 어떻게 만드나](https://www.pcgamer.com/how-developers-build-the-tutorials-you-skip), [TV Tropes: Instructive Level Design](https://tvtropes.org/pmwiki/pmwiki.php/Main/InstructiveLevelDesign)(Super Mario Bros. 1-1), [Puzzledorf 튜토리얼 회고 (Game Developer)](https://www.gamedeveloper.com/blogs/tutorial-design-in-puzzledorf-reflections), [Outer Wilds의 "보여 주기" 이야기 (Game Developer)](https://gamedeveloper.com/business/explaining-the-value-of-show-don-t-tell-storytelling-in-i-outer-wilds-i-)
- 핵심: ① 글은 대부분 건너뛴다 — 처음 장면은 보여 주고, 설명은 그 일이 처음 생길 때 숨은 조건으로 띄운다 ② 첫 구간은 실패하기 어려운 길 하나로 "해 보며" 배우게 ③ 이야기는 정해진 순서 없이 흩어진 기록·흔적을 모아 맞추는 방식이 탐험과 어울린다.
- 우리가 따른 것: 시작은 글 없이(가면 쓰는 장면은 다음 PR), 탐험가 기록 6장을 길가에 흩어 두고 E로 읽기(움직이면 닫힘, 몸이 묶이지 않아 친구를 기다리게 하지 않음), 얼굴 없는 탐험가·깊어질수록 금이 는 가면으로 "가면을 벗으면 어떻게 되나"를 글 없이 보여 준다. 심리전: 기록이 "넷 중 하나는 처음부터 넷이었나", "몫을 숨겨라", "믿어라, 아니면 믿지 마라"로 의심을 부추긴다.

## H 포자 버섯 늪 — 2026-12-13
- 출처: [Orono Bog Walk FAQ](https://umaine.edu/oronobogwalk/bog-faqs/), [Acton Quaking Bog](https://trails.actonma.gov/?p=376), [Valheim Mistlands 시야 불만 (Steam 토론)](https://steamcommunity.com/app/892970/discussions/0/3781373213480276753), [Mistlands 미리보기 (GamesRadar)](https://gamesradar.com/valheims-mistlands-update-is-spellbindingly-pretty-and-utterly-deadly)
- 핵심: ① 실제 늪 판자 길은 물 먹은 이탄 위에 짧은 구간을 이어 붙이고 말뚝·부표로 받친다, 낮은 난간으로 이끼 매트를 밟지 않게 한다 ② 흔들리는 이끼 매트(떠 있는 늪)는 땅처럼 보이지만 밑이 물이다 ③ Valheim 안개 지역은 "5m 앞도 안 보이는 안개 + 가파른 지형"이 길 찾기를 망친다는 불만이 많았다.
- 우리가 따른 것: 판자 길은 짧은 판자·장선·말뚝으로 물길 위에만 놓고, 이끼 늪(땅처럼 보이지만 빠지고 느려짐)을 함정 미끼 자리로 썼다(보물이 늪 건너에 보이면 건널지 돌아갈지 고르는 순간). 안개는 6~90m로 두어 15m 넘는 거대 버섯이 늘 길잡이로 보이게 했고, 땅은 완만하게(가파른 곳 없음) 두었다.

## 추방 투표 — 2026-12-13
- Project Winter: 투표로 판에서 빼지 않고 "기지(오두막)에서 내쫓는다". 상자·작업대·무전기를 못 쓰게 될 뿐 판은 계속한다 → 우리 "길 잃은 자": 야영지 시설·유물을 못 쓰고 야영지가 기다려 주지 않지만, 탈출구에 닿으면 보상 (https://www.nme.com/gaming-features/bored-of-among-us-play-project-winter-2846682)
- Among Us: 투표 뒤 정체 공개를 끌 수 있다(Confirm Ejects off) → 우리는 정체를 판 끝까지 숨겨 "맞게 쫓아냈나?" 의심을 남긴다. 누가 누구를 찍었는지도 숨기되, 손으로 가리키는 모습은 보이게 했다.
## 추방 투표: 실시간 표 수와 바꾸기 — 2026-12-13
- 출처: 마피아(오프라인 파티 게임)의 손 들기 투표, Feign(Steam)의 확정 전 표 바꾸기
- 핵심: 마피아는 누가 몇 표를 받았는지가 실시간으로 보여 막판 눈치 싸움이 생긴다. Feign은 시간이 끝나기 전까지 표를 바꿀 수 있다.
- 우리가 따른 것: 사람마다 받은 표 수만 머리 위에 숫자로 띄우고(누가 냈는지는 숨김), 닫히기 전까지 다른 대원·건너뛰기로 옮길 수 있다. 모두 내면 5초만 남겨 마지막으로 바꿀 틈을 준다. 쫓겨난 사람의 정체는 공개하지 않는다 (길 잃은 자도 살아서 탈출할 수 있으니).

## 몰래 배낭 뒤지기 (소매치기) — 2026-12-13
- 출처: [Steal It (Steam)](https://store.steampowered.com/app/2329790), [Pick-a-Pocket (Steam)](https://store.steampowered.com/app/2481440), Project Winter의 협동 속 배신
- 핵심: 소매치기 게임은 "등 뒤로 다가가 길게 누르기 + 상대가 돌아보면 실패"를 긴장의 중심으로 쓴다. 훔친 양은 작고, 들킬 위험이 크다.
- 우리가 따른 것: 등 뒤 110도·2.2m 안에서 3초 길게(1.6초는 짧다는 사용자 의견), 돌아서면 끊긴다. 야영지에서 산 소매치기 장갑(20 골드, 2개까지)이 하나씩 닳고, 25%(10~40 골드)를 가져온다. 당한 사람은 금액만 알고 누가 했는지는 모른다 → 그때 뒤에 있던 사람을 의심하게 된다. 두 손을 배낭에 대는 큰 자세라 목격자가 생길 수 있다.

## I 버려진 노천 광산 — 2026-12-13
- 출처: [Pit Terminology (Penn State MNG 230)](https://courses.ems.psu.edu/mng230/node/877), [Haul road geometry and strip ratio (REM)](https://www.scielo.br/j/remi/a/cXZtjHYqgtSPNDDrtrDPDWz), [Boras headframe (Arizona mining museum)](https://www.ammnre.arizona.edu/news/museum-history-boras-headframe), [Caphouse Colliery 나무 권양 바퀴 (Yorkshire Post)](https://www.yorkshirepost.co.uk/heritage-and-retro/heritage/last-wooden-winding-wheel-hauled-back-place-wakefields-mining-museum-2899570)
- 핵심: ① 노천 광산은 계단(벤치) 높이 5~15m, 아래 계단은 무너진 돌을 받는 받침 턱이다 ② 운반로는 벽을 따라 나선형으로 돌고 기울기 6~12%로 거의 일정하다 ③ 나무 권양탑은 A자 다리 + 꼭대기 바퀴(시브) + 떨어진 곳의 권양기로 줄을 끈다.
- 우리가 따른 것: 계단 높이 7m(사람 키 3배, 뛰어내릴 수 없는 높이)로 네 층, 운반로는 나선으로 내려가 바닥까지 기울기 0.14 안팎(모서리 한 곳 0.32). 지름길은 계단 벽의 기댄 사다리 하나뿐이라 "누가 먼저 내려가 기다리나"가 생긴다. 권양탑은 다리·가새·뒤 버팀대와 탑 밖 권양기 북으로 줄이 이어지게 했다. 굴러오는 바위·창 벽 함정이 밟은 사람보다 앞쪽을 쳐서 "누가 밟았나" 의심이 남는다.
- 상호작용 고르기 (2026-12-13): 1인칭 게임들은 가까운 후보를 먼저 거르고 화면 가운데 시선(조준점)으로 하나를 고르는 혼합 방식을 쓴다 (근접만 쓰면 고르기를 조절할 수 없고, 광선만 매 프레임 쏘면 비싸다). 우리는 근접 목록 + 시선과 "조준 기둥" 선분 거리 계산(물리 광선 없음)으로 따랐다. 참고: https://devforum.roblox.com/t/proximityprompts-vs-custom-interaction-mechanic/2400536 , https://forums.unrealengine.com/t/crosshair-change-when-hovering-interactive-objects-a-different-approach-from-even-tick/1750589

## 돌 던지기 (길게 눌러 멀리, 던진 돌 다시 줍기, 돌무더기 모양) — 2026-12-13
- 출처: [Horizon Forbidden West 돌 던지기](https://www.gamepressure.com/horizon-forbidden-west/rocks-how-to-throw/z0f6ac), [Atomic Heart 물건 던지기](https://gamepressure.com/misbits/how-to-throw-objects/z9d0d1), [Zombie Throw (누르는 시간 = 힘)](https://tmgb.itch.io/zombie-war), [Dying Light: The Beast 던진 무기 회수](https://allthings.how/dying-light-the-beast-how-to-throw-weapons-on-pc-and-controller)
- 핵심: ① 누르고 있는 시간만큼 힘이 차고 떼면 던진다 (오래 = 멀리) ② 던진 돌·무기는 땅에서 다시 주워 쓴다 ③ 힘이 차는 것을 화면에 보여 준다 (MisBits는 흰 원, 우리는 손을 뒤로 당기는 정도로).
- 우리가 따른 것: 0.9초 동안 힘이 차고(처음 빠르게), 빠르기 11→22m/s. 손이 화면 오른쪽 위로 당겨지는 만큼이 힘 표시라 HUD 글자를 늘리지 않았다. 깨지지 않은 돌은 E로 다시 줍고, 아주 세게 벽에 맞으면 깨진다. 돌무더기는 길표 돌탑(사람이 쌓은 표시) + 밝은 강돌로 바위와 구분했다.

- 조작 안내 (2026-12-13): 버튼 그림을 상호작용할 물체 가까이에서 그 순간에만 보여 주는 방식이 널리 쓰이고 사람들이 익숙하다. 글 안내는 막혔을 때 읽지 않고 넘기기 쉬워서 눈을 끄는 움직임(채워지는 고리 등)이 낫다. PEAK는 조작을 거의 글로 가르치지 않고 해 보며 배우게 하고, 연습 공간·주운 안내서로 보탠다. 우리는 "[키 그림] 짧은 동작" 칸으로 바꾸고, 길게 누르기는 키 둘레 고리가 차게, 돌은 처음 주울 때만 마우스 그림 칸으로 알렸다. 참고: https://medium.com/the-acagamic-tip-tuesday/the-acagamic-tip-tuesday-17-contextual-prompts-9d9fe0d13b13 , https://gamedev.net/tutorials/game-design/ux-for-games/7-ux-lessons-from-the-trenches-r4969 , https://peak.wiki.gg/wiki/How_to_play

## 빛먹이 무리 (빛에 달려들고 불에 타 죽는 나방 떼) — 2026-12-13
- 출처: [Why flying insects gather at artificial light (Fabian 외, Nature Communications 2024)](https://pmc.ncbi.nlm.nih.gov/articles/PMC10827719), [Minecraft 제안: 빛에 몰리는 육식 나방](https://feedback.minecraft.net/hc/en-us/community/posts/4409715139213-Deep-Dark-Carnivorous-Moths), [Beacon (나방 떼를 빛으로 이끌고 불에 잃는 퍼즐)](https://pragmatic-lynx.itch.io/beacon), [Mothlight (불을 켜 나방을 꾀어냄)](https://logan-baker.itch.io/mothlight)
- 핵심: ① 곤충은 불빛을 등지려는 습성 때문에 불빛 둘레를 맴돌다 갇힌다 (실제 습성이라 "빛에 끌리는 무리를 빛으로 쫓는다"는 어색하다) ② Minecraft 제안은 "밝은 곳일수록 나방이 붙는다"로 빛을 약점으로 만들었다 ③ Beacon·Mothlight는 빛으로 떼를 꾀어내고 불에 잃게 한다.
- 우리가 따른 것: 켜진 랜턴만 노리고(넣으면 숨는다), 들어 올리면 더 멀리서 알아챈다. 한 번 덮은 뒤 25초 쉬며 먹은 빛으로 빛난다. 동굴의 꺼진 화로에 랜턴 불을 1초 옮겨 붙이면 무리가 불로 날아들어 영원히 사라진다. 무리 폭은 지름 약 1m로 줄여 좁은 길에서도 비켜 갈 수 있게 했다.
- 야영지 보물 상인 "저울지기" (2026-12-13): Valheim의 상인 Haldor는 보석·호박 같은 "값나가는 물건"만 사고, 오른쪽 아래 버튼 하나로 팔아 고르는 재미가 없다(https://www.ginx.tv/en/valheim/valheim-how-to-get-valuable-items-sell-merchant). 우리는 상자가 아닌 사람(NPC)에게 팔게 하되, 칸마다 매입가 꼬리표를 달고 한 개씩 팔기 + 모두 팔기를 둘 다 둔다. 잔액은 나만 보인다(누가 얼마 벌었는지 모르게: 심리전).
- 쓰러진 대원의 배낭 뒤지기 (2026-12-13): PEAK는 쓰러진 동료를 배낭 칸에 업어 나르고 캠프 제단에서 되살릴 뿐, 시체 배낭을 뒤지는 기능은 확인되지 않았다 ([PEAK Death 위키](https://peak.wiki.gg/wiki/Death), [PEAK Backpack 위키](https://peak.wiki.gg/wiki/Backpack)). Lethal Company·Dark and Darker는 이번에 조사하지 못했다. 그래서 우리 안은 이미 있는 "몰래 배낭 뒤지기"(길게 누르며 몸을 숙임) 규칙을 따른다: 게이지는 창이 열리기 전에만 있고, 창 안에는 없다 (사용자 승인). 누가 뒤졌는지는 남이 모른다(심리전).
- 확대 유적 단지 (2026-12-13): 실제 유적 평면(열린 기둥 홀, 지붕 석판을 올린 회랑, 높은 신전 단, 지하 방)을 참고해 방과 층을 나눴다. 벽은 줄눈이 좁고 일정한 다듬은 돌쌓기(모서리 모따기), 바닥은 모래가 쌓인 돌판. 퍼즐은 건물 안 방에 넣어, 숨고 지켜볼 자리(기둥 홀, 위층 서고)와 속일 자리(가짜 보물 방)가 생긴다. 사용자 시안 승인: art-mock/ruins-temple/layout/.
