# 대륙의 수호자 - 2D 영토·전쟁 전략 게임

영토 개발·경제 성장·왕국 간 정복을 결합한 PC용 Unity 2D 전략 게임입니다. 현재 실행 가능한 빌드는 한 명의 사용자가 하나의 왕국을 조작하고 나머지 왕국은 성향별 AI가 진행하는 3~4왕국 로컬 모드입니다.

> 생산 → 교역 → 행동 → 정산을 반복하며, 라운드 정산 후 명성 20점 이상인 왕국 중 최고 명성 왕국이 승리합니다. 20점 이상 최고점이 같으면 공동 승리합니다. HUD의 라운드 번호는 지금까지 진행한 경과입니다.

## 실행 환경

- 프로젝트 경로: 복제한 저장소 루트 (`D:\ContinentGuardian2D`는 기존 작업 PC의 경로이며 필수 경로가 아닙니다.)
- 기준 에디터: Unity `6000.3.15f1`
- 템플릿: Universal 2D (URP 2D Renderer)
- 기본 해상도: 1920x1080, 창 모드
- 권장 최소 해상도: 1024x768 (4:3·16:9·울트라와이드 비율에 맞춰 지도와 HUD 자동 보정)
- 입력 처리: Input System Package + 기존 `OnMouse` 이벤트를 함께 쓰기 위한 `Both`

## 다른 컴퓨터에서 이어서 작업하기

1. Git과 Unity Hub를 설치하고, Hub에서 Unity **6000.3.15f1**을 설치합니다. Windows 빌드가 필요할 때는 해당 Build Support 모듈도 추가합니다.
2. 원하는 작업 폴더에서 아래 명령으로 저장소를 복제합니다. 비공개 저장소는 접근 권한이 있는 GitHub 계정으로 로그인해야 합니다.

   ```powershell
   git clone https://github.com/woohyun5689/kan.git ContinentGuardian2D
   cd ContinentGuardian2D
   ```

3. Unity Hub의 **Add project from disk**에서 복제된 `ContinentGuardian2D` 폴더를 선택합니다. 그 안의 `Assets` 폴더가 아니라 `Assets`, `Packages`, `ProjectSettings`가 함께 있는 루트 폴더를 선택하세요.
4. Unity **6000.3.15f1**로 엽니다. 최초에는 인터넷 연결이 필요하며 `Packages/manifest.json`과 `Packages/packages-lock.json`에 맞춰 패키지를 복구하고 `Library` 캐시를 새로 생성합니다.
5. `Assets/Scenes/Main.unity`를 열면 됩니다. 저장된 씬과 프로젝트 설정이 포함되어 있으므로 정상적인 복제 후에는 `Configure Project`를 다시 실행할 필요가 없습니다. Unity CLI는 선택 사항이며 에디터에서 프로젝트를 여는 데 필수는 아닙니다.

다른 PC로 옮기기 전에는 씬과 에셋을 저장하고 작업 내용을 커밋·푸시하세요. 옮긴 PC에서 로컬 변경사항을 먼저 정리한 뒤 `git pull --ff-only`로 최신 작업을 받습니다. 이 README의 CLI 예시에서 `D:\ContinentGuardian2D`는 실제 복제 경로로 바꾸면 됩니다.

저장소에는 소스, 기존 UI·타일 이미지, 이미지의 `.meta`, 씬, 패키지 버전, 프로젝트 설정, 디자인/컨셉 자료가 포함됩니다. Git LFS는 필요하지 않습니다. `Library`, `Temp`, `Logs`, `UserSettings`, IDE 자동 생성 파일과 실행 빌드는 제외됩니다. 개인 게임 저장 데이터와 에디터 창 배치는 Git으로 동기화하지 않습니다.

이번 Git 등록 작업에서는 테스트·플레이·빌드를 실행하지 않았습니다. 저장소 업로드 완료가 게임 동작 검증을 의미하지는 않습니다.

