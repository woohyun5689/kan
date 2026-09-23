# 대륙의 수호자 — 미제작 UI 이미지 세트 v1

## 상태

- 생성 방식: Codex 내장 ImageGen
- 생성일: 2026-08-31
- 용도: 검토용 원본 이미지. 아직 Unity `Assets` 폴더와 화면 프리팹에는 적용하지 않음.
- 공통 방향: 절제된 역사 전략 게임 UI, 짙은 아틀라스 네이비, 무광 노화 황동, 소량의 청록 파티나, 과도한 장식·보석·왕관·네온 제외.
- 모든 최종 PNG는 32비트 ARGB이며 바깥쪽 모서리 알파값 0을 확인함.

## 파일 목록과 적용 의도

| 파일 | 원본 크기 | 예정 용도 | 적용 참고 |
|---|---:|---|---|
| `ui_top_identity_plaque_v1.png` | 2012×781 | 왕국명·부제 영역 | 목표 표시 영역 264×64. 중앙 텍스트는 Unity에서 동적으로 배치하고 프레임은 9-slice 사용. |
| `ui_top_phase_timer_v1.png` | 2172×724 | 라운드·단계·행동 제한시간 영역 | 목표 표시 영역 438×64. 왼쪽 상태, 오른쪽 타이머로 사용. 적용 시 좌우 영역을 분리 슬라이스하는 편이 안전함. |
| `ui_panel_atlas_navy_9slice_v1.png` | 1536×1024 | 공용 네이비 정보 패널 | 로그, 순위, 명령창, 타이틀 메뉴 카드 등에 9-slice 사용. |
| `ui_top_resource_chip_v1.png` | 2031×774 | 자원 한 칸 | 목표 표시 영역 124×46. 왼쪽 아이콘, 가운데 이름, 오른쪽 수량을 동적 배치. |
| `ui_panel_parchment_9slice_v1.png` | 1536×1024 | 타일·병력·생산 상세 정보 | 어두운 한글 텍스트용 공용 양피지 9-slice 패널. |
| `ui_command_icons_atlas_v1.png` | 2172×724 | 행동 명령 아이콘 11종 | 도로, 정착지, 도시, 요새, 민병대, 궁병대, 기사단, 이동, 공격, 용병, 연구 순. 자동 투명영역 슬라이싱 권장. |
| `ui_phase_icons_atlas_v1.png` | 1918×820 | 게임 단계 아이콘 6종 | 시작 지역, 생산, 교역, 행동, 라운드 정산, 승리 순. 자동 투명영역 슬라이싱 권장. |
| `ui_panel_modal_navy_v1.png` | 1448×1086 | 도움말·일시정지·게임 결과 모달 | 세 화면에 공용으로 적용하는 절제형 네이비 9-slice 프레임. |
| `ui_panel_parchment_inset_v1.png` | 2172×724 | 타일 정보 내부의 소형 정보 카드 | 자원·방어 수치, 소유자·시설 행, 병력 요약에 9-slice 사용. |
| `ui_panel_navy_inset_v1.png` | 2172×724 | 소형 네이비 정보 행·하위 패널 | 순위 행, 로그 영역, 단계 상태, 명령 설명, 일시정지·결과 내부 카드에 9-slice 사용. |
| `ui_notice_banner_v1.png` | 2172×724 | 알림·대상 선택·공격 경고 배너 | 왼쪽 아이콘 영역과 오른쪽 동적 한글 영역으로 나눠 사용하고 상태별 색상 틴트 적용. |
| `ui_context_icons_atlas_v1.png` | 2172×724 | 컨텍스트·유틸리티 아이콘 12종 | 도움말, 메뉴, 축소, 지도 중앙, 확대, 이동, 타일 정보, 영토, 공격, 방어, 생산 봉쇄, 결과 순. 자동 투명영역 슬라이싱 권장. |

## 생성 프롬프트

### 1. 왕국 정체성 명패

