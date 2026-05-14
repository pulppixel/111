# 2D 핵 앤 슬래시 전투 프로토타입

무게감 있는 액션과 히트 피드백에 집중한 인게임 전투 루프.

## 데모 영상

_(녹화 후 링크)_

## 실행

- 버전: `6000.3.15f1`
- 씬: `Assets/Scenes/MainScene.unity`

## 조작

### 키 바인딩

| 행동 | 키보드 | 게임패드 |
|---|---|---|
| 이동 | `WASD` / 방향키 | 좌스틱 · D패드 |
| 점프 | `Space` | `A` |
| 회피 | `Ctrl` | `RB` |
| 달리기 (홀드) | `Shift` | `LB` |
| 공격 | `J` | `X` |
| Skill 1 — Dagger Throw | `K` | `Y` |
| Skill 2 — Frost Slam | `L` | `B` |
| 일시정지 | `Esc` | `Start` |

### 전투 동작

| 동작 | 입력 | 조건 |
|---|---|---|
| 평타 콤보 | `J` 연타 | 지상 |
| 공중 평타 | `J` | 공중 |
| 공중 어퍼 | `↑` + `J` | 공중 |
| 내려찍기 | `↓` + `J` | 공중 |
| 벽 평타 | `J` | 벽 매달림 중 |
| 돌진 공격 | `J` | 대시·달리기 직후 |
| 발판 통과 | `↓` + `Space` | — |

## 콘텐츠

- 적 5종: Slime · Slime (Ranged) · Rat · Bat · Mimic (보스)
- 웨이브 6개 (일반 5 + 보스)
- 스킬 2종: Dagger Throw · Frost Slam

## 주요 구현

- 전투 피드백 — hit-stop · 스크린 셰이크(Cinemachine) · 혈흔 파티클 · 웨이브 클리어 슬로우모
- 액션 무게감 — 모든 동작이 시작 -> 타격 -> 후딜 3단계, 회피 무적과 행동 잠금을 분리
- 적 AI — 직접 구현한 FSM (Idle -> Chase -> 예비동작 -> 공격 -> 후딜), 근접·원거리·비행 + 보스
- 웨이브 — 6웨이브 거리 기반 스폰, 웨이브 사이 BGM 덕킹 / 보스전 곡 전환

## 구조

```
Assets/
├─ Scripts/
│  ├─ Player/      이동 · 전투 · 체력 · 애니메이션
│  ├─ Enemy/       적 AI(FSM) · 체력 · 웨이브
│  ├─ Combat/      히트박스 · hit-stop · 발사체 · 사운드
│  ├─ Animation/   ScriptableObject 스프라이트 클립
│  ├─ UI/          HP · 웨이브 · 보스 바
│  └─ Camera/      Cinemachine 카메라
├─ Prefabs/        엔티티 · 적 · UI 프리팹
├─ Art/            스프라이트 · 타일셋 · 사운드
└─ Scenes/         MainScene
```

- 적 AI = 추상 베이스(`EnemyAIBase`) + 근접 / 원거리 / 비행 서브클래스, 보스는 별도
- 애니메이션 = 프레임 + 전투 메타데이터(데미지·히트박스·VFX)를 담은 SO 클립
- 전투 연출(hit-stop·셰이크·슬로우모·사운드)은 카메라 상주 싱글톤으로 분리

## 에셋 출처

| 분류 | 에셋 | 출처 | 라이선스 |
|---|---|---|---|
| 타일셋 | Sidescroller Fantasy — 16x16 Forest Sprites | [Anokolisa](https://anokolisa.itch.io/sidescroller-pixelart-sprites-asset-pack-forest-16x16) | Free for commercial use |
| 배경 | Hero's Journey — Moon Graveyard | [Anokolisa](https://anokolisa.itch.io/moon-graveyard) | Free for commercial use |
| 플레이어 | Animated Pixel Adventurer | [rvros](https://rvros.itch.io/animated-pixel-hero) | Free for commercial use |
| 적 | Monsters Creatures Fantasy 2 | [LuizMelo](https://luizmelo.itch.io/monsters-creatures-fantasy-2) | CC0 |
| VFX | Pixel Art VFX - Warrior | [Frostwindz](https://frostwindz.itch.io/pixel-art-skill-animations-warrior) | Free for commercial use |
| VFX | Pixel Art VFX - Frost Knight | [Frostwindz](https://frostwindz.itch.io/pixel-art-vfx-frost-knight-free-version) | Free for commercial use |
| VFX | Pixel Art VFX - Impacts | [Frostwindz](https://frostwindz.itch.io/pixel-art-vfx-impacts-free-version) | Free for commercial use |
| SFX | Free Fantasy SFX Pack | [TomMusic](https://tommusic.itch.io/free-fantasy-200-sfx-pack) | Royalty-free |
| SFX | 400 Sounds Pack | [Chequered Ink](https://ci.itch.io/400-sounds-pack) | Royalty-free |
| BGM (일반 전투) | Dramatic Orchestral Combat Music Loop | [Cyberwave-Orchestra](https://pixabay.com/music/adventure-dramatic-orchestral-combat-music-loop-382814/) | Pixabay License |
| BGM (보스) | Risk | [StudioKolomna](https://pixabay.com/music/main-title-risk-136788/) | Pixabay License |
| BGM (승리) | Documentary Loop | [leberch](https://pixabay.com/music/ambient-documentary-loop-254398/) | Pixabay License |
| BGM (패배) | Dark Action | [AtlasAudio](https://pixabay.com/music/horror-scene-dark-action-519594/) | Pixabay License |
| 폰트 | BoldPixels | [Yūki](https://yukipixels.itch.io/boldpixels) | Free for commercial use |