## Unity에서 열고 플레이하기

1. Unity Hub에서 **Add project from disk**를 누르고 복제한 프로젝트 루트를 선택합니다.
2. Unity `6000.3.15f1`로 열고 최초 임포트와 스크립트 컴파일을 기다립니다.
3. Main 씬이나 필수 구성이 없는 경우에만 `Tools > Continent Guardian > 1. Configure Project`를 실행합니다. 이 메뉴는 `Assets/Scenes/Main.unity`에 정사 투영 카메라와 `GuardianBootstrap`을 추가하고, 해상도·입력·빌드 설정을 맞춥니다. 기존 Main 신이 있으면 오브젝트를 유지한 채 필수 구성을 보완합니다.
4. `Assets/Scenes/Main.unity`를 열고 에디터 상단의 **Play**를 누릅니다.
5. 새 게임 화면에서 3개 또는 4개 왕국, 왕국 이름·특성, AI 난이도와 지도 시드를 선택하고 시작합니다.
6. 금색 테두리 외곽 후보의 예상 생산·방어·확장성을 비교해 시작 영토를 확정합니다. AI 왕국은 남은 외곽 후보에 자동 배치되며, 새 게임마다 61개 타일의 지형과 자원이 서로 독립적으로 섞입니다.

로컬에서 Windows 빌드를 생성한 경우 `Build/ContinentGuardian.exe`로 실행할 수 있습니다. 실행 파일은 저장소에 포함되어 있지 않습니다.

`Configure Project`는 에셋과 신 설정을 저장하므로, 현재 신에 저장하지 않은 변경이 있으면 먼저 저장 여부를 묻습니다.

## Unity CLI

공식 Unity CLI 베타 `1.0.0-beta.5`와 실행 중인 에디터를 제어하는 `com.unity.pipeline` `0.5.0-exp.1` 패키지가 적용되어 있습니다. PowerShell에서 다음과 같이 사용합니다.

```powershell
unity --version
unity doctor
unity open "D:\ContinentGuardian2D"
unity pipeline list

# 열려 있는 ContinentGuardian2D 에디터 제어
unity command --project-path "D:\ContinentGuardian2D" guardian_status
unity command --project-path "D:\ContinentGuardian2D" guardian_validate
unity command --project-path "D:\ContinentGuardian2D" guardian_smoke_test
unity command --project-path "D:\ContinentGuardian2D" editor_play
# 기본값은 --temporary true이며 OS Temp 아래의 고유 저장 샌드박스를 사용함
unity command --project-path "D:\ContinentGuardian2D" guardian_start_game --player-count 3
unity command --project-path "D:\ContinentGuardian2D" guardian_confirm_start --tile-index 37
# 임시 게임에서만 도시 혼합 병력·적 요새·봉쇄·공격 대상 UI QA 상태 구성
unity command --project-path "D:\ContinentGuardian2D" guardian_prepare_ui_qa --pending-attack true
unity command --project-path "D:\ContinentGuardian2D" guardian_next_phase
unity command --project-path "D:\ContinentGuardian2D" guardian_select_tile --tile-index 5
unity command --project-path "D:\ContinentGuardian2D" guardian_execute_command --command RecruitMilitia
# 실행 중 게임을 메뉴로 종료하고 임시 main/.bak/.tmp 저장을 삭제한 뒤 기본 경로를 복원
unity command --project-path "D:\ContinentGuardian2D" guardian_stop_game
unity command --project-path "D:\ContinentGuardian2D" editor_stop

# 실제 사용자 영구 저장을 명시적으로 사용할 때만 두 옵션을 함께 지정
unity command --project-path "D:\ContinentGuardian2D" guardian_start_game --player-count 3 --temporary false --confirm-persistent true

# 실제 빌드는 confirm이 필요하며 즉시 큐 상태를 반환함
unity command --project-path "D:\ContinentGuardian2D" guardian_build_windows --confirm true
unity command --project-path "D:\ContinentGuardian2D" guardian_build_status
```