```text
Use case: stylized-concept
Input images: Image 1 is the current top HUD layout and palette reference only. Image 2 is the approved navy-and-aged-brass material reference.
Asset type: production-ready empty empire identity plaque for a Unity historical 4X top HUD.
Primary request: create one original horizontal 4.125:1 plaque that replaces the flat “kingdom name” box at the far left of Image 1.
Composition/framing: one centered straight-on rectangular plaque filling the canvas, small 6 px chamfers, perfectly symmetrical, consistent thin border, empty uninterrupted text-safe center covering at least 82% of the width and 68% of the height, suitable for 9-slice scaling.
Style/medium: understated royal atlas / kingdom archive game UI; deep atlas navy dyed leather (#142D3C), subtle ink-dark lower shading (#0A1822), thin matte aged-brass border (#AA824A), one restrained brass highlight (#D2B06C), tiny patina shadow (#4B7C75), fine paper/leather grain.
Constraints: genuinely transparent alpha outside the plaque; no text, letters, numerals, crest, icon, emblem, logo, watermark, gem, crown, filigree, neon, glossy gold, fantasy ornament, dramatic lighting, or drop shadow beyond 3 px. Keep the center quiet and readable at 264×64 px.
```

### 2. 단계·타이머 패널

```text
Use case: stylized-concept
Input images: Image 1 is the current top HUD layout and palette reference only. Image 2 is the approved navy-and-aged-brass material reference.
Asset type: production-ready empty round/phase/action-timer status cluster for a Unity historical 4X top HUD.
Primary request: create one original horizontal 6.84:1 panel matching the current 438×64 status region in Image 1.
Composition/framing: one centered straight-on panel filling the canvas; left information safe zone 54% width, right timer safe zone 44% width, separated by a single subtle vertical aged-brass rule; right zone includes a very shallow empty timer track along its lower edge; no other compartments. Small chamfered corners and restrained 1–2 px borders.
Style/medium: understated royal atlas / kingdom archive game UI; deep ink and atlas navy, matte aged brass, small patina accent, fine leather/paper grain, readable practical UI.
Constraints: genuinely transparent alpha outside the panel; absolutely no text, symbols, numbers, icons, crest, logo, watermark, gem, crown, filigree, neon, glossy gold, fantasy ornament, or heavy shadow. Preserve large quiet areas for dynamic Korean text; readable at 438×64 px.
```

### 3. 공용 네이비 패널

```text
Use case: stylized-concept
Input images: Image 1 is the current historical 4X HUD palette reference. Image 2 is the approved navy-and-aged-brass button material reference.
Asset type: production-ready general-purpose Unity UI panel background for 9-slice scaling.
Primary request: create one original empty 4:3 navy panel frame for phase cards, ranking cards, logs, command docks, title menu cards, and toolbars.
Composition/framing: one centered straight-on rectangular panel filling most of the canvas, small chamfered corners, perfectly even border thickness on all four sides, large completely empty center, corner and edge details designed to remain clean under 9-slice stretching.
Style/medium: understated royal atlas / kingdom archive; deep atlas navy (#142D3C) center with extremely subtle grain, ink shadow (#0A1822), thin matte aged-brass outer rule (#AA824A), one subdued patina inner rule (#4B7C75), soft low-opacity bevel.
Constraints: genuinely transparent alpha outside the frame; no text, icons, emblems, logo, watermark, gems, crowns, filigree, neon cyan, glossy gold, rivet clutter, fantasy ornament, dramatic lighting, or large corner decorations. Practical restrained historical strategy UI.
```

### 4. 자원 칩

```text
Use case: stylized-concept
Input images: Image 1 is the current top HUD layout reference. Image 2 is the approved navy-and-aged-brass material reference. Image 3 is the approved restrained resource icon style reference.
Asset type: production-ready empty resource chip frame for a Unity historical 4X top HUD.
Primary request: create one original 2.696:1 resource chip background matching a runtime size of 124×46 px.
Composition/framing: straight-on horizontal chip filling the canvas; one empty 32% icon-safe zone at left, one quiet label-safe zone in the middle, one quiet number-safe zone at right; only two subtle internal vertical separators; compact 4 px chamfered corners; consistent thin edge suitable for 9-slice scaling.
Style/medium: royal atlas / kingdom archive; dark atlas navy, matte aged brass, tiny patina inner line, subtle leather grain. Keep the chip darker and lighter-weight than the main buttons.
Constraints: genuinely transparent alpha outside the chip; no text, numbers, icon, crest, logo, watermark, gem, crown, filigree, neon, glossy gold, fantasy ornament, heavy bevel, or drop shadow beyond 2 px. Must remain legible at 124×46 px.
```

