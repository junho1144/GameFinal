# VR Escape — 자동 생성 패키지

## 설치
1. 이 `VREscape` 폴더를 통째로 Unity 프로젝트의 `Assets` 폴더 안에 넣기
2. 컴파일이 끝날 때까지 대기 (Console에 빨간 에러가 없어야 함)

## 씬 자동 생성
1. Camera Rig + Controller Tracking 이 들어있는 씬(SampleScene)을 열고 Ctrl+S
2. 상단 메뉴 **VR Escape → 1. Create All Scenes From Current Scene**
3. Assets/Scenes 에 MainMenu / Game / Success / Fail 씬이 생기고 Build 목록에 자동 등록됨
4. Game 씬에서 ▶ Play (Link) 로 테스트

## 조작
- 총: 컨트롤러로 가리키고 GRIP (Distance Grab), GRIP 유지한 채 TRIGGER 로 사격
- GRIP 을 놓으면 총은 앞의 거치대로 돌아감
- 메뉴: 버튼을 가리키고 TRIGGER (Ray)

## 게임 흐름
Intro(10초) → 화재 + 외부 방화벽 닫힘 → 빨간 밸브 사격 → 불 꺼짐 + 물 차오름(150초 안에)
→ 초록 버튼 3개 사격 → 모든 방화벽 열림 + SCP-173 활성화 → 레일 출구 도착 = 성공

## 자주 바꿀 값 (Inspector)
- 레일 속도: Camera Rig 의 RailMover (speed / escapeSpeed)
- 화재 시작 시간: GameFlow 의 introDuration
- 물 제한 시간: Water 의 WaterRiser (riseDuration)
- 173 속도/판정: Statue_SCP173 의 SCP173Controller (moveSpeed / viewAngle)
- 총 조준 각도: Gun 의 GunController (heldLocalEuler)

## 외부 에셋으로 교체
- 석상/총 모델: 생성된 오브젝트 아래 모델을 넣고, 기존 프리미티브 자식들의 MeshRenderer만 끄기
  (콜라이더와 스크립트는 부모에 있으므로 그대로 동작)
- 불: Fire 오브젝트의 FireController.fires 배열에 에셋의 ParticleSystem 을 넣기
- 맵을 다시 만들면(2. Rebuild Current Scene) 직접 넣은 것도 지워지니 주의
