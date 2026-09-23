using System;
using System.Linq;
using UnityEngine;

namespace ContinentGuardian
{
    public sealed partial class GuardianUI
    {
        private SpriteRenderer sceneBackdropRenderer;
        private Sprite sceneBackdropSprite;

        private void DrawSceneTitleScreen()
        {
            DrawFrontendBackdrop();
            var title = new GUIStyle(titleStyle) { fontSize = 65, normal = { textColor = GuardianTheme.BrassHighlight } };
            GUI.Label(new Rect(68, 110, 650, 110), "대륙의 수호자", title);
            GUI.Label(new Rect(74, 234, 620, 52), "영토를 넓히고, 왕국의 명성을 쌓아라", smallStyle);
            DrawSolidRect(new Rect(74, 310, 510, 2), GuardianTheme.AgedBrass);
            if (GUI.Button(new Rect(74, 354, 520, 84), "새 게임", newGamePrimaryButtonStyle))
                frontendScreen = FrontendScreen.NewGame;
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && game.CanResume;
            if (GUI.Button(new Rect(74, 462, 520, 72), "이어하기", buttonStyle))
            {
                showPauseMenu = false;
                game.ResumeGame();
                ResetCamera();
            }
            GUI.enabled = enabled;
            if (GUI.Button(new Rect(74, 552, 250, 64), "불러오기", buttonStyle))
            {
                selectedSaveSlot = game.GetSaveSlots().Where(s => s != null && s.Exists && !s.IsCorrupt)
                    .Select(s => s.SlotIndex).DefaultIfEmpty(0).First();
                showLoadOverlay = true;
            }
            if (GUI.Button(new Rect(344, 552, 250, 64), "설정", buttonStyle))
            {
                showSettings = true;
                settingsScroll = Vector2.zero;
            }
            if (GUI.Button(new Rect(74, 636, 250, 64), "게임 방법", buttonStyle))
            {
                returnToPauseAfterHelp = false;
                SetHelpVisible(true);
            }
            if (GUI.Button(new Rect(344, 636, 250, 64), "종료", buttonStyle))
            {
                if (GuardianPlayerSettings.ConfirmDangerousActions)
                    OpenConfirmation(ConfirmDialog.QuitApplication, "게임을 종료하시겠습니까?");
                else Application.Quit();
            }
            GUI.Label(new Rect(74, 958, 640, 40), "3–4개 왕국 · 영토 개발 · 교역 · 정복", smallStyle);
            GUI.Label(new Rect(74, 1000, 640, 28), "명성 20점 · 라운드 제한 없음", mutedStyle);
        }