### 5. 양피지 정보 패널

```text
Use case: stylized-concept
Input images: Image 1 is the approved full-screen historical 4X concept and shows the desired warm parchment information card. Image 2 is the current top HUD palette reference.
Asset type: production-ready empty parchment information panel for Unity 9-slice scaling.
Primary request: create one original empty 4:3 warm parchment panel used for selected-tile information, production/defense metrics, unit details, and tooltips.
Composition/framing: straight-on centered rectangular panel filling most of the canvas; small 5 px chamfered corners; thin dark-ink outer line; restrained aged-brass top edge; large uninterrupted text-safe center covering at least 84% width and 82% height; uniform corners and edges for 9-slice.
Style/medium: refined kingdom archive paper, warm ivory parchment #E8DFC8 with very subtle natural fibers and faint edge wear, dark ink #253239, muted aged brass #AA824A. Practical UI, not an antique prop.
Constraints: genuinely transparent alpha outside the panel; no text, map, seal, icon, emblem, logo, watermark, torn edges, wax, scroll curls, stains, heavy grunge, gems, crown, ornate filigree, or dramatic shadow. High contrast for dark Korean text.
```

### 6. 행동 명령 아이콘 11종

```text
Use case: stylized-concept
Input images: Image 1 is the approved historical 4X interface direction. Image 2 is the approved restrained resource-icon rendering style.
Asset type: production-ready horizontal Unity command icon atlas with eleven equal-width cells.
Primary request: create exactly eleven isolated action icons in this exact left-to-right order: 1 road construction, 2 settlement, 3 city upgrade, 4 fortress, 5 militia, 6 archer, 7 knight, 8 unit movement, 9 kingdom attack, 10 mercenary raid, 11 research.
Composition/framing: one continuous horizontal atlas, eleven invisible equal cells, one centered icon per cell, identical perceived size, generous transparent spacing, readable at 32×32 px, no overlap and no extra twelfth icon.
Icon concepts: stone road with small hammer; simple village houses; compact walled city; square battlement fortress; round-shield militia; bow and arrow; knight helmet; marching boot with short arrow; crossed swords; hooded mask with small dagger; open manuscript with compass star.
Style/medium: clean flat-painted historical strategy UI symbols, strong simple silhouette, thin dark-ink outline, 2–3 muted tones, matte aged-brass and parchment highlights with small patina accents, minimal detail.
Constraints: genuinely transparent alpha behind and between icons; no text, labels, cell lines, individual button frames, medallions, logos, watermark, gems, crown, neon, glossy gold, glow, heavy shadow, franchise symbols, or extra objects.
```

### 7. 게임 단계 아이콘 6종

```text
Use case: stylized-concept
Input images: Image 1 is the approved historical 4X interface direction. Image 2 is the approved restrained resource-icon rendering style.
Asset type: production-ready horizontal Unity game-phase icon atlas with six equal-width cells.
Primary request: create exactly six isolated phase icons in this exact left-to-right order: 1 starting territory setup, 2 resource production, 3 trade, 4 action commands, 5 round settlement, 6 victory.
Composition/framing: one continuous horizontal atlas with six invisible equal cells, one centered icon per cell, identical perceived size, generous transparent spacing, readable at 28×28 px, no overlap and no seventh icon.
Icon concepts: territory flag planted in a hex; grain basket with small upward mark; balanced trade scales with two small crates; command banner with hourglass; ledger with circular laurel tally; eight-point prestige star inside a simple laurel.
Style/medium: clean flat-painted historical strategy UI symbols, strong silhouette, thin dark-ink outline, 2–3 muted tones, matte aged-brass and parchment highlights, small patina accent, minimal detail.
Constraints: genuinely transparent alpha behind and between icons; no text, labels, cell lines, individual frames, medallions, logos, watermark, gems, crowns, neon, glossy gold, glow, heavy shadow, franchise symbols, or extra icons.
```