`guardian_start_game`은 기본적으로 `--temporary true`로 실행되어 OS Temp 아래에 매번 고유한 저장 샌드박스를 만들며 사용자 영구 저장을 읽거나 덮어쓰지 않습니다. 자동화가 끝나면 `guardian_stop_game`을 호출해 실행 중 게임을 메뉴로 종료하고 해당 샌드박스의 `main`·`.bak`·`.tmp` 파일을 정리한 뒤 기본 저장 경로를 복원하세요. 실제 사용자 영구 저장을 사용하려면 `--temporary false --confirm-persistent true`를 반드시 함께 지정해야 하며, 둘 중 하나라도 빠지면 영구 저장 경로 사용을 거부합니다.

`guardian_start_game` 결과의 `StartingCandidateIndices`에는 지도 중심에서 거리 4인 외곽 자원 타일 24개 후보가 들어 있습니다. 이 중 하나를 `guardian_confirm_start`에 전달합니다. `guardian_prepare_ui_qa`는 임시 저장 샌드박스에서만 동작하며 사용자 저장을 사용하는 게임에서는 거부됩니다. `unity command`는 Pipeline 서버가 활성화된 실행 중 에디터에 연결합니다. `guardian_build_windows`는 CLI 연결 제한에 걸리지 않도록 빌드를 큐에 넣은 뒤 바로 반환하므로, `guardian_build_status`를 반복 실행해 `completed`와 `Success: true`를 확인하세요. 사용 가능한 명령 전체는 `unity command --project-path "D:\ContinentGuardian2D"`로 확인할 수 있습니다. CLI와 Pipeline은 현재 베타/실험 단계이므로 팀 환경에서는 버전을 고정해 사용하세요.

## 조작법

- 초기 배치: 지도 중심에서 가장 먼 금색 테두리 외곽 자원 타일 후보 선택 후 왼쪽 `선택 지역에서 시작`으로 확정
- 육각 타일 좌클릭: 대상 타일 선택 및 오른쪽 `타일 정보`에서 좌표·자원·시설·병력·공방·가능 행동 확인
- 왼쪽 행동 버튼: 도로·정착지·도시·요새 건설, 민병대·궁병대·기사단 모집, 병력 이동, 왕국 공격, 용병 고용·약탈
- 교역 단계의 왼쪽 패널: 중립 시장 고정 비율 교환 또는 AI 왕국에 1:1 거래 제안
- 행동 단계: 상단과 하단의 60초 제한시간 안에 행동하며, 10초 이하에서는 타이머가 경고색으로 바뀜
- 행동 단계의 연구 패널: 경제·군사·방어 중 한 계열을 선택해 다음 기술 연구
- 하단 `다음 단계`: 현재 단계를 정산하고 생산 → 교역 → 행동 → 라운드 정산 흐름 진행
- 마우스 휠: 지도 확대/축소
- 마우스 왼쪽 또는 중간 버튼 드래그: 지도 이동 (짧은 왼쪽 클릭은 타일 선택). AI 행동은 카메라를 자동으로 이동시키지 않습니다.
- `Home`: 지도 카메라 위치 초기화
- `Esc`: 일시정지/이전 창 닫기
- 지도 렌즈·미니맵: 지형, 자원, 영토, 군사, 생산 정보를 전환하고 전체 지도를 맞춤
- 터치: 탭으로 타일·버튼 선택, 드래그로 지도 이동
- 게임패드: 왼쪽 스틱/D-pad로 가상 커서 이동, South 버튼으로 선택, East 버튼으로 취소, Start로 일시정지

행동 제한시간은 도움말이 열려 있거나 게임 창이 포커스를 잃은 동안 일시정지됩니다. 도움말을 닫고 게임 창으로 돌아오면 남은 시간부터 다시 진행됩니다.

