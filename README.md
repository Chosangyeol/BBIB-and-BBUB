# 삡앤뿝 (BBIB and BBUB) · 우주 매듭 대청소

한 줄로 묶인 두 우주 청소 로봇을 둘이서 조작해, 장애물에 감긴 줄을 풀고 쓰레기를 모으는 2인 협동·경쟁 퍼즐 액션 게임입니다.

🏆 **2026 대전 inD 게임잼 우수상** · [관련 기사](https://www.gcn.kr/news/articleView.html?idxno=51712)

| 항목 | 내용 |
| --- | --- |
| 개발 기간 | 2026.08.07 ~ 08.09 (게임잼, 2박 3일) |
| 엔진 / 언어 | Unity 6 (6000.3.25f1, 2D URP) / C# |
| 장르 | 2D 탑뷰 · 로컬 2인 협동·경쟁 · 퍼즐 액션 (PC) |
| 개발 인원 | 6인 (기획 1, 개발 4, 아트 1) |

## 👤 조상열 담당 부분

> 팀 프로젝트 저장소를 개인 계정으로 가져온 것입니다.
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