        private void DrawSceneNewGameScreen()
        {
            DrawSolidRect(new Rect(0, 0, ReferenceWidth, ReferenceHeight), GuardianTheme.BackgroundDeep);
            DrawArt(new Rect(0, 0, ReferenceWidth, ReferenceHeight), GuardianSceneArt.Texture("map_backdrop"), ScaleMode.StretchToFill, Color.white);
            GUI.Label(new Rect(70, 46, 1200, 80), "새 게임 · 왕국의 시작", titleStyle);
            GUI.Label(new Rect(74, 132, 1200, 36), "왕국의 특성과 대륙을 정하고 시작 영지를 선택하세요.", mutedStyle);
            Rect options = new Rect(60, 206, 364, 706);
            DrawParchmentPanel(options);
            GUI.Label(new Rect(86, 238, 290, 40), "왕국 수", parchmentHeaderStyle);
            for (int i = 0; i < 2; i++)
                if (GUI.Button(new Rect(84 + i * 156, 294, 144, 58), (i + 3) + "개",
                    menuPlayerCount == i + 3 ? primaryButtonStyle : buttonStyle)) menuPlayerCount = i + 3;
            GUI.Label(new Rect(86, 384, 280, 36), "왕국 이름", parchmentHeaderStyle);
            menuKingdomName = GUI.TextField(new Rect(84, 430, 312, 56), menuKingdomName ?? "", 18, buttonStyle);
            GUI.Label(new Rect(86, 522, 290, 34), "AI 난이도", parchmentHeaderStyle);
            string[] levels = { "개척자", "군주", "정복자" };
            for (int i = 0; i < 3; i++)
                if (GUI.Button(new Rect(84 + 106 * i, 570, 100, 52), levels[i],
                    menuAiDifficulty == i ? selectedCompactButtonStyle : compactButtonStyle)) menuAiDifficulty = i;
            GUI.Label(new Rect(86, 670, 290, 36), "지도 시드", parchmentHeaderStyle);
            if (GUI.Button(new Rect(84, 720, 146, 48), menuUseCustomSeed ? "직접 입력" : "무작위", compactButtonStyle))
                menuUseCustomSeed = !menuUseCustomSeed;
            if (GUI.Button(new Rect(242, 720, 154, 48), "새 시드", compactButtonStyle))
            {
                menuUseCustomSeed = true;
                menuMapSeed = UnityEngine.Random.Range(1, int.MaxValue).ToString();
            }
            bool previous = GUI.enabled;
            GUI.enabled = previous && menuUseCustomSeed;
            menuMapSeed = GUI.TextField(new Rect(84, 790, 312, 54), menuMapSeed ?? "", 11, buttonStyle);
            GUI.enabled = previous;

            string[] labels = { "상업", "광산", "농업", "군사", "학술", "요새" };
            string[] details = { "거래 성공 시 영향력 증가", "철·석재 생산 증가", "식량 생산 증가", "병력 모집 철 비용 감소", "연구 지식 비용 감소", "요새 방어 강화" };
            int[] icons = { 5, 3, 1, 3, 4, 2 };
            for (int i = 0; i < 6; i++)
            {
                Rect card = new Rect(454 + (i % 3) * 304, 206 + (i / 3) * 362, 284, 344);
                DrawParchmentPanel(card);
                if (GUI.Button(new Rect(card.x + 14, card.y + 14, card.width - 28, 54), labels[i],
                    menuKingdomTrait == i ? primaryButtonStyle : buttonStyle)) menuKingdomTrait = i;
                Rect art = new Rect(card.x + 60, card.y + 88, 164, 154);
                if (i == 3) DrawScenePiece(art, "unit_atlas", 2);
                else if (i == 5) DrawScenePiece(art, "building_atlas", 2);
                else DrawResourceIcon(art, icons[i]);
                DrawWrappedLabel(new Rect(card.x + 22, card.y + 254, card.width - 44, 60), details[i], parchmentCenteredStyle);
                if (menuKingdomTrait == i)
                    GUI.Label(new Rect(card.x + 22, card.y + 312, card.width - 44, 26), "선택됨", parchmentCenteredStyle);
            }
            Rect summary = new Rect(1388, 206, 472, 706);
            DrawMainPanel(summary, GuardianTheme.Surface, GuardianTheme.Gold);
            GUI.Label(new Rect(1422, 234, 390, 44), "참가 왕국", headingStyle);
            for (int i = 0; i < menuPlayerCount; i++)
            {
                float y = 306 + i * 100;
                DrawRosterShield(new Rect(1418, y, 62, 78), i);
                string name = i == 0 ? NormalizeKingdomName(menuKingdomName) : i == 1 ? "진홍 왕국" : i == 2 ? "청람 왕국" : "황금 왕국";
                GUI.Label(new Rect(1502, y + 5, 320, 32), name, bodyStyle);
                GUI.Label(new Rect(1502, y + 44, 300, 30), i == 0 ? "플레이어 · " + labels[menuKingdomTrait] : "AI · " + levels[menuAiDifficulty], mutedStyle);
            }
            GUI.Label(new Rect(1422, 746, 394, 116), "61개 자원 타일\n행동 3회 · 제한 시간 60초\n명성 20점 · 정산 후 승리", bodyStyle);
            if (GUI.Button(new Rect(60, 956, 264, 66), "뒤로", buttonStyle)) frontendScreen = FrontendScreen.Title;
            int seed = 1;
            bool validSeed = !menuUseCustomSeed || int.TryParse(menuMapSeed, out seed) && seed != 0;
            GUI.enabled = previous && validSeed;
            if (GUI.Button(new Rect(1388, 950, 472, 76), validSeed ? "영지 선택" : "지도 시드를 확인하세요", newGamePrimaryButtonStyle))
                RequestStartNewGame(new GuardianGameController.NewGameOptions
                {
                    PlayerCount = menuPlayerCount,
                    HumanDisplayName = NormalizeKingdomName(menuKingdomName) + " (플레이어)",
                    HumanTrait = (KingdomTrait)menuKingdomTrait,
                    AiDifficulty = GetMenuAiDifficulty(menuAiDifficulty),
                    UseCustomMapSeed = menuUseCustomSeed,
                    MapSeed = menuUseCustomSeed ? seed : 1,
                    AiTraits = Array.Empty<KingdomTrait>(),
                });
            GUI.enabled = previous;
        }