HUD 상단 자원 바는 현재 명성을 `명성 X/20`으로 표시합니다. 현재 명성은 지금 소유한 정착지·도시·요새와 도로 이정표에 기술·개인 목표 같은 영구 점수를 합산하므로, 정복으로 시설을 빼앗기면 시설 명성도 함께 이전됩니다. 각 라운드 정산이 끝난 뒤 명성 20점 이상인 왕국들을 확인하고, 그중 최고 명성 왕국이 승리합니다. 최고점이 같은 왕국이 둘 이상이면 공동 승리하며, 모두 20점 미만이면 다음 라운드로 진행합니다. 게임이 끝나면 결과 모달에서 최종 결과를 확인하고 같은 인원으로 새 게임을 시작하거나 메인 메뉴로 돌아갈 수 있습니다.

보드는 기존 자원별 타일 그림인 **숲=목재·평야=식량·산악=석재·광산=철·유적=지식**을 그대로 사용합니다. 평원·숲·구릉·습지·해안 지형 규칙은 자원 그림과 독립적으로 유지되며, 지도 렌즈와 타일 정보의 지형 탭에서 이동비와 방어 효과를 확인합니다. 안쪽의 굵은 플레이어색 링은 영토 소유자, 황금색 연결선은 도로, 집·건물군·성벽 실루엣은 정착지·도시·요새입니다. 병력은 병종별 말과 수량으로 따로 표시되고, 보라색 X는 생산 봉쇄를 뜻합니다.

병력 이동은 `내 병력이 있는 타일 선택 → 병종별 이동 수량 지정 → 강조된 목적지 선택` 순서입니다. 지형별 이동비가 다르며 연속된 아군 도로는 이동 범위를 늘립니다. 일반 이동은 상대 병력이 없는 중립 또는 내 영토로만 가능하고 적 영토나 적 병력이 있는 타일에는 왕국 공격을 사용합니다. 이동 한 번은 행동 1회를 사용하며, 취소는 행동을 소비하지 않습니다.

병력 모집은 선택한 내 건물의 종류에 따라 제한됩니다. 민병대와 궁병대는 내가 소유한 정착지 또는 도시에서만 모집할 수 있고, 기사단은 내가 소유한 도시에서만 모집할 수 있으며 영향력 3 이상이 필요합니다. 요새에서는 어떤 병력도 모집할 수 없습니다. 민병대 비용은 `식량 2·철 1`, 궁병대 비용은 `목재 1·식량 2·철 1`, 기사단 비용은 `식량 2·철 3·지식 1`이고, 모집마다 행동 1회를 사용합니다. 군사 왕국은 모든 병력 모집의 철 비용이 1 감소합니다. 선택 타일 상세와 비활성 모집 버튼의 짧은 사유로 장소·영향력·자원 조건을 확인할 수 있습니다.

왕국 공격은 `내 병력 타일 선택 → 왕국 공격 → 병종별 참가 수량 지정 → 대상 선택 → 전투 예상 확인 → 확정` 순서이며 행동 2회를 사용합니다. 민병대는 근접, 궁병대는 기본 사거리 2의 원거리 지원, 기사단은 기동 공격을 담당합니다. 원거리 궁병은 공격력에는 참여하지만 홀로 영토를 점령하지 못합니다. 공격력이 `방어 병력 + 시설 + 지형 방어`보다 커야 공격자가 이기고 동률은 방어자가 이깁니다. 점령하면 정착지·도시·요새의 명성이 공격자에게 이전되며, 선택하지 않은 병력과 생존 수비 병력은 원래 타일에 남습니다. 현재 병력 유지비는 없습니다.

