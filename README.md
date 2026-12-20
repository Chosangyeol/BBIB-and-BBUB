# 삡앤뿝 (BBIB and BBUB) · 우주 매듭 대청소

한 줄로 묶인 두 우주 청소 로봇을 둘이서 조작해, 장애물에 감긴 줄을 풀고 쓰레기를 모으는 2인 협동·경쟁 퍼즐 액션 게임입니다.

🏆 **2026 대전 inD 게임잼 우수상** · [관련 기사](https://www.gcn.kr/news/articleView.html?idxno=51712)

| 항목 | 내용 |
| --- | --- |
| 개발 기간 | 2026.08.07 ~ 08.09 (게임잼, 2박 3일) |
| 엔진 / 언어 | Unity 6 (6000.3.25f1, 2D URP) / C# |
| 장르 | 2D 탑뷰 · 로컬 2인 협동·경쟁 · 퍼즐 액션 (PC) |
| 개발 인원 | 6인 (기획 1, 개발 4, 아트 1) |

## 🎮 게임 방법

- 두 플레이어가 로컬에서 줄에 묶인 로봇을 하나씩 조작합니다.
- 스테이지가 시작되면 줄이 기둥(Peg)에 감긴 채로 놓여 있습니다. 줄을 모두 풀고 쓰레기를 다 모은 뒤, 둘이 함께 로켓에 타면 클리어입니다.
- 서로 반대로 당겨 줄이 팽팽한 상태가 오래 이어지면 줄이 끊어지고, 제한 시간이 끝나거나 함정에 걸려도 실패합니다.

## 🏗️ 게임 구조

씬 흐름은 `IntroCutscene` → `Lobby`(스테이지 선택) → `level_1` ~ `level_8` → `EndingCutscene`입니다. 각 레벨 씬은 같은 매니저 구성 위에 기둥, 함정, 쓰레기 배치만 다르게 얹는 방식입니다.

```mermaid
flowchart LR
  subgraph Core[로프 코어]
    Rope[RopeSystem<br/>베를레 밧줄·감김·장력]
    Peg[PegManager / Peg<br/>줄이 감기는 기둥]
  end
  Player[PlayerController ×2<br/>이동·당기기] <-->|양 끝 연결| Rope
  Peg --> Rope
  Effector[Effector<br/>속도 효과 합산] --> Player
  subgraph Obstacles[함정·기믹]
    Effects[플레이어 효과<br/>Slow·Kill·Knockback·Pull·Laser]
    Monsters[SleepingMonster·WallChargeMonster<br/>ThrowingMonster]
    Map[ButtonInteract → Door<br/>ObstacleMove]
  end
  Effects --> Effector
  Effects -->|사망| HUD
  Monsters -->|사망| HUD
  Trash[TrashManager<br/>쓰레기 수집] --> HUD[CanvasIngame<br/>타이머·장력 게이지·승패]
  Rope -->|감긴 각도·장력| HUD
  HUD -->|클리어| Win[TryWinArea<br/>로켓 탑승]
  StageData[(StageData<br/>ScriptableObject)] --> Init[StageInitializer<br/>시작 위치·줄 모양 복원]
  Init --> Rope
```

| 구성 요소 | 역할 |
| --- | --- |
| `RopeSystem` | 두 플레이어를 잇는 베를레(Verlet) 밧줄. 기둥 감김 판정, 최대 길이와 장력, 끊어짐 처리 |
| `PegManager`, `Peg` | 줄이 감길 수 있는 기둥 목록과 시작 시 감김 방향·횟수 |
| `PlayerController`, `PlayerManager` | 두 플레이어의 이동·당기기 입력, 줄 연결, 사망 처리 |
| `Effector` | 함정이 거는 감속 같은 효과를 출처별로 모아 최종 이동 속도를 계산 |
| 함정·기믹 (`Obstacle/`) | 감속·즉사·넉백·끌어당김·레이저 효과, 몬스터 기믹, 버튼·문, 움직이는 장애물 |
| `StageData`, `StageInitializer` | 에디터에서 줄 모양을 캡처해 ScriptableObject에 저장하고, 레벨 시작 시 그대로 복원 |
| `CanvasIngame` | 제한 시간, 장력 게이지, 남은 쓰레기, 클리어 조건(줄 풀림 + 쓰레기 0) 판정, 사망·재시작 |
| `LobbyGate`, `SceneLoader`, `UserDataManager` | 로비에서 스테이지 입장, 씬 전환, 진행 상황 저장 |

## 👤 조상열 담당 부분

> 이 저장소는 팀 원본 저장소 [pobadoba/rope](https://github.com/pobadoba/rope)를 포크한 것입니다.
> 포트폴리오: [chosangyeol.github.io](https://chosangyeol.github.io/bbib.html)

개발 파트에서 맵에 배치되는 함정과 기믹을 처음부터 끝까지 맡았고, 게임 스크립트의 약 52%를 작성했습니다.
핵심인 로프 시스템은 개발 4명이 함께 구현했고, 후반에는 기획 지원으로 함정·맵 배치를 같이 정했습니다.

| 영역 | 담당 내용 | 주요 파일 |
| --- | --- | --- |
| 함정 효과 | 플레이어를 끌어당기기·감속·넉백·즉사시키는 효과와 효과 적용 구조 | `PullEffect`, `SlowEffect`, `KnockbackEffect`, `KillEffect`, `Effector` |
| 몬스터 기믹 | 잠든 몬스터, 벽으로 돌진하는 몬스터 | `SleepingMonster`, `WallChargeMonster` |
| 맵 상호작용 | 버튼과 문, 움직이는 장애물 | `ButtonInteract`, `Door`, `ObstacleMove` |
| 점수 | 쓰레기 수집과 점수 집계 | `TrashManager` |
| 로비·진행 | 로비 게이트와 진행 UI, 씬 전환, 진행 상황 저장 | `LobbyGate`, `LobbyGateProgressUI`, `SceneLoader`, `UserDataManager` |
| 컷씬 | 인트로·엔딩 만화 컷씬 | `ComicCutsceneController` |
| 공동 작업 | 로프 시스템 구현, 함정·맵 배치 기획 | |

## 📁 구조

```
Assets/Scripts/
├─ Obstacle/       함정·몬스터·맵 상호작용·점수
├─ GameSystem/     로비 게이트, 씬 전환, 저장
├─ Player/         플레이어, 효과 적용
├─ Stage/          스테이지 데이터와 초기화
├─ UI/             컷씬, 진행 UI
└─ Editor/         스테이지 제작 에디터 창
Assets/Scenes/     Lobby, level_1 ~ level_8, Intro/EndingCutscene
```