        private void DrawScenePiece(Rect rect, string atlas, int index)
        {
            Texture2D texture = GuardianSceneArt.Cell(atlas, 3, 1, index);
            DrawArt(rect, texture, ScaleMode.ScaleToFit, Color.white);
        }

        private void DrawSceneResearch()
        {
            bool previous = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0, 0, ReferenceWidth, ReferenceHeight), new Color(0, 0, 0, .74f));
            Rect window = new Rect(200, 112, 1520, 858);
            DrawDescriptionPanel(window, GuardianTheme.Surface, GuardianTheme.Gold);
            GUI.Label(new Rect(242, 142, 1260, 74), "기술 연구", titleStyle);
            GUI.Label(new Rect(244, 220, 1200, 36), "행동 단계 · 선행 기술을 완성해 다음 기술을 해금하세요.", mutedStyle);
            string[] branches = { "경제", "군사", "방어" };
            for (int b = 0; b < 3; b++)
            {
                TechnologyBranch branch = (TechnologyBranch)b;
                Rect column = new Rect(240 + b * 328, 286, 304, 562);
                DrawMainPanel(column, GuardianTheme.Surface, GuardianTheme.Gold);
                GUI.Label(new Rect(column.x + 22, column.y + 12, 260, 44), branches[b], headingStyle);
                var definitions = game.GetTechnologyOptions(branch);
                int currentTier = game.GetTechnologyTier(0, branch);
                for (int t = 0; t < 3; t++)
                {
                    var definition = definitions[t];
                    bool done = currentTier >= definition.Tier;
                    bool next = definition.Tier == currentTier + 1;
                    Rect node = new Rect(column.x + 18, column.y + 74 + 150 * t, 268, 128);
                    if (t > 0) DrawSolidRect(new Rect(node.center.x - 2, node.y - 22, 4, 22), done ? GuardianTheme.Teal : GuardianTheme.AgedBrass);
                    DrawParchmentPanel(node);
                    GUI.Label(new Rect(node.x + 24, node.y + 16, node.width - 48, 34), definition.DisplayName, parchmentValueStyle);
                    DrawWrappedLabel(new Rect(node.x + 24, node.y + 51, node.width - 48, 60), definition.Description, parchmentCompactStyle);
                    if (done) GUI.Label(new Rect(node.x + 214, node.y + 8, 38, 30), "✓", parchmentValueStyle);
                    bool enable = GUI.enabled;
                    GUI.enabled = enable && next;
                    if (next && GUI.Button(new Rect(column.x + 18, column.y + 524, 268, 32),
                            researchBranch == b ? "선택됨" : "계열 선택", compactButtonStyle)) researchBranch = b;
                    GUI.enabled = enable;
                }
            }
            TechnologyBranch selected = (TechnologyBranch)Mathf.Clamp(researchBranch, 0, 2);
            var technology = game.GetNextTechnology(0, selected);
            bool can = game.CanResearchTechnology(selected, out string reason);
            Rect detail = new Rect(1242, 286, 434, 562);
            DrawParchmentPanel(detail);
            GUI.Label(new Rect(1274, 322, 370, 58), technology?.DisplayName ?? "계열 연구 완료", parchmentHeaderStyle);
            DrawResourceIcon(new Rect(1382, 396, 148, 130), 4);
            DrawWrappedLabel(new Rect(1274, 554, 370, 110), technology?.Description ?? "모든 기술을 습득했습니다.", parchmentInfoStyle);
            GUI.Label(new Rect(1274, 676, 370, 124), "지식 " + game.GetResearchCost().Knowledge +
                " · 행동 1회 사용\n명성 +" + game.State.Config.TechnologyPrestige, parchmentInfoStyle);
            if (GUI.Button(new Rect(244, 882, 234, 54), "닫기", buttonStyle)) showResearchPicker = false;
            GUI.enabled = can;
            if (GUI.Button(new Rect(1242, 872, 434, 68), can ? "연구 확정" : reason, primaryButtonStyle))
                if (game.ResearchTechnology(selected)) { showResearchPicker = false; GuardianFeedback.Play(GuardianFeedbackCue.Confirm); }
            GUI.enabled = previous;
        }

        private void DrawSceneContextPreview(Rect rect)
        {
            if (game == null || !game.HasGame || game.SelectedTileIndex < 0) return;
            TileVisualData data = game.GetTileVisual(game.SelectedTileIndex);
            if (game.State.Phase == GamePhase.Action && actionDockCategory == 1)
            {
                for (int i = 0; i < 3; i++) DrawScenePiece(new Rect(rect.x + i * rect.width / 3, rect.y, rect.width / 3, rect.height), "unit_atlas", i);
            }
            else if (data.StructureType == StructureType.Settlement || data.StructureType == StructureType.City || data.StructureType == StructureType.Fortress)
                DrawScenePiece(rect, "building_atlas", GuardianSceneArt.BuildingIndex(data.StructureType));
            else DrawArt(rect, GuardianSceneArt.Terrain(data.ResourceType), ScaleMode.ScaleToFit, Color.white);
        }

        private void UpdateSceneBackdrop()
        {
            if (worldCamera == null) return;
            Texture2D texture = GuardianSceneArt.Texture("map_backdrop");
            if (texture == null) return;
            if (sceneBackdropRenderer == null)
            {
                var background = new GameObject("Scene Art - Map Backdrop");
                background.transform.SetParent(worldCamera.transform, false);
                background.transform.localPosition = new Vector3(0, 0, 20);
                sceneBackdropRenderer = background.AddComponent<SpriteRenderer>();
                sceneBackdropSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f), 100);
                sceneBackdropRenderer.sprite = sceneBackdropSprite;
                sceneBackdropRenderer.sortingOrder = -10000;
            }
            sceneBackdropRenderer.transform.localScale = new Vector3(
                worldCamera.orthographicSize * 2 * worldCamera.aspect / sceneBackdropSprite.bounds.size.x,
                worldCamera.orthographicSize * 2 / sceneBackdropSprite.bounds.size.y, 1);
        }

        private void DrawSceneSurrounding(Rect rect)
        {
            DrawSolidRect(rect, GuardianTheme.BackgroundDeep);
            Texture2D background = GuardianSceneArt.Texture("map_backdrop");
            if (background != null)
                GUI.DrawTextureWithTexCoords(rect, background,
                    new Rect(rect.x / GetActiveReferenceWidth(), 1 - rect.yMax / ReferenceHeight,
                        rect.width / GetActiveReferenceWidth(), rect.height / ReferenceHeight), true);
        }
    }
}
