# 생성 장면 → 실제 게임 에셋 적용

2026-09-18. 이번에 만든 상황별 콘셉트에서 시각 스타일을 가져와 내장 ImageGen으로 텍스트 없는 레이어 10종을 별도로 생성했다. 전체 화면 스크린샷을 UI로 덮는 방식이 아니라, 그림과 실제 입력·상태 표시를 분리했다. 최종 프롬프트는 `asset-prompts.json`에 있다.

## 원본과 적용 위치

원본 콘셉트: `C:/Users/User/Documents/ChatGPT/전략 게임/scene-concepts-2026-09-18/`

프로젝트 에셋: `D:/ContinentGuardian2D/Assets/Resources/GuardianSceneArt/`

| PNG | 게임에서 사용하는 곳 |
| --- | --- |
| title_backdrop | 타이틀·결과 배경, 메뉴와 글자를 제거한 대륙 일러스트 |
| map_backdrop | 지도와 HUD 주변의 남색 지도 질감 |
| panel_navy | 상태창·모달·순위·명령 패널의 공통 프레임 |
| panel_parchment | 영지 정보·왕국 특성·연구·결과 카드 |
| button_navy | 실제 클릭 가능한 버튼의 공통 프레임 |
| resource_atlas | 목재·식량·석재·철·지식·영향력·명성 7종 |
| terrain_atlas | 숲·농지·산지·광산·유적·초원 6종, 3×2 분할 |
| unit_atlas | 민병대·궁병대·기사단 3종, 지도와 모집 명령 |
| building_atlas | 정착지·도시·요새 3종, 지도와 건설 명령 |
| shield_atlas | 청록·진홍·청람·황금 왕국 문장 4종 |

투명 PNG의 알파를 유지한다. 타일은 런타임에서 아틀라스를 분할하고 기존 정육각형 메시로 잘라 렌더링한다. 건물과 병력은 별도 SpriteRenderer이며 영토 표시·도로·선택/이동/공격 강조와 독립적이다. 프레임은 기존 9-slice 처리에 연결한다.

## 구현

- `GuardianSceneArt`: 에셋 로드와 아틀라스 분할·스프라이트 캐시.
- `GuardianSceneArtImporter`: 해상도·알파·읽기 가능·필터 설정 및 10종 검증 메뉴.
- `GuardianUISceneArt`: 타이틀, 6개 실제 왕국 특성, 실제 9개 기술과 연구 비용을 표시하는 UI.
- `GuardianArtCatalog`, `GuardianHexView`, `GuardianUI`, `GuardianUILayout`: 새 에셋 연결, 모집/건설 그림 확대, 지도 배경.
- `GuardianGameController.GetResearchCost`: 실제 연구 실행과 같은 특성·학술원 할인을 반영해 표시.
- `GuardianDeepSmokeTests`: 건물 표시 검사를 새 건물 스프라이트 기준으로 갱신.

기본 규칙은 기존 구현을 유지한다: 61타일, 3–4개 왕국, 자동 생산, 교역, 행동, 정산, 명성 20점. 콘셉트에 그려진 임의 수치나 기술 이름을 그대로 게임 규칙으로 사용하지 않는다. 일부 작은 기능/단계 아이콘과 상태 선은 기존 에셋·코드 그래픽을 계속 사용한다. 기존 에셋은 삭제하지 않았으며, 주요 수정 전 UI 파일은 Backup에 보관했다.

## 검증과 실행

- Unity 6000.3.15f1 스크립트 컴파일: 오류 없음.
- `guardian_validate`: 통과.
- `guardian_smoke_test`: 통과 (`smoke.log`).
- `GuardianSceneArtImporter.Validate`: 새 원본 10종과 가져오기 설정 통과.
- 에디터 실제 Game View에서 설정·플레이·연구·결과 화면을 캡처하여 확인.
- 1920×1080 및 1280×720 Game View 확인. Windows 빌드 성공, 독립 실행 시 오류 로그 없음. 숨김 창의 독립 실행 스크린샷에는 IMGUI가 포함되지 않아 시각 검증은 실제 에디터 Game View 캡처를 사용했다.
- QA 게임 데이터는 임시 저장 샌드박스만 사용.

실행 파일: `D:/ContinentGuardian2D/Build/ContinentGuardian.exe`

실제 게임 UI 캡처: `D:/ContinentGuardian2D/Screenshots/SceneArt/`의 `*-live.png`.
