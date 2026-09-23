using UnityEngine;

namespace ContinentGuardian
{
    public sealed partial class GuardianUI
    {
        private int sidebarReportTab;
        private GUIStyle selectedTileLayoutStyle;
        private Rect lastBoardViewport;

        private bool HasLayoutOverlay => showHelp || showPauseMenu || showSettings ||
            showLoadOverlay || showResearchPicker || showAttackConfirmation || showAttackResult ||
            confirmDialog != ConfirmDialog.None ||
            (game != null && game.HasGame && game.IsGameOver && !showFinalMap);

        private Rect ActiveBoardRect => IsCompactGameplayLayout
            ? new Rect(384f, 156f, 1040f, 664f)
            : BoardReferenceRect;

        private void DrawGameplaySurroundings()
        {
            Rect board = ActiveBoardRect;
            float width = GetActiveReferenceWidth();
            DrawSolidRect(new Rect(0f, 0f, width, board.yMin), GuardianTheme.BackgroundDeep);
            DrawSolidRect(new Rect(0f, board.yMin, board.xMin, board.height),
                GuardianTheme.BackgroundDeep);
            DrawSolidRect(new Rect(board.xMax, board.yMin, width - board.xMax, board.height),
                GuardianTheme.BackgroundDeep);
            DrawSolidRect(new Rect(0f, board.yMax, width, ReferenceHeight - board.yMax),
                GuardianTheme.BackgroundDeep);
        }

        private void DrawSidebarTabs(Rect rect)
        {
            string[] labels = { "진행", "타일", "왕국 · 기록" };
            float width = (rect.width - 16f) / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                GUIStyle style = compactPanelTab == i
                    ? selectedCompactButtonStyle : compactButtonStyle;
                if (GUI.Button(new Rect(rect.x + i * (width + 8f), rect.y, width, rect.height),
                        labels[i], style))
                    compactPanelTab = i;
            }
        }