용병 약탈은 행동 단계에 철 3과 행동 1회를 사용합니다. 내 영토·병력으로부터 3칸 안의 적 타일만 대상으로 하며, 상대 자원 1개를 무작위로 빼앗고 다음 2회 생산을 봉쇄합니다. 요새 또는 방어력 4 이상의 주둔군은 약탈을 차단하므로 대상 강조에서 제외됩니다. 봉쇄는 합산되지 않고 다시 2회로 갱신됩니다.

행동이 불가능한 경우 타일 선택, 현재 단계, 남은 행동 횟수, 소유권/연결 조건, 보유 자원을 순서대로 확인하세요. 실행 가능한 행동은 UI 상태와 타일 표시로 구분됩니다.

## 구현된 범위

- 61칸 정육각 지도, 자원과 독립된 평원·숲·구릉·습지·해안 지형, 시드 재현과 레거시 지도 변환
- 최외곽 24개 시작 후보 비교와 3~4개 왕국의 분산 배치
- 소유한 도로·정착지·요새 1, 도시 2의 매 라운드 자동 생산과 지도 위 `+자원` 피드백
- 특성·난이도가 다른 AI 2~3개, 왕국별 거래, AI 행동 토스트
- 도로·정착지·도시·요새, 시장·병영·학술원 도시 전문화
- 경제·군사·방어 3계열 9개 기술과 생산·교역·이동·전투·방어 효과
- 병종별 이동/공격 수량 선택, 지형·도로 경로, 궁병 원거리 지원, 전투 예상·확인·결과, 명성 이전 정복
- 거리·요새·주둔군으로 대응 가능한 용병 약탈과 2회 생산 봉쇄
- 지도 렌즈 6종, 미니맵, 전체 지도 맞춤, 타일 정보 3탭, 단계형 도움말
- 자동 저장 1개, 수동 저장 3개, 이전 자동 저장 복구, 새 게임 덮어쓰기 확인, 저장 메타데이터·성공/실패 알림
- UI 배율, 해상도·전체화면, VSync·FPS, 음량, 색각 모드, 모션 감소, 위험 행동 확인 설정
- 1024x768 compact 재배치, 터치 입력과 게임패드 가상 커서
- 내장 Noto Sans KR 글꼴, 기본 배경 음악·생산/전투/승패 효과음과 화면 피드백
- 결과 명성·영토·경제·군사 통계 막대, 최종 지도 전환과 20점 이상 최고 명성 승리
- 현재 보드 기반 명성 재계산, 손상 저장 `.bak` 복구, 실제 이동 경로 비용 표시
- 혼합 병력의 병종별 지도 아이콘과 미니맵 즉시 갱신

## 데이터 및 규칙 가정

이 버전은 원문의 점수·비용 수치가 밸런스 테스트 중 조정될 예시값이라는 전제로 제작된 규칙 검증용 프로토타입입니다. 자원 생산, 건설 비용, 병력 이동력과 명성 수치는 런타임 구조와 분리된 정의 데이터에 모아 반복 조정하기 쉽게 구성합니다.

현재 해석은 다음과 같습니다.

- 기본은 왕국 3개(최대 4개)와 시드 기반 61칸 랜덤 맵이며, 라운드 번호는 진행 경과로 누적됩니다. 정산 후 명성 20점 승리 조건을 충족하기 전까지 다음 라운드가 이어집니다.
- 플레이어 간 동시 교역 단계는 아직 네트워크 흐름으로 구현하지 않고 중립 시장으로 대체합니다.
- 병력별 이동력과 공격 사거리는 분리되어 있으며 지형 비용과 연속 도로 보너스를 적용합니다. 정착지·도시·요새는 전투 방어 보너스를 제공하지만, 모집 장소는 민병대·궁병대의 정착지/도시와 기사단의 도시로 제한되며 요새에서는 모집할 수 없습니다.
- 연구는 각 계열의 선행 기술을 순서대로 해금하며, 도시 전문화와 결합됩니다.
- 정육각 메시·선택 외곽선·UI는 런타임에서 생성하고, `Assets/Resources/GuardianArt`의 지형·체스말 이미지를 그 메시와 병력 표시에 결합합니다.