### 8. 절제형 모달 프레임

```text
Use case: stylized-concept
Input images: Image 1 is a style and material reference only for the established navy-and-aged-brass historical strategy UI.
Asset type: production-ready empty modal frame for Unity IMGUI 9-slice scaling.
Primary request: create one original restrained 4:3 modal frame for help, pause, and game-result windows.
Composition/framing: one centered straight-on rectangular frame filling most of the canvas; small symmetrical chamfered corners; uniform border thickness; large uninterrupted empty center covering at least 86% width and 84% height; the top, sides, and bottom must use the same thin practical border so it works at both portrait and landscape runtime sizes.
Style/medium: understated royal atlas / kingdom archive UI; deep atlas navy leather, ink-dark shadow, matte aged brass edge, one very subtle patina inner rule, fine restrained grain.
Constraints: genuine transparent alpha outside the complete frame; no text, letters, numbers, icon, crest, logo, watermark, gem, crown, filigree, neon, glossy gold, large ornaments, rivet clutter, header plaque, internal dividers, or dramatic shadow. Designed for 9-slice stretching without visible distortion.
```

### 9. 양피지 소형 인셋

```text
Use case: stylized-concept
Input images: Image 1 is a style and material reference only for the established warm parchment information panel.
Asset type: production-ready compact parchment inset card for Unity IMGUI 9-slice scaling.
Primary request: create one original empty 4:1 compact information card for resource metrics, defense metrics, owner/facility rows, and army summaries.
Composition/framing: one centered straight-on horizontal panel filling most of the canvas; tiny 3 px chamfered corners; very thin dark-ink outer rule and muted aged-brass inner rule; completely empty text-safe center covering at least 88% width and 72% height; perfectly uniform corners and edges.
Style/medium: refined kingdom archive paper, warm ivory parchment, subtle natural fibers, faint edge wear, dark ink and muted aged brass; practical readable game UI.
Constraints: genuine transparent alpha outside the card; no text, icon, seal, map, emblem, logo, watermark, torn edges, wax, scroll curls, stains, heavy grunge, gem, crown, filigree, or large shadow. Must remain clean at runtime sizes from 148×58 to 304×104.
```

### 10. 남색 소형 인셋

```text
Use case: stylized-concept
Input images: Image 1 is a style and material reference only for the established navy-and-aged-brass historical strategy UI.
Asset type: production-ready compact dark inset row for Unity IMGUI 9-slice scaling.
Primary request: create one original empty 5:1 navy inset panel for ranking rows, log viewports, phase status, command context, and pause/result subpanels.
Composition/framing: one centered straight-on horizontal panel filling most of the canvas; tiny chamfered corners; one thin muted aged-brass outer rule and a subtle patina inner rule; large quiet empty center; uniform border thickness with no internal divisions.
Style/medium: deep ink navy with restrained leather grain, matte aged brass, subdued patina; lower visual weight than the main modal frame.
Constraints: genuine transparent alpha outside the panel; no text, symbols, icon, crest, logo, watermark, gem, crown, filigree, neon, glossy gold, rivets, fantasy ornament, glow, or heavy shadow. Designed for 9-slice use at heights from 24 to 154 px.
```

### 11. 알림·대상 선택 배너

```text
Use case: stylized-concept
Input images: Image 1 is a style and material reference only for the established navy-and-aged-brass historical strategy UI.
Asset type: production-ready empty notification and target-selection banner for Unity IMGUI 9-slice scaling.
Primary request: create one original empty 9:1 horizontal banner used for toast messages, selected targets, attack warnings, and production blockade notices.
Composition/framing: one centered straight-on banner filling most of the canvas; compact chamfered ends; a small empty icon-safe zone at the left occupying about 9% width, divided from the large text-safe zone by one subtle vertical line; slim consistent outline; quiet center.
Style/medium: dark atlas navy, matte aged brass edge, restrained patina accent, fine leather grain; readable practical historical strategy UI.
Constraints: genuine transparent alpha outside the banner; no text, numbers, icon, emblem, crest, logo, watermark, gem, crown, filigree, neon, glossy gold, fantasy ornament, glow, or heavy shadow. Must support tinting for information, selected, danger, and blockade states and remain readable at 880×42 and 836×70.
```

