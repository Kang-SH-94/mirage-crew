// =============================================================================
// SfxNames.cs
// 역할: 효과음 이름표 모음. 소리 파일 이름(Resources/Audio/Sfx/<이름>.ogg)과 같다.
// 붙이는 곳: 어디에도 붙이지 않는다 (이름 목록일 뿐).
//
// 왜 글자를 직접 쓰지 않고 상수로 두나:
//   "trap_spikee"처럼 글자를 잘못 쓰면 소리가 조용히 안 난다. 상수로 두면 틀릴 때 컴파일 오류로 바로 알 수 있다.
//   새 소리를 넣으면 여기에 한 줄 추가한다. 소리 파일은 Tools/audio/generate_sounds.py로 만든다.
// =============================================================================
public static class SfxNames
{
    // 발소리는 뒤에 _1 ~ _3이 붙은 변형이 있다 (같은 소리가 반복되면 귀가 피곤해서). 아래는 접두어.
    public const string StepDirt = "step_dirt";
    public const string StepStone = "step_stone";
    public const string StepWet = "step_wet";
    public const string StepWater = "step_water";     // 물속 걸음 (뒤에 _1 ~ _3)
    public const string WaterEnter = "water_enter";   // 물에 들어설 때 첨벙
    public const string WaterExit = "water_exit";     // 물에서 나올 때
    public const int StepWaterVariants = 3; // 물속 걸음은 변형 3개만 있다 (StepVariants보다 적다)
    public const int StepVariants = 5;

    public const string LandDirt = "land_dirt";
    public const string LandStone = "land_stone";
    public const string LandWet = "land_wet";
    public const string Jump = "jump";

    public const string TrapSpike = "trap_spike";
    public const string TrapDart = "trap_dart";
    public const string TrapLog = "trap_log";
    public const string TrapPitfall = "trap_pitfall";
    public const string TrapSnare = "trap_snare";
    public const string TrapHit = "trap_hit";
    public const string TrapJaw = "trap_jaw";         // 이빨 덫: 철컥
    public const string TrapBoulder = "trap_boulder"; // 굴러오는 바위: 쐐기 우지끈 + 구르는 우르릉
    public const string TrapSpore = "trap_spore";     // 포자 버섯: 푸슉 + 기침
    public const string TrapSpear = "trap_spear";     // 벽 창: 딸깍 ... 슉

    public const string Hurt = "hurt";
    public const string Death = "death";
    public const string Respawn = "respawn";

    public const string ChestCreak = "chest_creak";
    public const string ChestOpen = "chest_open";
    public const string Coin = "coin";
    public const string Pickup = "pickup";
    public const string RelicLift = "relic_lift";

    public const string PhantomVanish = "phantom_vanish";
    public const string PhantomCrumble = "phantom_crumble";

    public const string UiClick = "ui_click";
    public const string LanternToggle = "lantern_toggle";
    public const string PassageWhoosh = "passage_whoosh";
    public const string CountdownTick = "countdown_tick";
    public const string DepartChime = "depart_chime";
    public const string Escape = "escape";

    public const string PlateClick = "plate_click";
    public const string StoneSlide = "stone_slide";
    public const string DialTurn = "dial_turn";
    public const string PuzzleSolved = "puzzle_solved";
    public const string FenceBreak = "fence_break";

    // 동굴 물방울도 _1 ~ _3 변형
    public const string Drip = "drip";
    public const int DripVariants = 3;

    // 몬스터·돌 (Tools/audio/generate_sounds.py의 make_monster_sfx)
    public const string FoxSnatch = "monster_fox_snatch";
    public const string GoatStomp = "monster_goat_stomp";
    public const string GoatRam = "monster_goat_ram";
    public const string SwarmSnuff = "monster_swarm_snuff";
    public const string SwarmBurn = "monster_swarm_burn";   // 빛먹이 무리가 화로 불에 타 버림
    public const string BrazierLight = "brazier_light";     // 꺼진 화로에 불이 붙음
    public const string StatueGrind = "monster_statue_grind";
    public const string MimicChomp = "monster_mimic_chomp";
    public const string StoneThrow = "stone_throw";
    public const string StoneHit = "stone_hit";
    public const string StoneTapHollow = "stone_tap_hollow";    // 돌이 덮개 위에 떨어졌을 때 속이 빈 듯한 텅 (함정 찾기 단서)
    public const string StepHollow = "step_hollow";             // 덮개 둘레 발소리에 아주 작게 겹치는 빈 소리 (함정 찾기 단서)
}