## 검증과 Windows 빌드

Unity 메뉴에서 다음을 실행합니다.

- `Tools > Continent Guardian > 2. Validate Prototype`: 컴파일 상태, 2D URP 에셋, `GuardianBootstrap`, Main 신 구성, 1920x1080/입력/빌드 설정 검증
- `Tools > Continent Guardian > 3. Build Windows`: `D:\ContinentGuardian2D\Build\ContinentGuardian.exe` 생성
- `Tools > Continent Guardian > 4. Run Runtime Smoke Test`: 61칸 맵, 5·6·7·8·9·8·7·6·5 행 구성, 정육각형의 동일 반지름·변 길이·이웃 간격, 지형·병력 이미지 로딩, 3·4인 초기 배치·간격·이어하기, 후보 부족의 원자적 실패, 생산→교역→행동→정산 전환, 행동 제한시간·일시정지, 잘못된 행동·이동·공격·취소, 건물별 병력 모집·기사 영향력·군사 철 할인, 소유 자원 타일 자동 생산, 거래·도로 보상, 왕국 전투·피해·영토 점령, 용병 약탈·생산 봉쇄, 명성 20점 승리·동률 공동 승리와 저장·백업 복구를 자동 검증

Windows Standalone 타겟을 지원하지 않는 Unity 설치에서는 Unity Hub의 해당 Windows Build Support 모듈을 추가해야 합니다. 현재 빌드는 프로젝트의 기본 스크립팅 백엔드를 사용합니다.

배치 모드나 CI에서는 다음 public 메서드를 `-executeMethod`로 호출할 수 있습니다. 검증 또는 빌드 실패 시 종료 코드 1을 반환합니다.

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.15f1\Editor\Unity.exe"

& $unity -batchmode -quit -projectPath "D:\ContinentGuardian2D" `
  -executeMethod ContinentGuardian.Editor.GuardianProjectSetup.Configure `
  -logFile "D:\ContinentGuardian2D\Logs\configure.log"

& $unity -batchmode -quit -projectPath "D:\ContinentGuardian2D" `
  -executeMethod ContinentGuardian.Editor.GuardianProjectSetup.ValidatePrototype `
  -logFile "D:\ContinentGuardian2D\Logs\validate.log"

& $unity -batchmode -quit -projectPath "D:\ContinentGuardian2D" `
  -executeMethod ContinentGuardian.Editor.GuardianProjectSetup.BuildWindows `
  -logFile "D:\ContinentGuardian2D\Logs\build.log"
```

## 온라인 전환에 필요한 외부 설정

현재 Unity Cloud Project ID가 연결되지 않았고 Netcode/Transport/Lobby/Relay 패키지도 설치하지 않은 상태라 실행 빌드는 로컬 1인+AI 모드입니다. 온라인 3~4인 전환에는 먼저 사용할 Unity 조직·Cloud 프로젝트와 서버 권위/호스트 이전 정책을 정해야 합니다.

- 방 생성/초대 코드, 3~4인 로비, 준비 상태와 왕국 특성 선택
- 서버 권위적 게임 상태, 행동 동기화, 동시 교역 제한 시간
- 직접 거래, 역제안, 공개 거래소, 채팅, 감정 표현, 지도 핑
- 재접속, 탈주 플레이어 AI 대행, 비정상 거래와 순위 조작 방지
- 비공개 개인 목표, 채팅·지도 핑, 관전자와 신고/운영 도구
- 실제 아트·음악 추가 제작, 밸런스와 장시간 네트워크 부하 테스트

온라인 전환 전에는 현재의 로컬 규칙 계층을 결정론적으로 유지하고, 입력 명령과 표시 UI를 네트워크 상태와 분리하는 작업이 필요합니다.