### 12. 컨텍스트·유틸리티 아이콘 12종

```text
Use case: stylized-concept
Input images: Image 1 and Image 2 are style references only for silhouette, palette, outline, and rendering consistency.
Asset type: production-ready horizontal Unity context and utility icon atlas with exactly twelve isolated icons.
Primary request: create exactly twelve icons in this exact left-to-right order: 1 help scroll with a small compass star, 2 menu ledger with three tabs, 3 zoom-out magnifying glass, 4 recenter map crosshair, 5 zoom-in magnifying glass, 6 pan hand, 7 selected tile hex with information parchment, 8 territory owner flag, 9 attack crossed swords, 10 defense round shield, 11 production blockade shown as crossed withered grain, 12 game result eight-point prestige star inside a laurel.
Composition/framing: one continuous horizontal atlas with twelve invisible equal cells; one centered icon per cell; identical perceived size; generous transparent spacing; strong silhouette readable at 24–36 px; no overlap and no thirteenth icon.
Style/medium: clean flat-painted historical strategy game UI symbols, thin dark-ink outline, 2–3 muted tones, matte aged-brass and parchment highlights with small patina accents, restrained detail matching the reference atlases.
Constraints: genuine transparent alpha behind and between every icon; no text, labels, cell lines, individual button frames, medallions, logos, watermark, gems, crowns, neon, glossy gold, glow, heavy shadow, franchise symbols, or extra objects.
```

## 최종 투명 배경 추출 프롬프트

각 생성 이미지에 다음 공통 `background-extraction` 편집을 실행했다. 단계·타이머 및 양피지 패널은 체크무늬가 실제 픽셀로 남은 첫 결과를 폐기하고 아래 강화 프롬프트로 재추출했다.

```text
Use case: background-extraction
Edit target: the exact UI asset in Image 1.
Required output: remove only the pale gray-and-white checkerboard and isolate the UI artwork on a true transparent canvas. Every pixel outside the artwork must have alpha 0. Do not render, paint, imitate, or retain any checkerboard; checkerboard pixels mean failure.
Preserve exactly: the complete artwork, shape, scale, location, colors, texture, border, proportions, icon order where applicable, and sharp edges.
Do not redraw, restyle, crop, resize, shift, add, remove, label, or watermark anything. No halo and no white matte. Output PNG with genuine alpha transparency behind and around the artwork.
```

### 모달·알림 배너 강화 재추출 프롬프트

모달 프레임과 알림 배너에서 공통 추출만으로 배경이 완전히 제거되지 않은 결과에는 아래 프롬프트의 대괄호 부분을 대상에 맞춰 각각 사용했다.

```text
Use case: background-extraction
Image 1 is the exact edit target. Isolate only the [navy-and-brass modal panel / navy-and-brass notice banner] as a cutout on genuine transparency.
Hard requirement: set alpha to 0 for every pixel outside the outer brass [frame/banner]. The output background must be transparent, not white, gray, black, colored, or checkerboard. Do not draw a transparency grid.
Preserve the [full frame and navy center exactly / complete banner exactly including icon-safe zone and divider]: same shape, size, placement, texture, colors, corners, border, and sharp edges. Change only the outside background. Do not crop, move, resize, redraw, restyle, add, remove, label, or watermark. No halo or matte.
```

## Unity 적용 전 확인 사항

- 현재 파일은 검토용이라 `Design/GeneratedUI/Historical4X`에만 저장되어 있다.
- 승인 후 `Assets/Resources/GuardianArt/UI` 아래 새 버전명으로 복사한다.
- 패널은 Sprite Mode `Single`, Mesh Type `Full Rect`, Wrap Mode `Clamp`, 9-slice Border를 실제 축소 화면에서 조정한다.
- 아이콘 아틀라스는 Sprite Mode `Multiple`과 알파 기반 자동 슬라이싱을 사용한 뒤 28–32 px 실제 표시 크기에서 가독성을 확인한다.
- 텍스트와 숫자는 이미지에 굽지 않고 TextMeshPro로 유지한다.