        private void DrawTurnPanel(Rect panel)
        {
            DrawMainPanel(panel, GuardianTheme.BackgroundDeep, GuardianTheme.Gold);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 12f, panel.width - 36f, 30f),
                "턴 진행", sectionStyle);
            PlayerState player = game.State.Players[0];
            bool setup = game.State.Phase == GamePhase.Setup;
            bool unspent = game.State.Phase == GamePhase.Action && player.ActionsRemaining > 0;
            DrawFittedLabel(new Rect(panel.x + 18f, panel.y + 48f, panel.width - 36f, 28f),
                setup ? "시작 영지를 먼저 선택하세요" : unspent
                    ? "사용 가능한 행동 " + player.ActionsRemaining + "회" : "이번 단계 완료",
                tileCompactStyle);
            string label = setup ? "초기 영지 확정 필요" : unspent ? "턴 종료" : game.NextPhaseLabel;
            if (DrawReadableDockButton(new Rect(panel.x + 16f, panel.y + 88f,
                    panel.width - 32f, 88f), label,
                    !setup && game.CanAdvancePhase, primaryButtonStyle))
            {
                if (unspent && GuardianPlayerSettings.ConfirmDangerousActions)
                    OpenConfirmation(ConfirmDialog.EndPhase,
                        "사용하지 않은 행동 " + player.ActionsRemaining +
                        "회가 사라집니다. 다음 단계로 진행하시겠습니까?");
                else
                    game.NextPhase();
            }
            DrawFittedLabel(new Rect(panel.x + 18f, panel.yMax - 40f, panel.width - 36f, 26f),
                setup ? "하단 개척지 선택에서 확정" : "단계 전환 시 자동 저장", tileCompactStyle);
        }

        private Bounds GetBoardContentBounds()
        {
            if (tileViews.Count == 0)
                return new Bounds(Vector3.zero, new Vector3(12f, 12f, 0f));
            Bounds bounds = new Bounds(tileViews[0].transform.position, Vector3.zero);
            for (int i = 1; i < tileViews.Count; i++)
                bounds.Encapsulate(tileViews[i].transform.position);
            // Include full hex corners and a breathing margin on every side.
            bounds.Expand(new Vector3(1.9f, 1.9f, 0f));
            return bounds;
        }

        private void DrawResponsiveMapToolbar(Rect toolbar)
        {
            DrawInnerNavyPanel(toolbar, GuardianTheme.Surface, GuardianTheme.TealMuted);
            float y = toolbar.y + 7f;
            float height = toolbar.height - 14f;
            float x = toolbar.x + 12f;
            if (GUI.Button(new Rect(x, y, 44f, height), "−", compactButtonStyle))
                AdjustCameraZoom(0.7f);
            if (GUI.Button(new Rect(x + 52f, y, 88f, height), "전체", compactButtonStyle))
                ResetCamera();
            if (GUI.Button(new Rect(x + 148f, y, 44f, height), "+", compactButtonStyle))
                AdjustCameraZoom(-0.7f);

            x += 208f;
            string[] labels = { "기본", "지형", "자원", "영토", "군사", "생산" };
            float statusWidth = IsCompactGameplayLayout ? 216f : 230f;
            float lensWidth = (toolbar.xMax - 12f - statusWidth - x - 5f * 8f) / 6f;
            for (int i = 0; i < labels.Length; i++)
            {
                GUIStyle style = mapLens == i ? selectedCompactButtonStyle : compactButtonStyle;
                if (GUI.Button(new Rect(x + i * (lensWidth + 8f), y, lensWidth, height),
                        labels[i], style))
                {
                    mapLens = i;
                    if (i == (int)MapLens.Production)
                        GuardianPlayerSettings.ShowYieldOverlay = true;
                    RefreshBoard();
                }
            }
            Rect status = new Rect(toolbar.xMax - statusWidth, y, statusWidth - 16f, height);
            if (game.State.Phase == GamePhase.Action && IsCompactGameplayLayout)
                DrawActionTimer(status, true);
            else
                DrawFittedLabel(status, "휠 확대 · 중간 버튼 이동", tileCompactStyle);
        }

        private void DrawSelectedTilePanel(Rect panel)
        {
            if (selectedTilePanelTexture != null)
            {
                if (selectedTileLayoutStyle == null ||
                    selectedTileLayoutStyle.normal.background != selectedTilePanelTexture)
                {
                    selectedTileLayoutStyle = new GUIStyle
                    {
                        normal = { background = selectedTilePanelTexture },
                        border = new RectOffset(28, 28, 70, 32),
                        padding = new RectOffset(),
                    };
                }
                GUI.Box(panel, GUIContent.none, selectedTileLayoutStyle);
            }
            else
            {
                DrawMainPanel(panel, GuardianTheme.Surface, GuardianTheme.GoldDark);
            }
            DrawFittedLabel(new Rect(panel.x + 24f, panel.y + 10f, panel.width - 48f, 38f),
                "선택 타일", headingStyle);
            DrawTileInformationCard(new Rect(panel.x + 16f, panel.y + 58f,
                panel.width - 32f, panel.height - 76f));
        }

        private void DrawSidebarReport(Rect panel)
        {
            DrawMainPanel(panel, GuardianTheme.BackgroundDeep, GuardianTheme.GoldDark);
            float tabWidth = (panel.width - 40f) * 0.5f;
            if (GUI.Button(new Rect(panel.x + 16f, panel.y + 12f, tabWidth, 36f),
                    "왕국 순위", sidebarReportTab == 0
                        ? selectedCompactButtonStyle : compactButtonStyle))
                sidebarReportTab = 0;
            if (GUI.Button(new Rect(panel.x + 24f + tabWidth, panel.y + 12f, tabWidth, 36f),
                    "최근 기록", sidebarReportTab == 1
                        ? selectedCompactButtonStyle : compactButtonStyle))
                sidebarReportTab = 1;
            Rect content = new Rect(panel.x + 16f, panel.y + 56f,
                panel.width - 32f, panel.height - 68f);
            if (sidebarReportTab == 0)
            {
                float rowHeight = Mathf.Min(46f, (content.height - 12f) / 4f);
                for (int i = 0; i < Mathf.Min(4, currentRankings.Count); i++)
                    DrawRankingRow(new Rect(content.x, content.y + i * (rowHeight + 4f),
                        content.width, rowHeight), currentRankings[i]);
                return;
            }

            float textWidth = content.width - 24f;
            float height = 4f;
            for (int i = 0; i < game.Logs.Count; i++)
                height += GetLogEntryHeight(game.Logs[i], textWidth) + 10f;
            logScroll = GUI.BeginScrollView(content, logScroll,
                new Rect(0f, 0f, textWidth, Mathf.Max(content.height, height)));
            float y = 0f;
            for (int i = 0; i < game.Logs.Count; i++)
            {
                float entryHeight = GetLogEntryHeight(game.Logs[i], textWidth);
                GUI.Label(new Rect(0f, y, textWidth, entryHeight), "• " + game.Logs[i], smallStyle);
                y += entryHeight + 10f;
            }
            GUI.EndScrollView();
        }

        private static void DrawFittedLabel(Rect rect, string text, GUIStyle baseStyle)
        {
            GUIStyle style = new GUIStyle(baseStyle) { wordWrap = false };
            GUIContent content = new GUIContent(text, text);
            int minimumSize = Mathf.Max(12, Mathf.RoundToInt(baseStyle.fontSize * 0.75f));
            while (style.fontSize > minimumSize &&
                   (style.CalcSize(content).x > rect.width ||
                    style.lineHeight > rect.height))
                style.fontSize--;
            GUI.Label(rect, content, style);
        }

        private static void DrawWrappedLabel(Rect rect, string text, GUIStyle baseStyle)
        {
            GUIStyle style = new GUIStyle(baseStyle) { wordWrap = true };
            GUIContent content = new GUIContent(text, text);
            while (style.fontSize > 14 && style.CalcHeight(content, rect.width) > rect.height)
                style.fontSize--;
            GUI.Label(rect, content, style);
        }

        private void UpdateBoardViewport()
        {
            if (worldCamera == null ||
                !TryGetReferenceTransform(out float scale, out Vector2 offset)) return;
            Rect board = ActiveBoardRect;
            Rect pixels = new Rect(offset.x + board.x * scale,
                Screen.height - offset.y - board.yMax * scale,
                board.width * scale, board.height * scale);
            if (pixels == lastBoardViewport) return;
            lastBoardViewport = pixels;
            worldCamera.pixelRect = pixels;
        }

        private void DrawPhasePanel(Rect panel, PlayerState player)
        {
            DrawMainPanel(panel, GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.94f),
                GuardianTheme.GoldDark);
            bool isSetup = game.State.Phase == GamePhase.Setup;
            DrawFittedLabel(new Rect(panel.x + 20f, panel.y + 10f, panel.width - 40f, 38f),
                isSetup ? "초기 배치" : game.GetPhaseLabel(), headingStyle);
            string phaseSummary = isSetup
                ? "최외곽 후보를 고르고 자원·지형을 확인한 뒤 하단에서 시작 영지를 확정하세요."
                : game.State.Phase == GamePhase.Action
                    ? "지도에서 타일을 선택하고 하단 명령 독에서 건설·병력·전투 행동을 실행하세요."
                    : game.GetPhaseHint();
            Rect phaseSummaryPanel = new Rect(panel.x + 16f, panel.y + 48f,
                panel.width - 32f, 120f);
            DrawInnerNavyPanel(
                phaseSummaryPanel,
                GuardianTheme.Surface,
                GuardianTheme.TealMuted);
            DrawWrappedLabel(new Rect(phaseSummaryPanel.x + 18f, phaseSummaryPanel.y + 8f,
                    phaseSummaryPanel.width - 36f, phaseSummaryPanel.height - 16f),
                phaseSummary, smallStyle);

            DrawSectionHeader(new Rect(panel.x + 20f, panel.y + 174f, panel.width - 40f, 26f),
                "시대의 흐름");
            DrawMiniPhaseFlow(new Rect(panel.x + 20f, panel.y + 204f, panel.width - 40f, 58f));
            bool canConfirmStartingTerritory = isSetup &&
                                               game.IsStartingTerritoryCandidate(game.SelectedTileIndex);
            bool selectedMercenaryTarget = game.State.Phase == GamePhase.Action &&
                                             game.IsMercenaryTarget(game.SelectedTileIndex);
            bool selectedOwnArmy = game.State.Phase == GamePhase.Action && HasSelectedOwnArmy(player);
            bool selectedAttackSource = game.State.Phase == GamePhase.Action &&
                                        game.CanAttackFromSelectedTile;
            string interactionHint = isSetup
                ? canConfirmStartingTerritory
                    ? "선택 지역을 버튼으로 확정하세요."
                    : "금색 후보를 선택하세요."
                : game.AwaitingMoveDestination
                    ? game.PendingMoveUnitCount <= 0
                        ? "하단 -/+ 버튼으로 이동 병력을 선택하세요."
                        : game.PendingMoveUnitCount + "명 선택 · 강조된 목적지를 클릭하세요."
                    : game.AwaitingAttackTarget
                        ? "금색=공격 출발지 · 빨강=공격 대상"
                        : game.State.Phase == GamePhase.Action && player.ActionsRemaining <= 0
                            ? "행동 0 · 다음 단계로 진행하세요."
                            : selectedMercenaryTarget
                                ? game.CanHireMercenaries
                                    ? "보라 대상 · 용병 버튼으로 약탈"
                                    : "용병 약탈: 철 3 · 행동 1 필요"
                                : selectedAttackSource
                                    ? "내 병력 · 왕국 공격 가능 · 행동 2 소모"
                                    : selectedOwnArmy
                                        ? player.ActionsRemaining < GuardianRules.KingdomAttackActionCost
                                            ? "왕국 공격: 행동 2 필요"
                                            : "사거리 내 공격 대상 없음"
                                    : game.State.Phase == GamePhase.Action
                                        ? "병력=이동/공격 · 보라=용병 약탈"
                                        : "타일을 클릭해 행동 대상을 선택하세요.";
            Color hintAccent = game.AwaitingAttackTarget
                ? GuardianTheme.Danger
                : game.AwaitingMoveDestination || isSetup
                    ? GuardianTheme.Gold
                    : GuardianTheme.Teal;
            Rect hintRect = new Rect(panel.x + 24f, panel.yMax - 78f, panel.width - 48f, 62f);
            DrawInnerNoticePanel(hintRect, hintAccent);
            int hintIcon = game.AwaitingAttackTarget
                ? ContextIconAttack
                : game.AwaitingMoveDestination
                    ? ContextIconPan
                    : selectedMercenaryTarget
                        ? ContextIconBlockade
                        : ContextIconTileInfo;
            DrawContextIcon(new Rect(hintRect.x + 10f, hintRect.y + 21f, 22f, 22f), hintIcon);
            DrawWrappedLabel(new Rect(hintRect.x + 36f, hintRect.y + 10f,
                    hintRect.width - 58f, hintRect.height - 20f),
                interactionHint, statusHintStyle);
        }


        private void DrawMiniMapPanel(Rect panel)
        {
            DrawInnerNavyPanel(panel,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.92f),
                GuardianTheme.GoldDark);
            GUI.Label(new Rect(panel.x + 10f, panel.y + 5f, panel.width - 20f, 28f),
                "대륙 전체", sectionStyle);
            int tileCount = game?.State?.Tiles != null ? game.State.Tiles.Count : 0;
            if (tileCount == 0 || worldCamera == null)
            {
                GUI.Label(new Rect(panel.x + 10f, panel.y + 42f,
                    panel.width - 20f, panel.height - 52f), "지도 준비 중", tileCompactStyle);
                return;
            }

            // Read from the authoritative state instead of the spawned view list. Editor QA
            // commands can replace representative tile state without rebuilding board objects;
            // this keeps the minimap current in the same frame.
            var miniMapTiles = new TileVisualData[tileCount];

            float minX = float.MaxValue;
            float maxX = float.MinValue;
            float minY = float.MaxValue;
            float maxY = float.MinValue;
            for (int i = 0; i < tileCount; i++)
            {
                TileVisualData data = game.GetTileVisual(i);
                miniMapTiles[i] = data;
                Vector2 position = data.WorldPosition;
                minX = Mathf.Min(minX, position.x);
                maxX = Mathf.Max(maxX, position.x);
                minY = Mathf.Min(minY, position.y);
                maxY = Mathf.Max(maxY, position.y);
            }
            const float worldPadding = 0.9f;
            minX -= worldPadding;
            maxX += worldPadding;
            minY -= worldPadding;
            maxY += worldPadding;
            Rect mapBounds = new Rect(panel.x + 10f, panel.y + 42f,
                panel.width - 20f, panel.height - 52f);
            float rangeX = Mathf.Max(0.01f, maxX - minX);
            float rangeY = Mathf.Max(0.01f, maxY - minY);
            Rect mapRect = FitRectToAspect(mapBounds, rangeX / rangeY);
            DrawSolidRect(mapBounds, GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.98f));
            for (int i = 0; i < tileCount; i++)
            {
                TileVisualData data = miniMapTiles[i];
                Vector2 world = data.WorldPosition;
                float x = mapRect.x + (world.x - minX) / rangeX * mapRect.width;
                float y = mapRect.yMax - (world.y - minY) / rangeY * mapRect.height;
                Color rawColor = data.HasOwner ? data.OwnerColor : data.BaseColor;
                Color color = Color.Lerp(GuardianTheme.TextSecondary, rawColor,
                    data.HasOwner ? 0.92f : 0.68f);
                color.a = 1f;
                Rect marker = new Rect(x - 3.5f, y - 3.5f, 7f, 7f);
                DrawSolidRect(new Rect(marker.x - 1f, marker.y - 1f,
                    marker.width + 2f, marker.height + 2f),
                    GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.96f));
                DrawSolidRect(marker, color);
            }

            float halfHeight = worldCamera.orthographicSize;
            float halfWidth = halfHeight * worldCamera.aspect;
            Vector3 center = worldCamera.transform.position;
            float viewX = mapRect.x + (center.x - halfWidth - minX) / rangeX * mapRect.width;
            float viewY = mapRect.yMax - (center.y + halfHeight - minY) / rangeY * mapRect.height;
            float viewWidth = halfWidth * 2f / rangeX * mapRect.width;
            float viewHeight = halfHeight * 2f / rangeY * mapRect.height;
            Rect viewRect = new Rect(viewX, viewY, viewWidth, viewHeight);
            viewRect.xMin = Mathf.Clamp(viewRect.xMin, mapRect.xMin, mapRect.xMax);
            viewRect.xMax = Mathf.Clamp(viewRect.xMax, mapRect.xMin, mapRect.xMax);
            viewRect.yMin = Mathf.Clamp(viewRect.yMin, mapRect.yMin, mapRect.yMax);
            viewRect.yMax = Mathf.Clamp(viewRect.yMax, mapRect.yMin, mapRect.yMax);
            Color viewColor = GuardianTheme.WithAlpha(GuardianTheme.Gold, 0.92f);
            DrawSolidRect(new Rect(viewRect.xMin, viewRect.yMin, viewRect.width, 1.5f), viewColor);
            DrawSolidRect(new Rect(viewRect.xMin, viewRect.yMax - 1.5f, viewRect.width, 1.5f), viewColor);
            DrawSolidRect(new Rect(viewRect.xMin, viewRect.yMin, 1.5f, viewRect.height), viewColor);
            DrawSolidRect(new Rect(viewRect.xMax - 1.5f, viewRect.yMin, 1.5f, viewRect.height), viewColor);
        }

    }
}
