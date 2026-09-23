using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ContinentGuardian
{
    [DefaultExecutionOrder(100)]
    public sealed partial class GuardianUI : MonoBehaviour
    {
        private const float ReferenceWidth = 1920f;
        private const float ReferenceHeight = 1080f;
        private const float CompactReferenceWidth = 1440f;
        private const float BoardClickDragThresholdPixels = 12f;
        private const int ContextIconHelp = 0;
        private const int ContextIconMenu = 1;
        private const int ContextIconZoomOut = 2;
        private const int ContextIconRecenter = 3;
        private const int ContextIconZoomIn = 4;
        private const int ContextIconPan = 5;
        private const int ContextIconTileInfo = 6;
        private const int ContextIconOwner = 7;
        private const int ContextIconAttack = 8;
        private const int ContextIconDefense = 9;
        private const int ContextIconBlockade = 10;
        private const int ContextIconResult = 11;
        // Reserve separate map, sidebar and command areas. Drawing and hit testing use
        // the same rectangles so no tile is hidden behind an interactive HUD panel.
        private static readonly Rect BoardReferenceRect =
            new Rect(332f, 168f, 1160f, 652f);
        private static readonly Rect TopRibbonReferenceRect =
            new Rect(0f, 0f, 1920f, 84f);
        private static readonly Rect BoardControlsReferenceRect =
            new Rect(332f, 100f, 1160f, 56f);
        private static readonly Rect MiniMapReferenceRect =
            new Rect(16f, 464f, 300f, 206f);
        private static readonly Rect PhaseCardReferenceRect =
            new Rect(16f, 100f, 300f, 348f);
        private static readonly Rect TileCardReferenceRect =
            new Rect(1508f, 100f, 396f, 508f);
        private static readonly Rect RankingCardReferenceRect =
            new Rect(1508f, 624f, 396f, 196f);
        private static readonly Rect LogCardReferenceRect =
            RankingCardReferenceRect;
        private static readonly Rect LegendDockReferenceRect =
            new Rect(16f, 686f, 300f, 134f);
        private static readonly Rect CommandDockReferenceRect =
            new Rect(16f, 836f, 1476f, 228f);
        private static readonly Rect NextPhaseReferenceRect =
            new Rect(1508f, 836f, 396f, 228f);
        private static readonly Vector2Int[] AxialNeighborOffsets =
        {
            new Vector2Int(1, 0),
            new Vector2Int(1, -1),
            new Vector2Int(0, -1),
            new Vector2Int(-1, 0),
            new Vector2Int(-1, 1),
            new Vector2Int(0, 1),
        };

        private GuardianGameController game;
        private Camera worldCamera;
        private Transform boardRoot;
        private readonly List<GuardianHexView> tileViews = new List<GuardianHexView>();
        private List<PlayerRanking> currentRankings = new List<PlayerRanking>();

        private GUIStyle titleStyle;
        private GUIStyle titleCenteredStyle;
        private GUIStyle titleSubtitleCenteredStyle;
        private GUIStyle titleRuleStyle;
        private GUIStyle resultHeadingStyle;
        private GUIStyle resultWinnerStyle;
        private GUIStyle resultSummaryStyle;
        private GUIStyle resultRankStyle;
        private GUIStyle resultScoreStyle;
        private GUIStyle subtitleStyle;
        private GUIStyle headingStyle;
        private GUIStyle newGameSummaryHeadingStyle;
        private GUIStyle newGameKingdomCountStyle;
        private GUIStyle newGamePlayerMixStyle;
        private GUIStyle newGameRuleStyle;
        private GUIStyle newGamePrimaryButtonStyle;
        private GUIStyle bodyStyle;
        private GUIStyle smallStyle;
        private GUIStyle mutedStyle;
        private GUIStyle chipStyle;
        private GUIStyle buttonStyle;
        private GUIStyle compactButtonStyle;
        private GUIStyle selectedCompactButtonStyle;
        private GUIStyle iconButtonStyle;
        private GUIStyle primaryButtonStyle;
        private GUIStyle dangerButtonStyle;
        private GUIStyle commandButtonStyle;
        private GUIStyle primaryCommandButtonStyle;
        private GUIStyle dangerCommandButtonStyle;
        private GUIStyle mainPanelStyle;
        private GUIStyle descriptionPanelStyle;
        private GUIStyle topIdentityPanelStyle;
        private GUIStyle topPhasePanelStyle;
        private GUIStyle parchmentPanelStyle;
        private GUIStyle parchmentInsetStyle;
        private GUIStyle navyInsetStyle;
        private GUIStyle innerNavyPanelStyle;
        private GUIStyle noticeBannerStyle;
        private GUIStyle centeredStyle;
        private GUIStyle numberStyle;
        private GUIStyle tileValueStyle;
        private GUIStyle tileCompactStyle;
        private GUIStyle dockContextDetailStyle;
        private GUIStyle disabledButtonLabelStyle;
        private GUIStyle disabledCommandLabelStyle;
        private GUIStyle parchmentInfoStyle;
        private GUIStyle parchmentHeaderStyle;
        private GUIStyle parchmentCoordinateStyle;
        private GUIStyle parchmentValueStyle;
        private GUIStyle parchmentValueRightStyle;
        private GUIStyle parchmentMetricStyle;
        private GUIStyle parchmentCompactStyle;
        private GUIStyle parchmentCompactRightStyle;
        private GUIStyle parchmentMicroStyle;
        private GUIStyle parchmentCenteredStyle;
        private GUIStyle sectionStyle;
        private GUIStyle statusHintStyle;
        private GUIStyle rankingNameStyle;
        private GUIStyle rankingScoreStyle;

        private Texture2D buttonTexture;
        private Texture2D buttonHoverTexture;
        private Texture2D buttonActiveTexture;
        private Texture2D buttonSelectedTexture;
        private Texture2D primaryTexture;
        private Texture2D primaryHoverTexture;
        private Texture2D primaryActiveTexture;
        private Texture2D dangerTexture;
        private Texture2D dangerHoverTexture;
        private Texture2D dangerActiveTexture;
        private Texture2D compactTexture;
        private Texture2D compactHoverTexture;
        private Texture2D compactActiveTexture;
        private Texture2D iconButtonTexture;
        private Texture2D iconButtonHoverTexture;
        private Texture2D iconButtonActiveTexture;
        private Texture2D panelFrameTexture;
        private Texture2D descriptionPanelFrameTexture;
        private Texture2D resourceIconAtlas;
        private Rect[] resourceIconUvs;
        private float[] resourceIconAspects;
        private Texture2D commandIconAtlas;
        private Rect[] commandIconUvs;
        private float[] commandIconAspects;
        private Texture2D phaseIconAtlas;
        private Rect[] phaseIconUvs;
        private float[] phaseIconAspects;
        private Texture2D contextIconAtlas;
        private Rect[] contextIconUvs;
        private float[] contextIconAspects;
        private Texture2D selectedTilePanelTexture;
        private Texture2D frontendBackdropTexture;
        private Texture2D rosterShieldsTexture;

        private Vector2 logScroll;
        private Vector2 detailScroll;
        private Vector2 helpScroll;
        private Vector2 resultScroll;
        private Vector2 settingsScroll;
        private int lastSelectedTileIndex = int.MinValue;
        private int lastInspectedTileIndex = int.MinValue;
        private int lastLogSignature = int.MinValue;
        private bool stylesReady;
        private bool showHelp;
        private bool showPauseMenu;
        private bool returnToPauseAfterHelp;
        private bool hadActiveGame;
        private bool isMiddleDragging;
        private float lastCameraAspectScale;
        private int menuPlayerCount = 3;
        private int menuKingdomTrait;
        private int menuAiDifficulty = 1;
        private string menuKingdomName = "청록 왕국";
        private string menuMapSeed = string.Empty;
        private bool menuUseCustomSeed;
        private int actionDockCategory;
        private int mapLens;
        private int tileInfoTab;
        private int helpTab;
        private int tutorialStep;
        private int tradePartnerPlayerId = -1;
        private int researchBranch;
        private int resultTab;
        private int compactPanelTab;
        private int selectedSaveSlot;
        private int pendingAttackTargetIndex = -1;
        private bool showSettings;
        private bool showLoadOverlay;
        private bool showResearchPicker;
        private bool showAttackConfirmation;
        private bool showAttackResult;
        private bool showFinalMap;
        private bool tutorialAutoShownForSession;
        private bool tutorialHelpWasAutoOpened;
        private ConfirmDialog confirmDialog;
        private string confirmDialogDetail = string.Empty;
        private GuardianGameController.NewGameOptions pendingNewGameOptions;
        private float stylesUiScale = -1f;
        private GuardianGameController.AiActionEvent activeAiAction;
        private float activeAiActionUntil;
        private float aiCameraMoveStarted;
        private Vector3 aiCameraMoveFrom;
        private Vector3 aiCameraMoveTo;
        private FrontendScreen frontendScreen = FrontendScreen.Title;
        private string toastMessage = string.Empty;
        private float toastUntil;
        private Vector2 lastPointerPosition;
        private GuardianHexView pointerHoveredTile;
        private int leftPressTileId = -1;
        private Vector2 leftPressPosition;
        private InputAction tileClickAction;
        private Vector2 virtualCursorPosition;
        private bool gamepadCursorActive;
        private int virtualClickStage;
        private int virtualClickStageFrame = -1;
        private int lastGamepadCursorMoveFrame = -100;

        private void OnEnable()
        {
            // GUIStyle instances keep native Unity state that becomes invalid after a
            // Play Mode script reload even when their managed fields still look non-null.
            // Rebuild the complete style set on the next OnGUI pass.
            stylesReady = false;
            GuardianPlayerSettings.EnsureLoaded();
            GuardianPlayerSettings.Changed -= HandlePlayerSettingsChanged;
            GuardianPlayerSettings.Changed += HandlePlayerSettingsChanged;

            if (tileClickAction != null)
            {
                return;
            }

            tileClickAction = new InputAction(
                "GuardianTileClick",
                InputActionType.Button);
            tileClickAction.AddBinding("<Mouse>/leftButton");
            tileClickAction.AddBinding("<Touchscreen>/primaryTouch/press");
            tileClickAction.started += HandleTileClickStarted;
            tileClickAction.canceled += HandleTileClickCanceled;
            tileClickAction.Enable();
        }

        private void OnDisable()
        {
            GuardianPlayerSettings.Changed -= HandlePlayerSettingsChanged;
            DisposeTileClickAction();
            ResetPointerInteraction();
        }

        public void Initialize(GuardianGameController controller, Camera camera)
        {
            if (game != null)
            {
                game.StateChanged -= HandleStateChanged;
                game.MessageRaised -= ShowToast;
                game.PersistenceCompleted -= HandlePersistenceCompleted;
            }

            game = controller;
            worldCamera = camera;
            game.StateChanged += HandleStateChanged;
            game.MessageRaised += ShowToast;
            game.PersistenceCompleted += HandlePersistenceCompleted;

            EnsureBoardRoot();
            HandleStateChanged();
            ResetCamera();
            SyncHelpTimerPause();
        }

        public string CurrentScreenName
        {
            get
            {
                if (showSettings) return "Settings";
                if (showLoadOverlay) return "LoadGame";
                if (showHelp) return "Help";
                if (showAttackConfirmation) return "AttackConfirmation";
                if (showAttackResult) return "AttackResult";
                if (showResearchPicker) return "Research";
                if (game != null && game.HasGame)
                {
                    if (game.IsGameOver) return showFinalMap ? "FinalMap" : "Result";
                    return showPauseMenu ? "Pause" : "Gameplay";
                }
                return frontendScreen == FrontendScreen.NewGame ? "NewGameSetup" : "Title";
            }
        }

        public int MenuPlayerCount => menuPlayerCount;
        public bool IsModalOpen => showHelp || showSettings || showLoadOverlay || showPauseMenu ||
                                   showResearchPicker || showAttackConfirmation || showAttackResult ||
                                   confirmDialog != ConfirmDialog.None ||
                                   (game != null && game.HasGame && game.IsGameOver);
        public bool IsBoardInputEnabled => game != null && game.HasGame && !showHelp &&
                                           !showSettings && !showLoadOverlay && !showPauseMenu &&
                                           !showResearchPicker && !showAttackConfirmation &&
                                           !showAttackResult && confirmDialog == ConfirmDialog.None &&
                                           !game.IsGameOver;

        public bool OpenNewGameSetupScreen()
        {
            if (game == null || game.HasGame)
            {
                return false;
            }
            showHelp = false;
            returnToPauseAfterHelp = false;
            frontendScreen = FrontendScreen.NewGame;
            SyncHelpTimerPause();
            return true;
        }

        public bool SetMenuPlayerCount(int playerCount)
        {
            if (playerCount != 3 && playerCount != 4)
            {
                return false;
            }
            menuPlayerCount = playerCount;
            return true;
        }

        public bool OpenPauseScreen()
        {
            if (game == null || !game.HasGame || game.IsGameOver)
            {
                return false;
            }
            SetPauseMenuVisible(true);
            return showPauseMenu;
        }

        public bool ResumeGameplayScreen()
        {
            if (game == null || !game.HasGame || game.IsGameOver)
            {
                return false;
            }
            showHelp = false;
            returnToPauseAfterHelp = false;
            SetPauseMenuVisible(false);
            return !showPauseMenu && !showHelp;
        }

        public bool OpenHelpScreen()
        {
            returnToPauseAfterHelp = game != null && game.HasGame && showPauseMenu;
            showPauseMenu = false;
            SetHelpVisible(true);
            return showHelp;
        }

        public bool ReturnToTitleScreen()
        {
            showPauseMenu = false;
            showHelp = false;
            returnToPauseAfterHelp = false;
            frontendScreen = FrontendScreen.Title;
            if (game != null && game.HasGame)
            {
                game.ReturnToMenu();
            }
            UpdateBoardInteractivity();
            SyncHelpTimerPause();
            return game != null && !game.HasGame;
        }

        private void OnDestroy()
        {
            GuardianPlayerSettings.Changed -= HandlePlayerSettingsChanged;
            DisposeTileClickAction();
            ResetPointerInteraction();
            if (game != null)
            {
                game.StateChanged -= HandleStateChanged;
                game.MessageRaised -= ShowToast;
                game.PersistenceCompleted -= HandlePersistenceCompleted;
            }
        }

        private void HandlePersistenceCompleted(
            GuardianGameController.PersistenceOperationResult result)
        {
            if (result == null || result.Operation == GuardianGameController.PersistenceOperation.None)
            {
                return;
            }

            bool automaticSave = result.Operation == GuardianGameController.PersistenceOperation.Save &&
                                 result.SlotIndex == 0;
            bool shouldNotify = !result.Success || !automaticSave;
            if (!shouldNotify) return;

            string fallback = result.Operation == GuardianGameController.PersistenceOperation.Load
                ? (result.Success ? "저장 게임을 불러왔습니다." : "저장 게임을 불러오지 못했습니다.")
                : (result.Success ? "수동 저장을 완료했습니다." : "진행을 저장하지 못했습니다.");
            string message = string.IsNullOrWhiteSpace(result.Message) ? fallback : result.Message;
            if (!result.Success)
            {
                message += " · 저장 공간과 파일 권한을 확인한 뒤 다시 시도하세요.";
            }
            ShowToast(message);
            GuardianFeedback.Play(result.Success
                ? GuardianFeedbackCue.Confirm
                : GuardianFeedbackCue.Error);
        }

        private void HandlePlayerSettingsChanged()
        {
            stylesReady = false;
            if (!GuardianPlayerSettings.TutorialEnabled && helpTab == 0)
            {
                helpTab = 1;
                tutorialStep = 0;
                helpScroll = Vector2.zero;
            }
            if (!GuardianPlayerSettings.TutorialEnabled && tutorialHelpWasAutoOpened)
            {
                tutorialHelpWasAutoOpened = false;
                showHelp = false;
                SyncHelpTimerPause();
            }
            if (game != null && game.HasGame && tileViews.Count > 0)
            {
                RefreshBoard();
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                HandleCancelRequest();
            }

            HandleGamepadInput();

            if (game == null || !game.HasGame || worldCamera == null)
            {
                isMiddleDragging = false;
                lastPointerPosition = Vector2.zero;
                ResetPointerInteraction();
                return;
            }

            UpdateCameraForAspect();

            if (showHelp || showSettings || showLoadOverlay || showPauseMenu || showResearchPicker ||
                showAttackConfirmation || showAttackResult ||
                confirmDialog != ConfirmDialog.None || game.IsGameOver)
            {
                isMiddleDragging = false;
                lastPointerPosition = Vector2.zero;
                ResetPointerInteraction();
                return;
            }

            UpdateAiActionPresentation();

            var mouse = Mouse.current;
            if (mouse != null)
            {
                if ((mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame ||
                     (mouse.delta.ReadValue().sqrMagnitude > 0.1f &&
                      Time.frameCount > lastGamepadCursorMoveFrame + 1)))
                {
                    gamepadCursorActive = false;
                    virtualClickStage = 0;
                }
                Vector2 pointer = mouse.position.ReadValue();
                bool pointerIsOverBoard = IsPointerOverInteractiveBoard(pointer);
                GuardianHexView pointerTile = pointerIsOverBoard
                    ? FindTileAtScreenPosition(pointer)
                    : null;
                SetPointerHoveredTile(pointerTile);
                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.1f && pointerIsOverBoard)
                {
                    float aspectScale = GetCameraAspectScale();
                    worldCamera.orthographicSize = Mathf.Clamp(
                        worldCamera.orthographicSize - Mathf.Sign(scroll) * 0.45f * aspectScale,
                        GetCameraMinimumSize(aspectScale),
                        GetCameraMaximumSize(aspectScale));
                }

                if (mouse.middleButton.wasPressedThisFrame && pointerIsOverBoard)
                {
                    isMiddleDragging = true;
                    lastPointerPosition = pointer;
                }

                if (!mouse.middleButton.isPressed || !pointerIsOverBoard)
                {
                    isMiddleDragging = false;
                }

                if (isMiddleDragging && lastPointerPosition != Vector2.zero)
                {
                    Vector2 delta = pointer - lastPointerPosition;
                    float unitsPerPixel = worldCamera.orthographicSize * 2f /
                                          Mathf.Max(1f, worldCamera.pixelHeight);
                    worldCamera.transform.position -= new Vector3(delta.x * unitsPerPixel, delta.y * unitsPerPixel, 0f);
                }

                lastPointerPosition = pointer;
            }
            else
            {
                ResetPointerInteraction();
            }

            if (keyboard == null)
            {
                return;
            }

            Vector3 direction = Vector3.zero;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) direction.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) direction.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) direction.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) direction.y += 1f;
            if (direction.sqrMagnitude > 0f)
            {
                worldCamera.transform.position += direction.normalized *
                    (Time.unscaledDeltaTime * 4.5f * GetCameraAspectScale());
            }

            if (keyboard.homeKey.wasPressedThisFrame)
            {
                ResetCamera();
            }

        }

        private void HandleCancelRequest()
        {
            if (confirmDialog != ConfirmDialog.None)
            {
                confirmDialog = ConfirmDialog.None;
                confirmDialogDetail = string.Empty;
                pendingNewGameOptions = null;
                return;
            }
            if (showAttackConfirmation)
            {
                showAttackConfirmation = false;
                pendingAttackTargetIndex = -1;
                return;
            }
            if (showAttackResult)
            {
                showAttackResult = false;
                return;
            }
            if (showResearchPicker)
            {
                showResearchPicker = false;
                return;
            }
            if (showSettings)
            {
                showSettings = false;
                return;
            }
            if (showLoadOverlay)
            {
                showLoadOverlay = false;
                return;
            }
            if (showHelp)
            {
                SetHelpVisible(false);
                return;
            }
            if (showFinalMap)
            {
                showFinalMap = false;
                return;
            }

            if (game != null && game.HasGame)
            {
                if (!game.IsGameOver)
                {
                    SetPauseMenuVisible(!showPauseMenu);
                }
                return;
            }

            if (frontendScreen != FrontendScreen.Title)
            {
                frontendScreen = FrontendScreen.Title;
            }
        }

        private void HandleGamepadInput()
        {
            Gamepad pad = Gamepad.current;
            if (pad == null)
            {
                gamepadCursorActive = false;
                virtualClickStage = 0;
                return;
            }

            if (!gamepadCursorActive)
            {
                virtualCursorPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            }

            Vector2 direction = pad.leftStick.ReadValue();
            Vector2 dpad = pad.dpad.ReadValue();
            if (dpad.sqrMagnitude > direction.sqrMagnitude) direction = dpad;
            if (direction.sqrMagnitude > 0.025f)
            {
                gamepadCursorActive = true;
                lastGamepadCursorMoveFrame = Time.frameCount;
                float speed = pad.leftShoulder.isPressed ? 420f : 850f;
                virtualCursorPosition += direction * speed * Time.unscaledDeltaTime;
                virtualCursorPosition.x = Mathf.Clamp(virtualCursorPosition.x, 0f, Screen.width - 1f);
                virtualCursorPosition.y = Mathf.Clamp(virtualCursorPosition.y, 0f, Screen.height - 1f);
                if (Mouse.current != null) Mouse.current.WarpCursorPosition(virtualCursorPosition);
            }

            if (pad.buttonEast.wasPressedThisFrame || pad.startButton.wasPressedThisFrame)
            {
                gamepadCursorActive = true;
                lastGamepadCursorMoveFrame = Time.frameCount;
                HandleCancelRequest();
            }

            if (!pad.buttonSouth.wasPressedThisFrame) return;
            gamepadCursorActive = true;
            lastGamepadCursorMoveFrame = Time.frameCount;
            if (IsBoardInputEnabled && IsPointerOverInteractiveBoard(virtualCursorPosition))
            {
                TrySelectTileAtScreenPosition(virtualCursorPosition);
                return;
            }

            // IMGUI has no built-in gamepad pointer. Queue a down/up pair at the
            // visible virtual cursor so every existing GUI.Button remains usable.
            virtualClickStage = 1;
            virtualClickStageFrame = Time.frameCount;
        }

        private void OnGUI()
        {
            if (game == null)
            {
                return;
            }

            EnsureStyles();
            ApplyVirtualPointerToCurrentGuiEvent();

            if (!TryGetReferenceTransform(out float scale, out Vector2 offset))
            {
                return;
            }

            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            DrawReferenceViewportBars(new Rect(
                offset.x,
                offset.y,
                GetActiveReferenceWidth() * scale,
                ReferenceHeight * scale));
            GUI.matrix = Matrix4x4.TRS(
                new Vector3(offset.x, offset.y, 0f),
                Quaternion.identity,
                Vector3.one * scale);

            if (!game.HasGame)
            {
                bool previousEnabled = GUI.enabled;
                GUI.enabled = previousEnabled && !showHelp;
                DrawMainMenu();
                GUI.enabled = previousEnabled;
            }
            else
            {
                DrawGameHud();
            }

            // Dialogs have their own centered 1920-wide canvas. Opening one no longer
            // switches the board HUD between compact and wide layouts underneath it.
            Matrix4x4 hudMatrix = GUI.matrix;
            if (HasLayoutOverlay)
            {
                float overlayScale = Mathf.Min(Screen.width / ReferenceWidth,
                    Screen.height / ReferenceHeight) * Mathf.Min(1f, GuardianPlayerSettings.UiScale);
                GUI.matrix = Matrix4x4.TRS(new Vector3(
                    (Screen.width - ReferenceWidth * overlayScale) * 0.5f,
                    (Screen.height - ReferenceHeight * overlayScale) * 0.5f, 0f),
                    Quaternion.identity, Vector3.one * overlayScale);
            }

            if (game.HasGame && showPauseMenu && !game.IsGameOver && !showHelp)
            {
                DrawPauseOverlay();
            }

            if (game.HasGame && showResearchPicker && !game.IsGameOver && !showHelp)
            {
                DrawResearchOverlay();
            }

            if (game.HasGame && showAttackConfirmation && !game.IsGameOver && !showHelp)
            {
                DrawAttackConfirmationOverlay();
            }

            if (game.HasGame && showAttackResult && !game.IsGameOver && !showHelp)
            {
                DrawAttackResultOverlay();
            }

            if (game.HasGame && game.IsGameOver && !showHelp && !showFinalMap)
            {
                DrawResultOverlay();
            }

            if (game.HasGame && game.IsGameOver && !showHelp && showFinalMap)
            {
                DrawFinalMapViewOverlay();
            }

            if (showHelp)
            {
                DrawHelpOverlay();
            }

            if (showSettings)
            {
                DrawSettingsOverlay();
            }

            if (showLoadOverlay)
            {
                DrawLoadGameOverlay();
            }

            if (confirmDialog != ConfirmDialog.None)
            {
                DrawConfirmationOverlay();
            }

            GUI.matrix = hudMatrix;
            if (!string.IsNullOrEmpty(toastMessage) && Time.unscaledTime < toastUntil)
            {
                DrawToast(toastMessage);
            }

            DrawVirtualGamepadCursor();

            GUI.matrix = previousMatrix;
        }

        private void ApplyVirtualPointerToCurrentGuiEvent()
        {
            if (!gamepadCursorActive || Event.current == null) return;
            Event current = Event.current;
            current.mousePosition = new Vector2(
                virtualCursorPosition.x,
                Screen.height - virtualCursorPosition.y);

            if (current.type != EventType.Repaint) return;
            if (virtualClickStage == 1)
            {
                current.button = 0;
                current.type = EventType.MouseDown;
                virtualClickStage = 2;
                virtualClickStageFrame = Time.frameCount;
            }
            else if (virtualClickStage == 2 && Time.frameCount > virtualClickStageFrame)
            {
                current.button = 0;
                current.type = EventType.MouseUp;
                virtualClickStage = 0;
            }
        }

        private void DrawVirtualGamepadCursor()
        {
            if (!gamepadCursorActive || !TryGetReferencePointer(
                    virtualCursorPosition, out Vector2 pointer)) return;
            Color shadow = new Color(0f, 0f, 0f, 0.80f);
            Color fill = GuardianTheme.Gold;
            DrawSolidRect(new Rect(pointer.x - 2f, pointer.y - 15f, 4f, 32f), shadow);
            DrawSolidRect(new Rect(pointer.x - 15f, pointer.y - 2f, 32f, 4f), shadow);
            DrawSolidRect(new Rect(pointer.x - 1f, pointer.y - 13f, 2f, 28f), fill);
            DrawSolidRect(new Rect(pointer.x - 13f, pointer.y - 1f, 28f, 2f), fill);
        }

        private void UpdateAiActionPresentation()
        {
            if (game == null || !game.HasGame || worldCamera == null) return;

            if (activeAiAction != null && Time.unscaledTime < activeAiActionUntil)
            {
                if (!GuardianPlayerSettings.ReduceMotion && aiCameraMoveStarted > 0f)
                {
                    float progress = Mathf.Clamp01(
                        (Time.unscaledTime - aiCameraMoveStarted) / 0.38f);
                    float eased = progress * progress * (3f - 2f * progress);
                    worldCamera.transform.position = Vector3.Lerp(
                        aiCameraMoveFrom, aiCameraMoveTo, eased);
                }
                return;
            }

            activeAiAction = null;
            aiCameraMoveStarted = 0f;
            if (!game.TryDequeueAiActionEvent(out GuardianGameController.AiActionEvent next) ||
                next == null)
            {
                return;
            }

            activeAiAction = next;
            activeAiActionUntil = Time.unscaledTime + 1.45f;
            PlayerState actor = game.State.FindPlayer(next.PlayerId);
            string actorName = actor != null
                ? GetCompactKingdomName(actor.DisplayName)
                : "AI 왕국";
            ShowToast(actorName + " · " + (next.Summary ?? "행동 완료"));

            int focusIndex = next.TargetTileIndex >= 0
                ? next.TargetTileIndex
                : next.SourceTileIndex;
            if (focusIndex < 0 || focusIndex >= tileViews.Count) return;
            Vector3 world = tileViews[focusIndex].transform.position;
            aiCameraMoveFrom = worldCamera.transform.position;
            aiCameraMoveTo = new Vector3(world.x, world.y, aiCameraMoveFrom.z);
            if (GuardianPlayerSettings.ReduceMotion)
            {
                worldCamera.transform.position = aiCameraMoveTo;
            }
            else
            {
                aiCameraMoveStarted = Time.unscaledTime;
            }
        }

        private void DrawMainMenu()
        {
            if (frontendScreen == FrontendScreen.NewGame)
            {
                DrawNewGameScreen();
                return;
            }

            DrawTitleScreen();
        }

        private void DrawTitleScreen()
        {
            DrawFrontendBackdrop();

            // Reuse the previously generated four-kingdom roster atlas as the title's
            // visual anchors. The concept mock-up remains a layout reference only.
            DrawRosterShield(new Rect(132f, 154f, 204f, 238f), 0);
            DrawRosterShield(new Rect(1584f, 154f, 204f, 238f), 1);
            DrawRosterShield(new Rect(132f, 696f, 204f, 238f), 2);
            DrawRosterShield(new Rect(1584f, 696f, 204f, 238f), 3);

            GUI.Label(new Rect(376f, 140f, 1168f, 126f),
                "대륙의 수호자", titleCenteredStyle);
            GUI.Label(new Rect(470f, 274f, 980f, 46f),
                "영토를 개척하고 네 왕국의 패권을 결정하세요",
                titleSubtitleCenteredStyle);
            DrawSolidRect(new Rect(540f, 340f, 840f, 2f),
                GuardianTheme.WithAlpha(GuardianTheme.Gold, 0.72f));

            Rect menuCard = new Rect(574f, 366f, 772f, 566f);
            DrawMainPanel(menuCard, GuardianTheme.Surface, GuardianTheme.Border);

            if (GUI.Button(new Rect(menuCard.x + 82f, menuCard.y + 34f,
                    menuCard.width - 164f, 72f),
                "새 게임", newGamePrimaryButtonStyle))
            {
                frontendScreen = FrontendScreen.NewGame;
            }

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && game.CanResume;
            string resumeLabel = game.CanResume ? "이어하기" : "이어하기 · 저장 없음";
            if (GUI.Button(new Rect(menuCard.x + 82f, menuCard.y + 122f,
                    294f, 60f),
                resumeLabel, buttonStyle))
            {
                showPauseMenu = false;
                game.ResumeGame();
                ResetCamera();
            }
            GUI.enabled = previousEnabled;
            IReadOnlyList<GuardianGameController.SaveSlotMetadata> titleSlots = game.GetSaveSlots();
            GuardianGameController.SaveSlotMetadata previousAutoSave =
                game.GetPreviousAutoSaveMetadata();
            bool hasSaveSlot = titleSlots.Any(slot =>
                                   slot != null && slot.Exists && !slot.IsCorrupt) ||
                               previousAutoSave != null && previousAutoSave.Exists &&
                               !previousAutoSave.IsCorrupt;
            GUI.enabled = previousEnabled && hasSaveSlot;
            if (GUI.Button(new Rect(menuCard.x + 394f, menuCard.y + 122f,
                    296f, 60f),
                hasSaveSlot ? "불러오기" : "불러오기 · 저장 없음", buttonStyle))
            {
                selectedSaveSlot = titleSlots
                    .Where(slot => slot != null && slot.Exists && !slot.IsCorrupt)
                    .Select(slot => slot.SlotIndex)
                    .DefaultIfEmpty(0)
                    .First();
                showLoadOverlay = true;
            }
            GUI.enabled = previousEnabled;

            if (GUI.Button(new Rect(menuCard.x + 82f, menuCard.y + 198f,
                    menuCard.width - 164f, 60f),
                "게임 방법", buttonStyle))
            {
                returnToPauseAfterHelp = false;
                SetHelpVisible(true);
            }

            if (GUI.Button(new Rect(menuCard.x + 82f, menuCard.y + 274f,
                    menuCard.width - 164f, 60f),
                "설정 · 접근성", buttonStyle))
            {
                showSettings = true;
                settingsScroll = Vector2.zero;
            }

            if (GUI.Button(new Rect(menuCard.x + 82f, menuCard.y + 350f,
                    menuCard.width - 164f, 60f),
                "종료", buttonStyle))
            {
                if (GuardianPlayerSettings.ConfirmDangerousActions)
                {
                    OpenConfirmation(ConfirmDialog.QuitApplication,
                        "게임을 종료하시겠습니까? 저장되지 않은 설정 외 진행은 유지되지 않을 수 있습니다.");
                }
                else
                {
                    Application.Quit();
                }
            }

            GUI.Label(new Rect(menuCard.x + 54f, menuCard.y + 438f,
                    menuCard.width - 108f, 36f),
                "3~4개 왕국 · 명성 20점 · 라운드 제한 없음",
                titleRuleStyle);
            GUI.Label(new Rect(menuCard.x + 54f, menuCard.y + 476f,
                    menuCard.width - 108f, 30f),
                "대륙의 수호자 제작팀 · 버전 " + Application.version,
                titleRuleStyle);
            GUI.Label(new Rect(510f, 978f, 900f, 38f),
                "CONTINENT GUARDIAN · HISTORICAL 2D STRATEGY",
                titleRuleStyle);
        }

        private void DrawNewGameScreen()
        {
            DrawFrontendBackdrop();

            if (GUI.Button(new Rect(76f, 54f, 122f, 48f), "← 뒤로", compactButtonStyle))
            {
                frontendScreen = FrontendScreen.Title;
            }
            GUI.Label(new Rect(220f, 44f, 700f, 64f), "새 게임 설정", headingStyle);
            GUI.Label(new Rect(220f, 102f, 900f, 38f),
                "참가 왕국 수를 선택한 뒤 대륙 개척을 시작하세요.", subtitleStyle);

            Rect options = new Rect(148f, 170f, 1052f, 740f);
            DrawMainPanel(options, GuardianTheme.Surface, GuardianTheme.Border);
            GUI.Label(new Rect(options.x + 76f, options.y + 34f, options.width - 152f, 46f),
                "참가 왕국 수", newGameSummaryHeadingStyle);
            GUI.Label(new Rect(options.x + 76f, options.y + 86f, options.width - 152f, 38f),
                "플레이어는 청록 왕국을 맡고 나머지 왕국은 AI가 조종합니다.", mutedStyle);

            Rect threeKingdomCard = new Rect(options.x + 56f, options.y + 126f, 444f, 214f);
            GUIStyle threeKingdomStyle = menuPlayerCount == 3 ? primaryButtonStyle : buttonStyle;
            if (GUI.Button(threeKingdomCard,
                    "\n\n\n3개 왕국 · 플레이어 1 / AI 2", threeKingdomStyle))
            {
                menuPlayerCount = 3;
            }
            DrawRosterShields(
                new Rect(threeKingdomCard.x + 54f, threeKingdomCard.y + 20f,
                    threeKingdomCard.width - 108f, 112f),
                3);

            Rect fourKingdomCard = new Rect(options.x + 552f, options.y + 126f, 444f, 214f);
            GUIStyle fourKingdomStyle = menuPlayerCount == 4 ? primaryButtonStyle : buttonStyle;
            if (GUI.Button(fourKingdomCard,
                    "\n\n\n4개 왕국 · 플레이어 1 / AI 3", fourKingdomStyle))
            {
                menuPlayerCount = 4;
            }
            DrawRosterShields(
                new Rect(fourKingdomCard.x + 48f, fourKingdomCard.y + 20f,
                    fourKingdomCard.width - 96f, 112f),
                4);

            DrawSectionHeader(new Rect(options.x + 56f, options.y + 356f, options.width - 112f, 28f),
                "플레이어 왕국");
            GUI.Label(new Rect(options.x + 56f, options.y + 392f, 150f, 24f),
                "왕국 이름", tileCompactStyle);
            menuKingdomName = GUI.TextField(
                new Rect(options.x + 56f, options.y + 420f, 250f, 48f),
                menuKingdomName ?? string.Empty, 18, buttonStyle);
            GUI.Label(new Rect(options.x + 326f, options.y + 392f, 620f, 24f),
                "왕국 특성 · 시작 전략을 선택하세요", tileCompactStyle);
            string[] traitLabels = { "상업", "채광", "농업", "군사", "학술", "요새" };
            for (int i = 0; i < traitLabels.Length; i++)
            {
                GUIStyle traitStyle = menuKingdomTrait == i
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                if (GUI.Button(new Rect(options.x + 326f + i * 108f, options.y + 420f,
                        100f, 48f), traitLabels[i], traitStyle))
                {
                    menuKingdomTrait = i;
                }
            }

            DrawSectionHeader(new Rect(options.x + 56f, options.y + 486f, 430f, 28f),
                "AI 난이도");
            string[] difficultyLabels = { "개척자", "군주", "정복자" };
            for (int i = 0; i < difficultyLabels.Length; i++)
            {
                GUIStyle difficultyStyle = menuAiDifficulty == i
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                if (GUI.Button(new Rect(options.x + 56f + i * 146f, options.y + 520f,
                        138f, 48f), difficultyLabels[i], difficultyStyle))
                {
                    menuAiDifficulty = i;
                }
            }
            GUI.Label(new Rect(options.x + 510f, options.y + 486f, 430f, 28f),
                "지도 시드", sectionStyle);
            menuUseCustomSeed = GUI.Toggle(
                new Rect(options.x + 510f, options.y + 520f, 150f, 48f),
                menuUseCustomSeed, "직접 입력");
            bool seedEnabled = GUI.enabled;
            GUI.enabled = seedEnabled && menuUseCustomSeed;
            menuMapSeed = GUI.TextField(
                new Rect(options.x + 666f, options.y + 520f, 242f, 48f),
                menuMapSeed ?? string.Empty, 11, buttonStyle);
            GUI.enabled = seedEnabled;
            if (GUI.Button(new Rect(options.x + 918f, options.y + 520f, 78f, 48f),
                    "생성", compactButtonStyle))
            {
                menuUseCustomSeed = true;
                menuMapSeed = UnityEngine.Random.Range(1, int.MaxValue).ToString();
            }

            DrawFeatureBadge(new Rect(options.x + 56f, options.y + 588f, 292f, 78f),
                "무작위 대륙", "반지름 4 · 61개 타일");
            DrawFeatureBadge(new Rect(options.x + 366f, options.y + 588f, 292f, 78f),
                "승리 조건", "명성 20점 · 제한 없음");
            DrawFeatureBadge(new Rect(options.x + 676f, options.y + 588f, 320f, 78f),
                "행동 단계", "라운드마다 60초");
            DrawFlowStrip(new Rect(options.x + 56f, options.y + 678f,
                options.width - 112f, 50f));

            Rect summary = new Rect(1230f, 170f, 510f, 740f);
            DrawMainPanel(summary, GuardianTheme.Surface, GuardianTheme.Border);
            GUI.Label(new Rect(summary.x + 48f, summary.y + 38f, summary.width - 96f, 48f),
                "선택한 구성", newGameSummaryHeadingStyle);
            Rect summaryBody = new Rect(summary.x + 32f, summary.y + 94f,
                summary.width - 64f, 382f);
            DrawInnerNavyPanel(
                summaryBody,
                GuardianTheme.Surface,
                GuardianTheme.TealMuted);
            GUI.Label(new Rect(summary.x + 48f, summary.y + 106f, summary.width - 96f, 46f),
                menuPlayerCount + "개 왕국", newGameKingdomCountStyle);
            DrawRosterShields(
                new Rect(summary.x + 48f, summary.y + 158f, summary.width - 96f, 96f),
                menuPlayerCount);
            GUI.Label(new Rect(summary.x + 48f, summary.y + 264f, summary.width - 96f, 28f),
                "플레이어 1명 · AI " + (menuPlayerCount - 1) + "명",
                newGamePlayerMixStyle);

            string[] summaryRules =
            {
                "• " + NormalizeKingdomName(menuKingdomName) + " · " +
                    GetMenuTraitLabel(menuKingdomTrait) + " 특성",
                "• AI " + GetAiDifficultyLabel(menuAiDifficulty) + " · " +
                    (menuPlayerCount - 1) + "개 왕국",
                "• 지도 " + (menuUseCustomSeed ? "시드 " + menuMapSeed : "무작위 시드"),
                "• 최외곽 영지 직접 선택 · 매 라운드 생산",
                "• 명성 " + game.PrestigeVictoryTarget + "점 승리 · 라운드 제한 없음",
            };
            for (int i = 0; i < summaryRules.Length; i++)
            {
                GUI.Label(
                    new Rect(summary.x + 48f, summary.y + 304f + i * 24f,
                        summary.width - 96f, 24f),
                    summaryRules[i],
                    newGameRuleStyle);
            }

            int parsedSeed = 1;
            bool validSeed = !menuUseCustomSeed ||
                             (int.TryParse(menuMapSeed, out parsedSeed) && parsedSeed != 0);
            bool previousStartEnabled = GUI.enabled;
            GUI.enabled = previousStartEnabled && validSeed;
            if (GUI.Button(new Rect(summary.x + 48f, summary.y + 496f, summary.width - 96f, 68f),
                validSeed ? "대륙 개척 시작" : "지도 시드를 확인하세요", newGamePrimaryButtonStyle))
            {
                RequestStartNewGame(new GuardianGameController.NewGameOptions
                {
                    PlayerCount = menuPlayerCount,
                    HumanDisplayName = NormalizeKingdomName(menuKingdomName) + " (플레이어)",
                    HumanTrait = (KingdomTrait)Mathf.Clamp(menuKingdomTrait, 0,
                        Enum.GetValues(typeof(KingdomTrait)).Length - 1),
                    AiDifficulty = GetMenuAiDifficulty(menuAiDifficulty),
                    UseCustomMapSeed = menuUseCustomSeed,
                    MapSeed = menuUseCustomSeed ? parsedSeed : 1,
                    AiTraits = Array.Empty<KingdomTrait>(),
                });
            }
            GUI.enabled = previousStartEnabled;
            if (GUI.Button(new Rect(summary.x + 48f, summary.y + 580f, summary.width - 96f, 54f),
                "타이틀로 돌아가기", buttonStyle))
            {
                frontendScreen = FrontendScreen.Title;
            }
            GUI.Label(new Rect(summary.x + 48f, summary.y + 650f, summary.width - 96f, 44f),
                "자원 배치는 새 게임마다 달라집니다.", mutedStyle);
        }

        private void DrawFrontendBackdrop()
        {
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight), GuardianTheme.BackgroundDeep);
            DrawArt(
                new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                frontendBackdropTexture,
                ScaleMode.ScaleAndCrop,
                Color.white);
            DrawSolidRect(
                new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.08f));
        }

        private void DrawRosterShields(Rect rect, int playerCount)
        {
            if (rosterShieldsTexture == null)
            {
                return;
            }

            int safeCount = Mathf.Clamp(playerCount, 3, 4);
            const float gap = 12f;
            float sourceAspect = rosterShieldsTexture.height > 0
                ? rosterShieldsTexture.width * 0.25f / rosterShieldsTexture.height
                : 0.75f;
            float maximumCellWidth = (rect.width - gap * (safeCount - 1)) / safeCount;
            float cellHeight = Mathf.Min(rect.height, maximumCellWidth / sourceAspect);
            float cellWidth = cellHeight * sourceAspect;
            float totalWidth = cellWidth * safeCount + gap * (safeCount - 1);
            float startX = rect.x + (rect.width - totalWidth) * 0.5f;
            float startY = rect.y + (rect.height - cellHeight) * 0.5f;
            for (int i = 0; i < safeCount; i++)
            {
                Rect cell = new Rect(
                    startX + i * (cellWidth + gap),
                    startY,
                    cellWidth,
                    cellHeight);
                Color previous = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTextureWithTexCoords(
                    cell,
                    rosterShieldsTexture,
                    new Rect(i * 0.25f, 0f, 0.25f, 1f),
                    true);
                GUI.color = previous;
            }
        }

        private void DrawRosterShield(Rect rect, int rosterIndex)
        {
            if (rosterShieldsTexture == null)
            {
                return;
            }

            int safeIndex = Mathf.Clamp(rosterIndex, 0, 3);
            float sourceAspect = rosterShieldsTexture.height > 0
                ? rosterShieldsTexture.width * 0.25f / rosterShieldsTexture.height
                : 0.75f;
            float drawHeight = Mathf.Min(rect.height, rect.width / sourceAspect);
            float drawWidth = drawHeight * sourceAspect;
            Rect drawRect = new Rect(
                rect.x + (rect.width - drawWidth) * 0.5f,
                rect.y + (rect.height - drawHeight) * 0.5f,
                drawWidth,
                drawHeight);
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(
                drawRect,
                rosterShieldsTexture,
                new Rect(safeIndex * 0.25f, 0f, 0.25f, 1f),
                true);
            GUI.color = previous;
        }

        private void DrawFeatureBadge(Rect rect, string title, string detail)
        {
            DrawInnerNavyPanel(
                rect,
                GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.88f),
                GuardianTheme.Border);
            GUI.Label(new Rect(rect.x + 14f, rect.y + 7f, rect.width - 28f, 29f), title, smallStyle);
            // Reserve a complete text line for the detail. The old 20 px remainder clipped
            // the lower glyphs of all three cards when Korean font readability scaling ran.
            GUI.Label(new Rect(rect.x + 14f, rect.y + 39f, rect.width - 28f, 30f),
                detail, mutedStyle);
        }

        private void DrawGameHud()
        {
            DrawGameplaySurroundings();
            if (IsCompactGameplayLayout)
            {
                DrawCompactGameHud();
                return;
            }

            GameState state = game.State;
            PlayerState human = state.Players[0];
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !showHelp && !showSettings && !showLoadOverlay &&
                          !showPauseMenu &&
                          !showResearchPicker && !showAttackConfirmation && !showAttackResult &&
                          confirmDialog == ConfirmDialog.None && !game.IsGameOver;

            DrawMainPanel(
                TopRibbonReferenceRect,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.98f),
                GuardianTheme.GoldDark);

            Rect identity = new Rect(16f, 10f, 264f, 64f);
            DrawInnerNavyPanel(
                identity,
                GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.94f),
                GuardianTheme.GoldDark);
            DrawFittedLabel(new Rect(identity.x + 20f, identity.y + 5f, identity.width - 40f, 33f),
                "대륙의 수호자", headingStyle);
            DrawFittedLabel(new Rect(identity.x + 20f, identity.y + 39f, identity.width - 40f, 19f),
                "내 왕국 · " + game.GetTraitName(human.Trait), tileCompactStyle);

            DrawResourceBar(human);

            Rect phaseCluster = new Rect(1214f, 10f, 420f, 64f);
            DrawInnerNavyPanel(
                phaseCluster,
                GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.94f),
                GuardianTheme.TealMuted);
            bool showActionTimer = state.Phase == GamePhase.Action;
            float phaseTextWidth = showActionTimer ? 196f : phaseCluster.width - 28f;
            DrawFittedLabel(new Rect(phaseCluster.x + 14f, phaseCluster.y + 5f, phaseTextWidth, 28f),
                string.Format("라운드 {0} · {1}", state.RoundNumber, game.GetPhaseLabel()),
                smallStyle);
            DrawFittedLabel(new Rect(phaseCluster.x + 14f, phaseCluster.y + 34f, phaseTextWidth, 23f),
                GetCompactPhaseStatus(state, human), tileCompactStyle);
            if (showActionTimer)
            {
                DrawActionTimer(new Rect(phaseCluster.x + 218f, phaseCluster.y + 5f, 192f, 54f), true);
            }

            Rect utility = new Rect(1646f, 10f, 256f, 64f);
            DrawInnerNavyPanel(
                utility,
                GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.94f),
                GuardianTheme.GoldDark);
            DrawFittedLabel(new Rect(utility.x + 18f, utility.y + 8f, 96f, 23f),
                "명성 " + game.GetVictoryPrestige(human.PlayerId) + "/" + game.PrestigeVictoryTarget,
                tileValueStyle);
            DrawFittedLabel(new Rect(utility.x + 18f, utility.y + 34f, 96f, 20f),
                "승리 목표", tileCompactStyle);
            Rect helpButton = new Rect(utility.x + 122f, utility.y + 8f, 42f, 48f);
            if (GUI.Button(helpButton, GUIContent.none, iconButtonStyle))
            {
                returnToPauseAfterHelp = false;
                SetHelpVisible(true);
            }
            DrawContextIcon(new Rect(helpButton.x + 8f, helpButton.y + 11f, 26f, 26f), ContextIconHelp);
            Rect menuButton = new Rect(utility.x + 172f, utility.y + 8f, 66f, 48f);
            if (GUI.Button(menuButton, GUIContent.none, compactButtonStyle))
            {
                SetPauseMenuVisible(true);
            }
            DrawContextIcon(new Rect(menuButton.x + 6f, menuButton.y + 14f, 20f, 20f), ContextIconMenu);
            GUI.Label(new Rect(menuButton.x + 28f, menuButton.y + 4f, 34f, 40f), "메뉴", tileCompactStyle);

            DrawMapToolbar();
            DrawLeftPanel(human);
            DrawRightPanel();
            DrawBottomBar();
            GUI.enabled = previousEnabled;
        }

        private void DrawCompactGameHud()
        {
            GameState state = game.State;
            PlayerState human = state.Players[0];
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !IsModalOpen;
            DrawMainPanel(new Rect(0f, 0f, CompactReferenceWidth, 144f),
                GuardianTheme.BackgroundDeep, GuardianTheme.GoldDark);

            Rect identity = new Rect(12f, 8f, 250f, 60f);
            DrawInnerNavyPanel(identity, GuardianTheme.Surface, GuardianTheme.GoldDark);
            DrawFittedLabel(new Rect(28f, 12f, 218f, 28f), "대륙의 수호자", headingStyle);
            DrawFittedLabel(new Rect(28f, 40f, 218f, 24f),
                game.GetTraitName(human.Trait) + " · 명성 " +
                game.GetVictoryPrestige(human.PlayerId) + "/" + game.PrestigeVictoryTarget,
                tileCompactStyle);
            DrawCompactResourceBar(new Rect(272f, 8f, 700f, 60f), human);
            Rect phase = new Rect(982f, 8f, 260f, 60f);
            DrawInnerNavyPanel(phase, GuardianTheme.Surface, GuardianTheme.TealMuted);
            DrawFittedLabel(new Rect(994f, 12f, 236f, 26f),
                "라운드 " + state.RoundNumber + " · " + game.GetPhaseLabel(), smallStyle);
            DrawFittedLabel(new Rect(994f, 40f, 236f, 24f),
                GetCompactPhaseStatus(state, human), tileCompactStyle);
            if (GUI.Button(new Rect(1252f, 8f, 76f, 60f), "?", compactButtonStyle))
            {
                returnToPauseAfterHelp = false;
                SetHelpVisible(true);
            }
            if (GUI.Button(new Rect(1336f, 8f, 92f, 60f), "메뉴", compactButtonStyle))
                SetPauseMenuVisible(true);

            DrawCompactMapToolbar(new Rect(12f, 78f, 1416f, 54f));
            DrawSidebarTabs(new Rect(16f, 156f, 352f, 44f));
            Rect sidePanel = new Rect(16f, 212f, 352f, 608f);
            if (compactPanelTab == 0)
            {
                DrawPhasePanel(new Rect(16f, 212f, 352f, 348f), human);
                DrawMiniMapPanel(new Rect(16f, 576f, 352f, 244f));
            }
            else if (compactPanelTab == 1)
                DrawCompactTilePanel(sidePanel);
            else
                DrawSidebarReport(sidePanel);

            DrawCompactBottomBar();
            GUI.enabled = previousEnabled;
        }
        private void DrawCompactBottomBar()
        {
            Rect dock = new Rect(16f, 836f, 1136f, 228f);
            DrawMainPanel(dock, GuardianTheme.BackgroundDeep, GuardianTheme.GoldDark);
            PlayerState player = game.State.Players[0];
            switch (game.State.Phase)
            {
                case GamePhase.Setup: DrawSetupDock(dock); break;
                case GamePhase.Trade: DrawTradeDock(dock); break;
                case GamePhase.Action: DrawActionDock(dock, player); break;
                default: DrawPassivePhaseDock(dock); break;
            }
            DrawCompactNextPhaseControl(new Rect(1168f, 836f, 256f, 228f));
        }
        private void DrawCompactNextPhaseControl(Rect panel)
        {
            DrawTurnPanel(panel);
        }

        private void DrawCompactResourceBar(Rect bar, PlayerState player)
        {
            DrawInnerNavyPanel(bar, GuardianTheme.Surface, GuardianTheme.Border);
            Rect content = new Rect(bar.x + 12f, bar.y + 8f, bar.width - 24f, bar.height - 16f);
            string[] labels = { "목재", "식량", "석재", "철", "지식", "영향력" };
            int[] values = { player.Resources.Wood, player.Resources.Food,
                player.Resources.Stone, player.Resources.Iron, player.Resources.Knowledge,
                player.Influence };
            float width = content.width / values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                Rect cell = new Rect(content.x + i * width, content.y, width, content.height);
                DrawResourceIcon(new Rect(cell.x + 4f, cell.y + 7f, 30f, 30f), i);
                DrawFittedLabel(new Rect(cell.x + 40f, cell.y + 3f, cell.width - 48f, 38f),
                    values[i].ToString(), numberStyle);
                GUI.Label(cell, new GUIContent(string.Empty, labels[i]), GUIStyle.none);
            }
        }
        private void DrawCompactMapToolbar(Rect toolbar)
        {
            DrawResponsiveMapToolbar(toolbar);
        }
        private void DrawCompactTilePanel(Rect panel)
        {
            DrawSelectedTilePanel(panel);
        }
        private void DrawCompactRankingPanel(Rect panel)
        {
            DrawSidebarReport(panel);
        }
        private static string GetCompactPhaseStatus(GameState state, PlayerState player)
        {
            switch (state.Phase)
            {
                case GamePhase.Setup: return "최외곽 시작 지역 선택";
                case GamePhase.Production: return "보유 영토 자원 수령";
                case GamePhase.Trade: return "시장·왕국 간 자원 교환";
                case GamePhase.Action: return "남은 행동 " + player.ActionsRemaining + "회";
                case GamePhase.Combat: return "전투 결과 처리";
                case GamePhase.RoundEnd: return "라운드 결과 정리";
                case GamePhase.Finished: return "게임 종료";
                default: return string.Empty;
            }
        }

        private void DrawResourceBar(PlayerState player)
        {
            Rect bar = new Rect(292f, 10f, 910f, 64f);
            DrawInnerNavyPanel(
                bar,
                GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.94f),
                GuardianTheme.Border);

            Rect content = new Rect(bar.x + 18f, bar.y + 9f, bar.width - 36f, 46f);
            float entryWidth = content.width / 6f;
            float x = content.x;
            DrawResourceEntry(new Rect(x, content.y, entryWidth, content.height),
                "목재", player.Resources.Wood, 0);
            x += entryWidth;
            DrawResourceEntry(new Rect(x, content.y, entryWidth, content.height),
                "식량", player.Resources.Food, 1);
            x += entryWidth;
            DrawResourceEntry(new Rect(x, content.y, entryWidth, content.height),
                "석재", player.Resources.Stone, 2);
            x += entryWidth;
            DrawResourceEntry(new Rect(x, content.y, entryWidth, content.height),
                "철", player.Resources.Iron, 3);
            x += entryWidth;
            DrawResourceEntry(new Rect(x, content.y, entryWidth, content.height),
                "지식", player.Resources.Knowledge, 4);
            x += entryWidth;
            DrawResourceEntry(new Rect(x, content.y, entryWidth, content.height),
                "영향력", player.Influence, 5);
        }

        private void DrawMapToolbar()
        {
            DrawResponsiveMapToolbar(BoardControlsReferenceRect);
            DrawMiniMap();
        }
        private void DrawMiniMap()
        {
            DrawMiniMapPanel(MiniMapReferenceRect);
        }
        private void AdjustCameraZoom(float amount)
        {
            if (worldCamera == null)
            {
                return;
            }

            float aspectScale = GetCameraAspectScale();
            worldCamera.orthographicSize = Mathf.Clamp(
                worldCamera.orthographicSize + amount * aspectScale,
                GetCameraMinimumSize(aspectScale),
                GetCameraMaximumSize(aspectScale));
        }

        private void DrawLeftPanel(PlayerState player)
        {
            DrawPhasePanel(PhaseCardReferenceRect, player);
        }
        private bool HasSelectedOwnArmy(PlayerState player)
        {
            int selectedIndex = game.SelectedTileIndex;
            if (player == null || selectedIndex < 0 || selectedIndex >= game.State.Tiles.Count)
            {
                return false;
            }

            TileVisualData selected = game.GetTileVisual(selectedIndex);
            return selected.UnitCount > 0 && selected.UnitOwnerId == player.PlayerId;
        }

        private static string GetRecruitmentButtonLabel(
            UnitType type,
            bool canRecruit,
            string failureReason,
            ResourceWallet cost)
        {
            string fullName = type == UnitType.Militia ? "민병대" :
                type == UnitType.Archer ? "궁병대" : "기사단";
            if (canRecruit)
            {
                return fullName + "\n" + FormatCompactCost(cost);
            }

            string shortName = type == UnitType.Militia ? "민병" :
                type == UnitType.Archer ? "궁병" : "기사";
            string reason = failureReason ?? string.Empty;
            string availability;
            if (reason.Contains("영향")) availability = shortName + " 영향3";
            else if (reason.Contains("요새")) availability = "요새 모집불가";
            else if (reason.Contains("행동")) availability = shortName + " 행동0";
            else if (reason.Contains("목재") || reason.Contains("식량") || reason.Contains("철") ||
                     reason.Contains("지식") || reason.Contains("자원") || reason.Contains("비용"))
            {
                availability = shortName + " 자원부족";
            }
            else if (type == UnitType.Knight && reason.Contains("도시")) availability = "기사 내도시";
            else if (reason.Contains("정착") || reason.Contains("도시")) availability = shortName + " 정착·도시";
            else if (reason.Contains("소유")) availability = shortName + " 내건물";
            else if (reason.Contains("선택") || reason.Contains("타일")) availability = shortName + " 장소선택";
            else availability = shortName + " 모집불가";

            return availability + "\n" + FormatCompactCost(cost);
        }

        private static string FormatCompactCost(ResourceWallet cost)
        {
            if (cost == null)
            {
                return "비용 없음";
            }

            var parts = new List<string>(5);
            if (cost.Wood > 0) parts.Add("목" + cost.Wood);
            if (cost.Food > 0) parts.Add("식" + cost.Food);
            if (cost.Stone > 0) parts.Add("석" + cost.Stone);
            if (cost.Iron > 0) parts.Add("철" + cost.Iron);
            if (cost.Knowledge > 0) parts.Add("지" + cost.Knowledge);
            return parts.Count > 0 ? string.Join(" · ", parts) : "비용 없음";
        }

        private static string BuildConstructionLabel(string name, ResourceWallet cost,
            string effect, bool validLocation, bool affordable, ResourceWallet wallet)
        {
            string availability = !validLocation
                ? "대상 조건 불일치"
                : !affordable
                    ? "부족 " + GetMissingResourceLabel(wallet, cost)
                    : FormatCompactCost(cost);
            return name + "\n" + effect + "\n" + availability;
        }

        private static string GetMissingResourceLabel(ResourceWallet wallet, ResourceWallet cost)
        {
            if (wallet == null || cost == null) return "자원 확인";
            var missing = new List<string>(5);
            if (wallet.Wood < cost.Wood) missing.Add("목" + (cost.Wood - wallet.Wood));
            if (wallet.Food < cost.Food) missing.Add("식" + (cost.Food - wallet.Food));
            if (wallet.Stone < cost.Stone) missing.Add("석" + (cost.Stone - wallet.Stone));
            if (wallet.Iron < cost.Iron) missing.Add("철" + (cost.Iron - wallet.Iron));
            if (wallet.Knowledge < cost.Knowledge) missing.Add("지" +
                (cost.Knowledge - wallet.Knowledge));
            return missing.Count > 0 ? string.Join(" · ", missing) : "없음";
        }

        private void DrawRightPanel()
        {
            DrawSelectedTilePanel(TileCardReferenceRect);
            DrawSidebarReport(RankingCardReferenceRect);
        }
        private void DrawRankingRow(Rect rect, PlayerRanking ranking)
        {
            string rankLabel = ranking.IsTied ? "공동 " + ranking.Rank + "위" : ranking.Rank + "위";
            string displayName = (ranking.DisplayName ?? string.Empty)
                .Replace(" (플레이어)", string.Empty)
                .Replace(" AI", string.Empty)
                .Trim();
            DrawInnerNavyPanel(rect,
                GuardianTheme.WithAlpha(GuardianTheme.SurfaceRaised, 0.58f),
                GuardianTheme.WithAlpha(GuardianTheme.Border, 0.82f));
            DrawFittedLabel(new Rect(rect.x + 10f, rect.y + 3f,
                rect.width - 108f, rect.height - 6f),
                rankLabel + " · " + displayName, rankingNameStyle);
            DrawFittedLabel(new Rect(rect.xMax - 100f, rect.y + 3f, 86f, rect.height - 6f),
                ranking.Prestige + " / " + game.PrestigeVictoryTarget, rankingScoreStyle);
        }

        private void DrawTileInformationCard(Rect detailRect)
        {
            int selectedIndex = game.SelectedTileIndex;
            int hoveredIndex = GetHoveredInspectionTileIndex();
            bool hasSelectedTile = selectedIndex >= 0 && selectedIndex < game.State.Tiles.Count;
            bool hasHoveredTile = hoveredIndex >= 0 && hoveredIndex < game.State.Tiles.Count;
            if (!hasSelectedTile && !hasHoveredTile)
            {
                DrawInnerNavyPanel(
                    detailRect,
                    GuardianTheme.Surface,
                    GuardianTheme.TealMuted);
                DrawContextIcon(
                    new Rect(detailRect.center.x - 24f, detailRect.y + 92f, 48f, 48f),
                    ContextIconTileInfo);
                GUI.Label(
                    new Rect(detailRect.x + 28f, detailRect.y + 152f,
                        detailRect.width - 56f, 160f),
                    "지도 타일에 마우스를 올리거나\n선택하세요.\n\n" +
                    "자원·생산·시설·주둔군과\n가능한 행동을 여기에 표시합니다.",
                    statusHintStyle);
                return;
            }

            // The approved selected-tile skin already contains the outer parchment body.
            // Keep the procedural parchment as a safe fallback when the optional art is absent.
            if (selectedTilePanelTexture == null)
            {
                DrawParchmentPanel(detailRect);
            }

            bool previewHoveredAttackTarget = hasHoveredTile && game.AwaitingAttackTarget &&
                                              hoveredIndex != selectedIndex &&
                                              game.GetTileVisual(hoveredIndex).IsAttackTarget;
            int inspectedIndex = previewHoveredAttackTarget
                ? hoveredIndex
                : hasSelectedTile ? selectedIndex : hoveredIndex;
            if (inspectedIndex != lastInspectedTileIndex)
            {
                detailScroll = Vector2.zero;
                lastInspectedTileIndex = inspectedIndex;
            }

            TileVisualData data = game.GetTileVisual(inspectedIndex);
            bool isAttackPreview = game.AwaitingAttackTarget &&
                                   inspectedIndex != selectedIndex &&
                                   data.IsAttackTarget;
            // All content remains within the ornamental parchment border.  Tabs keep
            // dense military/action data from competing with the overview at small sizes.
            Rect safeRect = new Rect(
                detailRect.x + 20f,
                detailRect.y + 18f,
                detailRect.width - 40f,
                detailRect.height - 36f);
            float innerX = safeRect.x;
            float innerWidth = safeRect.width;

            string coordinate = string.IsNullOrEmpty(data.CoordinateLabel)
                ? "(" + data.CoordQ + ", " + data.CoordR + ")"
                : data.CoordinateLabel;
            string region = string.IsNullOrEmpty(data.RegionName)
                ? GetRegionDisplayName(data.RegionType)
                : data.RegionName;
            DrawContextIcon(new Rect(innerX, safeRect.y + 2f, 24f, 24f), ContextIconTileInfo);
            DrawFittedLabel(new Rect(innerX + 30f, safeRect.y, innerWidth - 112f, 30f),
                region, parchmentHeaderStyle);
            DrawFittedLabel(new Rect(innerX + innerWidth - 80f, safeRect.y, 80f, 30f),
                coordinate, parchmentCoordinateStyle);

            string[] tabLabels = { "개요", "주둔군", "행동" };
            float tabWidth = (innerWidth - 8f) / 3f;
            for (int i = 0; i < tabLabels.Length; i++)
            {
                GUIStyle tabStyle = tileInfoTab == i ? selectedCompactButtonStyle : compactButtonStyle;
                if (GUI.Button(new Rect(innerX + i * (tabWidth + 4f), safeRect.y + 32f,
                        tabWidth, 40f), tabLabels[i], tabStyle))
                {
                    tileInfoTab = i;
                    detailScroll = Vector2.zero;
                }
            }

            Rect contentRect = new Rect(innerX, safeRect.y + 82f, innerWidth,
                safeRect.height - 82f);
            if (isAttackPreview)
            {
                GUI.Label(new Rect(contentRect.x, contentRect.y, contentRect.width, 28f),
                    "전투 대상", parchmentValueStyle);
                DrawAttackPreviewWarning(new Rect(contentRect.x, contentRect.y + 34f,
                    contentRect.width, contentRect.height - 34f));
                return;
            }

            if (tileInfoTab == (int)TileInfoTab.Overview)
            {
                const float metricGap = 8f;
                float metricWidth = (innerWidth - metricGap) * 0.5f;
                Rect resourceMetric = new Rect(contentRect.x, contentRect.y, metricWidth, 96f);
                Rect defenseMetric = new Rect(resourceMetric.xMax + metricGap, resourceMetric.y,
                    metricWidth, 96f);
                BuildTileResourceSummary(data, out string resourceValue, out string resourceDetail);
                DrawTileMetricCard(resourceMetric, "자원 · 생산", resourceValue, resourceDetail);
                DrawTileMetricCard(defenseMetric, "총 방어", data.TotalDefensePower.ToString(),
                    "병" + data.UnitDefensePower + " · 건" + data.StructureDefensePower +
                    " · 지" + data.TerrainDefensePower);
                DrawTileKeyValueRow(new Rect(innerX, contentRect.y + 104f, innerWidth, 28f),
                    "영토", GetOwnerDisplayName(data.TerritoryOwnerId, data.TerritoryOwnerName));
                string facilitySummary = BuildTileFacilitySummary(data);
                TileState inspectedTile = inspectedIndex >= 0 &&
                                          inspectedIndex < game.State.Tiles.Count
                    ? game.State.Tiles[inspectedIndex]
                    : null;
                if (inspectedTile != null &&
                    inspectedTile.CitySpecialization != CitySpecialization.None)
                {
                    facilitySummary += " · " + GetCitySpecializationLabel(
                        inspectedTile.CitySpecialization);
                }
                DrawTileKeyValueRow(new Rect(innerX, contentRect.y + 136f, innerWidth, 28f),
                    "시설", facilitySummary);
                DrawTileKeyValueRow(new Rect(innerX, contentRect.y + 168f, innerWidth, 28f),
                    "지형", inspectedTile == null ? "정보 없음" :
                    GuardianRules.GetTerrainDisplayName(inspectedTile.Terrain) +
                    " · 이동 " + GuardianRules.GetTerrainMovementCost(inspectedTile,
                        game.State.Config) + " · 방어 +" +
                    GuardianRules.GetTerrainDefenseBonus(inspectedTile, game.State.Config));
                DrawTileKeyValueRow(new Rect(innerX, contentRect.y + 200f, innerWidth, 28f),
                    "병력", data.UnitCount > 0 ? data.UnitCount + "명 · 공 " +
                        data.UnitAttackPower + " / 방 " + data.UnitDefensePower : "없음");
                string productionStatus = data.IsProductionBlocked || data.ProductionBlocksRemaining > 0
                    ? "봉쇄 " + data.ProductionBlocksRemaining + "회 남음"
                    : data.CurrentProductionAmount > 0
                        ? GetResourceDisplayName(data.ResourceType) + " +" + data.CurrentProductionAmount
                        : "생산 없음";
                Rect status = new Rect(innerX, contentRect.y + 240f, innerWidth, 68f);
                DrawParchmentInsetPanel(status);
                DrawFittedLabel(new Rect(status.x + 16f, status.y + 8f, status.width - 32f, 22f),
                    "다음 생산", parchmentCompactStyle);
                DrawFittedLabel(new Rect(status.x + 16f, status.y + 32f, status.width - 32f, 28f),
                    productionStatus, parchmentValueStyle);
                return;
            }

            if (tileInfoTab == (int)TileInfoTab.Army)
            {
                int visibleUnitTypeCount =
                    (data.MilitiaCount > 0 ? 1 : 0) +
                    (data.ArcherCount > 0 ? 1 : 0) +
                    (data.KnightCount > 0 ? 1 : 0);
                float armyHeight = data.UnitCount > 0
                    ? 84f + visibleUnitTypeCount * 48f
                    : 56f;
                DrawTileArmyCard(new Rect(contentRect.x, contentRect.y,
                    contentRect.width, armyHeight), data);
                DrawWrappedLabel(new Rect(contentRect.x, contentRect.y + armyHeight + 12f,
                        contentRect.width, contentRect.height - armyHeight - 12f),
                    data.UnitCount > 0
                        ? "병종별 병력 현황입니다. 이동 수량은 하단에서 선택하세요."
                        : "이 타일에는 주둔 병력이 없습니다. 내 정착지나 도시에서 병력을 모집할 수 있습니다.",
                    parchmentInfoStyle);
                return;
            }

            string interactions = BuildTileInteractionInformation(data);
            if (string.IsNullOrEmpty(interactions))
            {
                detailScroll = Vector2.zero;
                GUI.Label(contentRect, "현재 이 타일에서 실행할 수 있는 행동이 없습니다.",
                    parchmentInfoStyle);
                return;
            }

            float interactionContentWidth = contentRect.width - 20f;
            float interactionHeight = parchmentInfoStyle.CalcHeight(
                new GUIContent(interactions), interactionContentWidth) + 8f;
            detailScroll = GUI.BeginScrollView(contentRect, detailScroll,
                new Rect(0f, 0f, interactionContentWidth,
                    Mathf.Max(contentRect.height, interactionHeight)));
            GUI.Label(new Rect(0f, 0f, interactionContentWidth, interactionHeight),
                interactions, parchmentInfoStyle);
            GUI.EndScrollView();
        }

        private static void BuildTileResourceSummary(
            TileVisualData data,
            out string value,
            out string detail)
        {
            if (!data.HasResource)
            {
                value = "없음";
                detail = "생산 없음";
            }
            else if (data.IsProductionBlocked || data.ProductionBlocksRemaining > 0)
            {
                value = GetResourceDisplayName(data.ResourceType) + " 봉쇄";
                detail = data.ProductionBlocksRemaining + "회 남음";
            }
            else if (data.CurrentProductionAmount > 0)
            {
                value = GetResourceDisplayName(data.ResourceType) + "  +" + data.CurrentProductionAmount;
                detail = "생산 예정";
            }
            else
            {
                value = GetResourceDisplayName(data.ResourceType);
                detail = "다음 생산 없음";
            }
        }

        private static string BuildTileFacilitySummary(TileVisualData data)
        {
            var parts = new List<string>(2);
            if (data.HasRoad)
            {
                string road = "도로";
                if (data.RoadOwnerId >= 0 && data.RoadOwnerId != data.TerritoryOwnerId)
                {
                    road += "(" + GetOwnerShortId(data.RoadOwnerId) + ")";
                }
                parts.Add(road);
            }

            if (data.StructureType == StructureType.None || data.StructureType == StructureType.Road)
            {
                if (parts.Count == 0) parts.Add("없음");
            }
            else
            {
                string structure = string.IsNullOrEmpty(data.StructureName)
                    ? GetStructureDisplayName(data.StructureType)
                    : data.StructureName;
                if (data.StructureOwnerId >= 0 && data.StructureOwnerId != data.TerritoryOwnerId)
                {
                    structure += "(" + GetOwnerShortId(data.StructureOwnerId) + ")";
                }
                parts.Add(structure);
            }

            return string.Join(" · ", parts);
        }

        private void DrawTileMetricCard(Rect rect, string title, string value, string detail)
        {
            DrawParchmentInsetPanel(rect);
            float contentWidth = rect.width - 28f;
            DrawFittedLabel(new Rect(rect.x + 14f, rect.y + 8f, contentWidth, 22f),
                title, parchmentCompactStyle);
            DrawFittedLabel(new Rect(rect.x + 14f, rect.y + 32f, contentWidth, 28f),
                value, parchmentMetricStyle);
            DrawFittedLabel(new Rect(rect.x + 14f, rect.yMax - 28f, contentWidth, 20f),
                detail, parchmentMicroStyle);
        }

        private void DrawTileKeyValueRow(Rect rect, string key, string value)
        {
            DrawFittedLabel(new Rect(rect.x + 8f, rect.y, 46f, rect.height), key,
                parchmentCompactStyle);
            DrawFittedLabel(new Rect(rect.x + 58f, rect.y, rect.width - 66f, rect.height),
                value, parchmentValueStyle);
        }

        private void DrawTileArmyCard(Rect rect, TileVisualData data)
        {
            DrawParchmentInsetPanel(rect);
            if (data.UnitCount <= 0)
            {
                DrawFittedLabel(new Rect(rect.x + 16f, rect.y + 10f,
                    rect.width - 32f, 30f), "주둔군 없음", parchmentValueStyle);
                return;
            }

            float columnWidth = (rect.width - 40f) * 0.5f;
            DrawFittedLabel(new Rect(rect.x + 16f, rect.y + 10f, columnWidth, 30f),
                "주둔군 " + data.UnitCount + "명", parchmentMetricStyle);
            DrawFittedLabel(new Rect(rect.xMax - 16f - columnWidth, rect.y + 10f,
                columnWidth, 30f), "공 " + data.UnitAttackPower + " · 방 " +
                data.UnitDefensePower, parchmentValueRightStyle);
            DrawFittedLabel(new Rect(rect.x + 16f, rect.y + 42f, rect.width - 32f, 26f),
                GetOwnerDisplayName(data.UnitOwnerId, data.UnitOwnerName), parchmentCompactStyle);

            bool isMoveSource = game.AwaitingMoveDestination &&
                                game.MoveSourceTileIndex == data.TileId;
            float rowY = 76f;
            if (data.MilitiaCount > 0)
            {
                DrawTileArmyRow(rect, rowY, "민병대", data.MilitiaCount,
                    data.MilitiaAttackPower, data.MilitiaDefensePower,
                    isMoveSource ? game.PendingMoveMilitiaCount : -1);
                rowY += 48f;
            }
            if (data.ArcherCount > 0)
            {
                DrawTileArmyRow(rect, rowY, "궁병대", data.ArcherCount,
                    data.ArcherAttackPower, data.ArcherDefensePower,
                    isMoveSource ? game.PendingMoveArcherCount : -1);
                rowY += 48f;
            }
            if (data.KnightCount > 0)
            {
                DrawTileArmyRow(rect, rowY, "기사단", data.KnightCount,
                    data.KnightAttackPower, data.KnightDefensePower,
                    isMoveSource ? game.PendingMoveKnightCount : -1);
            }
        }

        private void DrawTileArmyRow(Rect rect, float yOffset, string unitName, int count,
            int attack, int defense, int movingCount)
        {
            float columnWidth = (rect.width - 40f) * 0.5f;
            DrawFittedLabel(new Rect(rect.x + 16f, rect.y + yOffset, columnWidth, 24f),
                unitName + "  " + count + "명", parchmentValueStyle);
            DrawFittedLabel(new Rect(rect.xMax - 16f - columnWidth, rect.y + yOffset,
                columnWidth, 24f), "공 " + attack + " · 방 " + defense,
                parchmentCompactRightStyle);
            if (movingCount >= 0)
                DrawFittedLabel(new Rect(rect.x + 16f, rect.y + yOffset + 24f,
                    rect.width - 32f, 20f), "이동 선택  " + movingCount + "명",
                    parchmentCompactStyle);
        }

        private int GetHoveredInspectionTileIndex()
        {
            if (pointerHoveredTile == null || !pointerHoveredTile.IsHovered ||
                pointerHoveredTile.Id < 0 || pointerHoveredTile.Id >= game.State.Tiles.Count)
            {
                return -1;
            }

            return pointerHoveredTile.Id;
        }

        private void DrawAttackPreviewWarning(Rect viewport)
        {
            Rect warningRect = new Rect(viewport.x, viewport.y, viewport.width, 58f);
            DrawInnerNoticePanel(warningRect, GuardianTheme.Danger);
            DrawContextIcon(
                new Rect(warningRect.x + 10f, warningRect.y + 14f, 30f, 30f),
                ContextIconAttack);

            GUI.Label(new Rect(warningRect.x + 48f, warningRect.y + 5f,
                    warningRect.width - 62f, 23f),
                "공격 대상 미리보기", tileValueStyle);
            GUI.Label(new Rect(warningRect.x + 48f, warningRect.y + 31f,
                    warningRect.width - 62f, 20f),
                "클릭 후 전투 확인 · 행동 2", tileCompactStyle);
        }

        private string BuildTileInteractionInformation(TileVisualData data)
        {
            var interactions = new List<string>(8);
            bool isPendingMoveSource = game.AwaitingMoveDestination &&
                                       game.MoveSourceTileIndex == data.TileId;
            bool isPendingAttackSource = game.AwaitingAttackTarget &&
                                         game.AttackSourceTileIndex == data.TileId;
            if (data.IsSetupCandidate) interactions.Add("초기 배치 후보");
            if (isPendingMoveSource)
            {
                interactions.Add(game.PendingMoveUnitCount <= 0
                    ? "병력 이동 · 하단에서 수량 선택"
                    : "병력 이동 · " + game.PendingMoveUnitCount + "명 선택 · 목적지 선택 중");
            }
            else if (data.CanMoveFrom) interactions.Add("병력 이동");
            if (data.IsMoveDestination)
            {
                interactions.Add("이동 목적지 · 선택 병력 " + game.PendingMoveUnitCount +
                                 "명 이동");
            }
            if (isPendingAttackSource) interactions.Add("왕국 공격 · 대상 선택 중");
            else if (data.CanAttackFrom) interactions.Add("왕국 공격 · 행동 2");
            if (data.IsAttackTarget)
            {
                interactions.Add("공격 대상 · 클릭 후 참가 병력과 결과 확인");
            }
            if (data.IsMercenaryTarget) interactions.Add("용병 약탈 대상");

            int humanPlayerId = game.State.Players != null && game.State.Players.Count > 0
                ? game.State.Players[0].PlayerId
                : 0;
            bool showRecruitment = game.State.Phase == GamePhase.Action &&
                                   !game.AwaitingMoveDestination &&
                                   !game.AwaitingAttackTarget &&
                                   data.StructureOwnerId == humanPlayerId &&
                                   (data.StructureType == StructureType.Settlement ||
                                    data.StructureType == StructureType.City);
            if (showRecruitment)
            {
                bool canMilitia = game.CanRecruit(UnitType.Militia, out string militiaReason);
                bool canArcher = game.CanRecruit(UnitType.Archer, out string archerReason);
                bool canKnight = game.CanRecruit(UnitType.Knight, out string knightReason);
                interactions.Add("모집 · " +
                                 GetRecruitmentAvailability("민병", canMilitia, militiaReason) + " · " +
                                 GetRecruitmentAvailability("궁병", canArcher, archerReason));
                interactions.Add("모집 · " +
                                 GetRecruitmentAvailability("기사", canKnight, knightReason));
            }

            return interactions.Count == 0
                ? string.Empty
                : "• " + string.Join("\n• ", interactions);
        }

        private static string GetRecruitmentAvailability(
            string unitName,
            bool canRecruit,
            string failureReason)
        {
            if (canRecruit)
            {
                return unitName + " 가능";
            }

            string reason = failureReason ?? string.Empty;
            if (reason.Contains("영향")) return unitName + " 영향력 3 필요";
            if (reason.Contains("행동")) return unitName + " 행동 부족";
            if (reason.Contains("비용") || reason.Contains("자원") || reason.Contains("목재") ||
                reason.Contains("식량") || reason.Contains("철") || reason.Contains("지식"))
            {
                return unitName + " 자원 부족";
            }
            return unitName + " 불가";
        }

        private static string GetOwnerDisplayName(int ownerId, string displayName)
        {
            if (ownerId < 0)
            {
                return "중립";
            }

            string shortId = GetOwnerShortId(ownerId);
            if (string.IsNullOrEmpty(displayName))
            {
                return shortId;
            }

            string conciseName = displayName
                .Replace(" (플레이어)", string.Empty)
                .Replace(" AI", string.Empty)
                .Trim();
            return shortId + " · " + conciseName;
        }

        private static string GetOwnerShortId(int ownerId)
        {
            return ownerId < 0 ? "중립" : ownerId == 0 ? "P" : "AI" + ownerId;
        }

        private static string GetRegionDisplayName(RegionType region)
        {
            switch (region)
            {
                case RegionType.Outer: return "외곽 지역";
                case RegionType.Central: return "중앙 지역";
                default: return "개척 지역";
            }
        }

        private static string GetResourceDisplayName(ResourceType resource)
        {
            switch (resource)
            {
                case ResourceType.Wood: return "목재";
                case ResourceType.Food: return "식량";
                case ResourceType.Stone: return "석재";
                case ResourceType.Iron: return "철";
                default: return "지식";
            }
        }

        private static string GetStructureDisplayName(StructureType structure)
        {
            switch (structure)
            {
                case StructureType.Settlement: return "정착지";
                case StructureType.City: return "도시";
                case StructureType.Fortress: return "요새";
                case StructureType.Road: return "도로";
                default: return "없음";
            }
        }

        private static string GetCitySpecializationLabel(CitySpecialization specialization)
        {
            switch (specialization)
            {
                case CitySpecialization.Market: return "시장";
                case CitySpecialization.Barracks: return "병영";
                case CitySpecialization.Academy: return "학술원";
                default: return "일반 도시";
            }
        }

        private float GetLogEntryHeight(string message, float width)
        {
            return Mathf.Max(30f, smallStyle.CalcHeight(new GUIContent("• " + message), width));
        }

        private void DrawBottomBar()
        {
            DrawTerrainLegendDock();

            Rect dock = CommandDockReferenceRect;
            DrawMainPanel(
                dock,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.95f),
                GuardianTheme.GoldDark);

            PlayerState player = game.State.Players[0];
            switch (game.State.Phase)
            {
                case GamePhase.Setup:
                    DrawSetupDock(dock);
                    break;
                case GamePhase.Trade:
                    DrawTradeDock(dock);
                    break;
                case GamePhase.Action:
                    DrawActionDock(dock, player);
                    break;
                default:
                    DrawPassivePhaseDock(dock);
                    break;
            }

            DrawNextPhaseControl();
        }

        private void DrawTerrainLegendDock()
        {
            Rect dock = LegendDockReferenceRect;
            DrawNavyInsetPanel(
                dock,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.94f),
                GuardianTheme.Border);
            GUI.Label(new Rect(dock.x + 14f, dock.y + 9f, dock.width - 28f, 28f),
                "대륙 자원 지도", sectionStyle);
            DrawTileResourceLegend(new Rect(dock.x + 14f, dock.y + 44f,
                dock.width - 28f, dock.height - 56f));
        }

        private void DrawSetupDock(Rect dock)
        {
            bool canConfirm = game.IsStartingTerritoryCandidate(game.SelectedTileIndex);
            GUI.Label(new Rect(dock.x + 18f, dock.y + 10f, dock.width - 36f, 36f),
                "개척지 선택", headingStyle);
            float gap = 16f;
            float contentWidth = dock.width - 36f;
            float confirmWidth = Mathf.Min(310f, contentWidth * 0.28f);
            float infoWidth = (contentWidth - confirmWidth - gap * 2f) * 0.5f;
            float y = dock.y + 60f;
            float height = dock.height - 78f;
            Rect instructions = new Rect(dock.x + 18f, y, infoWidth, height);
            DrawInnerNavyPanel(instructions, GuardianTheme.Surface, GuardianTheme.Border);
            GUI.Label(new Rect(instructions.x + 16f, y + 16f, infoWidth - 32f, height - 32f),
                "1. 금색 외곽 타일 선택\n2. 자원·방어·확장성 확인\n3. 시작 영지 확정",
                smallStyle);
            int hovered = GetHoveredInspectionTileIndex();
            int candidate = game.IsStartingTerritoryCandidate(hovered) ? hovered
                : canConfirm ? game.SelectedTileIndex : -1;
            Rect comparison = new Rect(instructions.xMax + gap, y, infoWidth, height);
            DrawInnerNoticePanel(comparison, GuardianTheme.Gold);
            GUI.Label(new Rect(comparison.x + 16f, y + 14f, infoWidth - 32f, height - 28f),
                candidate >= 0 ? BuildSetupCandidateComparison(candidate)
                    : "외곽 후보를 선택하면\n예상 생산과 방어를 비교합니다.", statusHintStyle);
            if (DrawReadableDockButton(new Rect(comparison.xMax + gap, y,
                    confirmWidth, height), canConfirm ? "선택 지역에서 시작" : "최외곽 타일 선택",
                    canConfirm, primaryButtonStyle))
                game.ConfirmStartingTerritory();
        }

        private void DrawTradeDock(Rect dock)
        {
            GUI.Label(new Rect(dock.x + 18f, dock.y + 10f, 170f, 36f),
                "교역 의회", headingStyle);
            DrawFittedLabel(new Rect(dock.x + 204f, dock.y + 12f, dock.width - 224f, 32f),
                "자원과 상대를 선택한 뒤 시장 또는 왕국과 거래하세요.", tileCompactStyle);
            PlayerState partner = GetSelectedTradePartner();
            float width = (dock.width - 84f) / 5f;
            float y = dock.y + 86f;
            float height = dock.height - 140f;
            string[] labels = { "제공 자원", "요청 자원", "중립 시장", "거래 상대", "왕국 거래" };
            for (int i = 0; i < labels.Length; i++)
                GUI.Label(new Rect(dock.x + 18f + i * (width + 12f), dock.y + 54f,
                    width, 26f), labels[i], tileValueStyle);
            Rect cell = new Rect(dock.x + 18f, y, width, height);
            if (DrawReadableDockButton(cell, game.GetResourceName(game.MarketGive),
                    true, buttonStyle)) game.CycleMarketGive();
            cell.x += width + 12f;
            if (DrawReadableDockButton(cell, game.GetResourceName(game.MarketWant),
                    true, buttonStyle)) game.CycleMarketWant();
            cell.x += width + 12f;
            if (DrawReadableDockButton(cell, game.GetMarketRate() + ":1 시장 교환",
                    true, primaryButtonStyle)) game.ExchangeNeutralMarket();
            cell.x += width + 12f;
            if (DrawReadableDockButton(cell, partner == null ? "상대 없음" :
                    GetCompactKingdomName(partner.DisplayName) + " ↻", true, buttonStyle))
                CycleTradePartner();
            cell.x += width + 12f;
            if (DrawReadableDockButton(cell, partner == null ? "거래 불가" :
                    "1:1 거래 제안\n상대 보유 " + partner.Resources.Get(game.MarketWant),
                    partner != null, primaryButtonStyle))
                ExecuteDirectTrade(partner.PlayerId);
            DrawFittedLabel(new Rect(dock.x + 18f, dock.yMax - 40f, dock.width - 36f, 26f),
                "왕국 거래는 상대의 요청 자원 재고가 있어야 성립합니다.", tileCompactStyle);
        }

        private void DrawActionDock(Rect dock, PlayerState player)
        {
            bool awaitingMoveDestination = game.AwaitingMoveDestination;
            bool awaitingAttackTarget = game.AwaitingAttackTarget;
            bool awaitingTarget = awaitingMoveDestination || awaitingAttackTarget;

            GUI.Label(new Rect(dock.x + 18f, dock.y + 7f, 116f, 36f),
                "행동 명령", sectionStyle);
            actionDockCategory = Mathf.Clamp(actionDockCategory, 0, 3);

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !awaitingTarget;
            float tabY = dock.y + 10f;
            float tabHeight = 42f;
            DrawActionDockTab(new Rect(dock.x + 140f, tabY, 92f, tabHeight), "건설", 0);
            DrawActionDockTab(new Rect(dock.x + 238f, tabY, 92f, tabHeight), "병력", 1);
            DrawActionDockTab(new Rect(dock.x + 336f, tabY, 92f, tabHeight), "전투", 2);
            DrawActionDockTab(new Rect(dock.x + 434f, tabY, 92f, tabHeight), "연구", 3);
            GUI.enabled = previousEnabled;
            GUI.Label(new Rect(dock.x + 546f, dock.y + 11f, 188f, 28f),
                "남은 행동 " + player.ActionsRemaining + "회", smallStyle);

            if (awaitingMoveDestination)
            {
                DrawPendingMoveDock(dock);
                return;
            }

            if (awaitingAttackTarget)
            {
                float targetY = dock.y + 64f;
                Rect status = new Rect(dock.x + 18f, targetY, dock.width - 332f,
                    dock.height - 82f);
                DrawInnerNoticePanel(status, GuardianTheme.Danger);
                DrawContextIcon(
                    new Rect(status.x + 12f, status.center.y - 18f, 36f, 36f),
                    ContextIconAttack);
                GUI.Label(new Rect(status.x + 58f, status.y + 16f, status.width - 76f, 34f),
                    "공격 대상을 선택하세요",
                    tileValueStyle);
                GUI.Label(new Rect(status.x + 58f, status.y + 58f, status.width - 76f, 58f),
                    "금색 출발지 · 빨간 대상 · 대상 선택 후 병력과 예상 결과를 확인",
                    tileCompactStyle);
                if (GUI.Button(new Rect(dock.x + dock.width - 294f, targetY, 272f,
                        dock.height - 82f),
                    "왕국 공격 취소", dangerButtonStyle))
                {
                    game.CancelAttack();
                }
                return;
            }

            bool commandsEnabled = player.ActionsRemaining > 0;
            switch (actionDockCategory)
            {
                case 0:
                    DrawBuildDockCommands(dock, commandsEnabled);
                    break;
                case 1:
                    DrawUnitDockCommands(dock, player, commandsEnabled);
                    break;
                case 2:
                    DrawConflictDockCommands(dock, player);
                    break;
                default:
                    DrawResearchDockCommands(dock, commandsEnabled);
                    break;
            }
        }

        private void DrawPendingMoveDock(Rect dock)
        {
            int selectedCount = game.PendingMoveUnitCount;
            DrawFittedLabel(new Rect(dock.x + 746f, dock.y + 11f, dock.width - 764f, 28f),
                selectedCount <= 0
                    ? "이동할 병력을 고르세요"
                    : selectedCount + "명 선택 · 강조된 목적지 클릭",
                smallStyle);

            float selectorY = dock.y + 64f;
            float selectorHeight = dock.height - 82f;
            Rect selectorArea = new Rect(dock.x + 18f, selectorY,
                dock.width - 332f, selectorHeight);
            const float gap = 8f;
            float cardWidth = (selectorArea.width - gap * 2f) / 3f;
            DrawPendingMoveUnitCard(
                new Rect(selectorArea.x, selectorArea.y, cardWidth, selectorArea.height),
                UnitType.Militia, "민병대", 4);
            DrawPendingMoveUnitCard(
                new Rect(selectorArea.x + cardWidth + gap, selectorArea.y,
                    cardWidth, selectorArea.height),
                UnitType.Archer, "궁병대", 5);
            DrawPendingMoveUnitCard(
                new Rect(selectorArea.x + (cardWidth + gap) * 2f, selectorArea.y,
                    cardWidth, selectorArea.height),
                UnitType.Knight, "기사단", 6);

            Rect controls = new Rect(dock.x + dock.width - 294f, selectorY, 272f,
                selectorHeight);
            if (GUI.Button(new Rect(controls.x, controls.y, 132f, controls.height),
                    "전체 선택", compactButtonStyle))
            {
                game.SelectAllPendingMoveUnits();
            }
            if (GUI.Button(new Rect(controls.x + 140f, controls.y, 132f, controls.height),
                    "이동 취소", dangerButtonStyle))
            {
                game.CancelMove();
            }
        }

        private void DrawPendingMoveUnitCard(Rect rect, UnitType unitType, string unitName,
            int iconIndex)
        {
            int selected = game.GetPendingMoveSelectedCount(unitType);
            int available = game.GetPendingMoveAvailableCount(unitType);
            DrawInnerNavyPanel(rect, GuardianTheme.Surface,
                selected > 0 ? GuardianTheme.Gold : GuardianTheme.TealMuted);
            DrawCommandIcon(new Rect(rect.x + 12f, rect.y + 10f, 30f, 30f), iconIndex);
            DrawFittedLabel(new Rect(rect.x + 50f, rect.y + 10f, rect.width - 64f, 30f),
                unitName + " · 보유 " + available, tileValueStyle);
            float y = rect.yMax - 52f;
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && selected > 0;
            if (GUI.Button(new Rect(rect.x + 12f, y, 40f, 40f),
                    "−", compactButtonStyle)) game.AdjustPendingMoveUnitCount(unitType, -1);
            GUI.enabled = previousEnabled;
            DrawFittedLabel(new Rect(rect.x + 58f, y, rect.width - 116f, 40f),
                selected + " / " + available, centeredStyle);
            GUI.enabled = previousEnabled && selected < available;
            if (GUI.Button(new Rect(rect.xMax - 52f, y, 40f, 40f),
                    "+", compactButtonStyle)) game.AdjustPendingMoveUnitCount(unitType, 1);
            GUI.enabled = previousEnabled;
        }

        private void DrawActionDockTab(Rect rect, string label, int category)
        {
            bool selected = actionDockCategory == category;
            GUIStyle tabStyle = selected ? selectedCompactButtonStyle : compactButtonStyle;
            if (GUI.Button(rect, label, tabStyle))
            {
                actionDockCategory = category;
            }
        }

        private void DrawBuildDockCommands(Rect dock, bool commandsEnabled)
        {
            Rect[] slots = GetActionDockCommandSlots(dock);
            GameConfig config = game.State.Config;
            PlayerState player = game.State.Players[0];
            bool hasTile = game.SelectedTileIndex >= 0 &&
                           game.SelectedTileIndex < game.State.Tiles.Count;
            TileVisualData selected = hasTile
                ? game.GetTileVisual(game.SelectedTileIndex)
                : default;
            TileState selectedState = hasTile
                ? game.State.Tiles[game.SelectedTileIndex]
                : null;
            if (selectedState != null && selectedState.Structure == StructureType.City &&
                selectedState.StructureOwnerId == player.PlayerId &&
                selectedState.CitySpecialization == CitySpecialization.None)
            {
                DrawCitySpecializationCommands(dock);
                return;
            }
            bool roadLocation = hasTile && selected.RoadOwnerId < 0 &&
                                selected.StructureOwnerId < 0;
            bool settlementLocation = hasTile && selected.RoadOwnerId == player.PlayerId &&
                                      selected.StructureType == StructureType.None;
            bool cityLocation = hasTile && selected.StructureOwnerId == player.PlayerId &&
                                selected.StructureType == StructureType.Settlement;
            bool fortressLocation = settlementLocation;
            bool roadAffordable = player.Resources.CanAfford(config.RoadCost);
            bool settlementAffordable = player.Resources.CanAfford(config.SettlementCost);
            bool cityAffordable = player.Resources.CanAfford(config.CityCost);
            bool fortressAffordable = player.Resources.CanAfford(config.FortressCost);

            DrawDockCommandButton(slots[0], BuildConstructionLabel("도로 건설", config.RoadCost,
                    "생산 +1 · 이동비 감소", roadLocation, roadAffordable, player.Resources),
                PrototypeCommand.BuildRoad,
                commandsEnabled && roadLocation && roadAffordable, commandButtonStyle);
            DrawDockCommandButton(slots[1], BuildConstructionLabel("정착지 건설",
                    config.SettlementCost, "생산 +1 · 방어 +1", settlementLocation,
                    settlementAffordable, player.Resources),
                PrototypeCommand.BuildSettlement,
                commandsEnabled && settlementLocation && settlementAffordable, commandButtonStyle);
            DrawDockCommandButton(slots[2], BuildConstructionLabel("도시 승급", config.CityCost,
                    "생산 2 · 방어 +2 · 전문화", cityLocation, cityAffordable,
                    player.Resources),
                PrototypeCommand.UpgradeCity,
                commandsEnabled && cityLocation && cityAffordable, commandButtonStyle);
            DrawDockCommandButton(slots[3], BuildConstructionLabel("요새 건설",
                    config.FortressCost, "방어 +4 · 약탈 저지", fortressLocation,
                    fortressAffordable, player.Resources),
                PrototypeCommand.BuildFortress,
                commandsEnabled && fortressLocation && fortressAffordable, commandButtonStyle);
            string context = !hasTile ? "먼저 지도 타일을 선택하세요." :
                !roadAffordable ? "도로 부족: " + GetMissingResourceLabel(player.Resources, config.RoadCost) :
                !settlementAffordable ? "정착지 부족: " + GetMissingResourceLabel(player.Resources, config.SettlementCost) :
                !cityAffordable ? "도시 부족: " + GetMissingResourceLabel(player.Resources, config.CityCost) :
                !fortressAffordable ? "요새 부족: " + GetMissingResourceLabel(player.Resources, config.FortressCost) :
                "버튼의 효과와 비용을 비교하고 건설하세요.";
            DrawDockContext(dock, "건설 효과 미리보기", context,
                GuardianTheme.Teal);
        }

        private void DrawCitySpecializationCommands(Rect dock)
        {
            Rect[] slots = GetActionDockCommandSlots(dock);
            CitySpecialization[] choices =
            {
                CitySpecialization.Market,
                CitySpecialization.Barracks,
                CitySpecialization.Academy,
            };
            string[] labels =
            {
                "시장 전문화\n교환 비율 개선",
                "병영 전문화\n모집 철 비용 -1",
                "학술원 전문화\n연구 지식 비용 -1",
            };
            for (int i = 0; i < choices.Length; i++)
            {
                bool canSpecialize = game.CanSpecializeSelectedCity(choices[i],
                    out string failureReason);
                string label = canSpecialize ? labels[i] : labels[i] + "\n" + failureReason;
                if (DrawReadableDockButton(slots[i], label, canSpecialize,
                        primaryCommandButtonStyle))
                {
                    if (game.SpecializeSelectedCity(choices[i]))
                    {
                        GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
                    }
                }
            }
            DrawInnerNavyPanel(slots[3],
                GuardianTheme.WithAlpha(GuardianTheme.ResourceMana, 0.10f),
                GuardianTheme.WithAlpha(GuardianTheme.ResourceMana, 0.62f));
            GUI.Label(new Rect(slots[3].x + 12f, slots[3].y + 6f,
                    slots[3].width - 24f, slots[3].height - 12f),
                "도시 전문화는 영구적입니다.\n왕국 전략에 맞춰 선택하세요.", centeredStyle);
            DrawDockContext(dock, "도시 전문화", "시장 · 병영 · 학술원 중 하나를 선택합니다.",
                GuardianTheme.ResourceMana);
        }

        private void DrawUnitDockCommands(Rect dock, PlayerState player, bool commandsEnabled)
        {
            Rect[] slots = GetActionDockCommandSlots(dock);
            bool canRecruitMilitia = game.CanRecruit(UnitType.Militia, out string militiaReason);
            bool canRecruitArcher = game.CanRecruit(UnitType.Archer, out string archerReason);
            bool canRecruitKnight = game.CanRecruit(UnitType.Knight, out string knightReason);
            bool canMove = game.CanMoveFromSelectedTile;
            string moveLabel = player.ActionsRemaining <= 0
                ? "이동 행동 0"
                : HasSelectedOwnArmy(player) && !canMove ? "이동 불가" : "병력 이동";

            DrawDockCommandButton(slots[0],
                GetRecruitmentButtonLabel(UnitType.Militia, canRecruitMilitia, militiaReason,
                    game.GetRecruitmentCost(UnitType.Militia)),
                PrototypeCommand.RecruitMilitia, commandsEnabled && canRecruitMilitia, commandButtonStyle);
            DrawDockCommandButton(slots[1],
                GetRecruitmentButtonLabel(UnitType.Archer, canRecruitArcher, archerReason,
                    game.GetRecruitmentCost(UnitType.Archer)),
                PrototypeCommand.RecruitArcher, commandsEnabled && canRecruitArcher, commandButtonStyle);
            DrawDockCommandButton(slots[2],
                GetRecruitmentButtonLabel(UnitType.Knight, canRecruitKnight, knightReason,
                    game.GetRecruitmentCost(UnitType.Knight)),
                PrototypeCommand.RecruitKnight, commandsEnabled && canRecruitKnight, commandButtonStyle);
            DrawDockCommandButton(slots[3], moveLabel, PrototypeCommand.MoveUnits,
                commandsEnabled && canMove, commandButtonStyle);
            DrawDockContext(dock, "주둔지 선택", "모집은 정착지·도시, 이동은 내 병력이 필요합니다.",
                GuardianTheme.Gold);
        }

        private void DrawConflictDockCommands(Rect dock, PlayerState player)
        {
            Rect[] slots = GetActionDockCommandSlots(dock);
            bool canAttack = game.CanAttackFromSelectedTile;
            bool selectedOwnArmy = HasSelectedOwnArmy(player);
            string attackLabel = player.ActionsRemaining < GuardianRules.KingdomAttackActionCost
                ? "공격 · 행동 2"
                : canAttack ? "왕국 공격 · 행동 2" : selectedOwnArmy ? "공격 불가" : "공격 출발지 선택";

            if (DrawReadableDockButton(
                    slots[0], attackLabel, canAttack, dangerCommandButtonStyle, 8))
            {
                game.ExecuteCommand(PrototypeCommand.AttackKingdom);
            }

            bool canHireMercenaries = game.CanHireMercenaries;
            bool selectedMercenaryTarget = game.IsMercenaryTarget(game.SelectedTileIndex);
            bool refreshesFullBlockade = selectedMercenaryTarget &&
                                         game.GetProductionBlocksRemaining(game.SelectedTileIndex) >= 2;
            string mercenaryLabel = selectedMercenaryTarget
                ? player.Resources.Iron < 3 ? "용병 · 철 3 필요"
                    : player.ActionsRemaining <= 0 ? "용병 · 행동 0"
                    : refreshesFullBlockade ? "재약탈 · 봉쇄 2" : "용병 약탈 · 철 3"
                : "약탈 대상 선택";
            if (DrawReadableDockButton(
                slots[1], mercenaryLabel, canHireMercenaries, dangerCommandButtonStyle, 9))
            {
                game.HireMercenariesOnSelectedTile();
            }

            DrawInnerNavyPanel(
                slots[2],
                GuardianTheme.WithAlpha(GuardianTheme.Danger, 0.10f),
                GuardianTheme.WithAlpha(GuardianTheme.Danger, 0.64f));
            DrawCommandIcon(new Rect(slots[2].x + 12f, slots[2].y + 18f, 34f, 34f), 8);
            GUI.Label(new Rect(slots[2].x + 52f, slots[2].y + 6f,
                    slots[2].width - 62f, slots[2].height - 12f),
                "공격\n행동 2 소모", centeredStyle);
            DrawInnerNavyPanel(
                slots[3],
                GuardianTheme.WithAlpha(GuardianTheme.Gold, 0.10f),
                GuardianTheme.WithAlpha(GuardianTheme.Gold, 0.64f));
            DrawCommandIcon(new Rect(slots[3].x + 12f, slots[3].y + 18f, 34f, 34f), 9);
            GUI.Label(new Rect(slots[3].x + 52f, slots[3].y + 6f,
                    slots[3].width - 62f, slots[3].height - 12f),
                "용병\n철 3 · 행동 1", centeredStyle);
            DrawDockContext(dock, "상대 영토 선택", "공격은 점령, 용병은 자원 약탈과 생산 봉쇄입니다.",
                GuardianTheme.Danger);
        }

        private void DrawResearchDockCommands(Rect dock, bool commandsEnabled)
        {
            Rect[] slots = GetActionDockCommandSlots(dock);
            PlayerState human = game.State.Players[0];
            Rect researchButton = new Rect(slots[0].x, slots[0].y,
                slots[1].xMax - slots[0].x, slots[0].height);
            if (DrawReadableDockButton(researchButton,
                    "기술 연구 · 지식 " + game.State.Config.TechnologyCost.Knowledge +
                    "\n경제 · 군사 · 방어 중 선택",
                    commandsEnabled, primaryCommandButtonStyle, 10))
            {
                showResearchPicker = true;
                researchBranch = Mathf.Clamp(researchBranch, 0, 2);
                GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
            }
            Rect detail = new Rect(slots[2].x, slots[2].y,
                slots[3].xMax - slots[2].x, slots[2].height);
            DrawInnerNavyPanel(
                detail,
                GuardianTheme.WithAlpha(GuardianTheme.ResourceMana, 0.12f),
                GuardianTheme.WithAlpha(GuardianTheme.ResourceMana, 0.72f));
            GUI.Label(new Rect(detail.x + 16f, detail.y + 8f, detail.width - 32f, detail.height - 16f),
                "연구 완료 " + human.TechnologiesResearched + "개\n" +
                "경제는 생산, 군사는 공격, 방어는 요새 운영을 강화합니다.", centeredStyle);
            DrawDockContext(dock, "연구 준비", "필요 자원이 부족하면 실행 이유가 안내됩니다.",
                GuardianTheme.ResourceMana);
        }

        private Rect[] GetActionDockCommandSlots(Rect dock)
        {
            const float gap = 12f;
            float width = (dock.width - 36f - gap * 3f) / 4f;
            float y = dock.y + 64f;
            float height = dock.height - 116f;
            return new[]
            {
                new Rect(dock.x + 18f, y, width, height),
                new Rect(dock.x + 18f + width + gap, y, width, height),
                new Rect(dock.x + 18f + (width + gap) * 2f, y, width, height),
                new Rect(dock.x + 18f + (width + gap) * 3f, y, width, height),
            };
        }

        private void DrawDockCommandButton(
            Rect rect,
            string label,
            PrototypeCommand command,
            bool enabled,
            GUIStyle style)
        {
            if (DrawReadableDockButton(rect, label, enabled, style, GetCommandIconIndex(command)))
            {
                game.ExecuteCommand(command);
            }
        }

        private bool DrawReadableDockButton(
            Rect rect, string label, bool enabled, GUIStyle style, int iconIndex = -1)
        {
            bool previousEnabled = GUI.enabled;
            bool canClick = previousEnabled && enabled;
            GUI.enabled = canClick;
            bool clicked = GUI.Button(rect, new GUIContent(string.Empty, label), style);
            GUI.enabled = previousEnabled;
            float iconWidth = iconIndex >= 0 ? 42f : 0f;
            if (iconIndex >= 0)
                DrawCommandIcon(new Rect(rect.x + 16f, rect.center.y - 20f, 40f, 40f), iconIndex);
            Rect text = new Rect(rect.x + 16f + iconWidth, rect.y + 14f,
                rect.width - 32f - iconWidth, rect.height - 28f);
            GUIStyle textStyle = new GUIStyle(canClick ? centeredStyle : disabledButtonLabelStyle)
            {
                padding = new RectOffset(),
                wordWrap = true,
            };
            if (canClick) textStyle.normal.textColor = style.normal.textColor;
            GUIContent content = new GUIContent(label, label);
            while (textStyle.fontSize > 14 && textStyle.CalcHeight(content, text.width) > text.height)
                textStyle.fontSize--;
            GUI.Label(text, content, textStyle);
            return clicked && canClick;
        }

        private static int GetCommandIconIndex(PrototypeCommand command)
        {
            switch (command)
            {
                case PrototypeCommand.BuildRoad: return 0;
                case PrototypeCommand.BuildSettlement: return 1;
                case PrototypeCommand.UpgradeCity: return 2;
                case PrototypeCommand.BuildFortress: return 3;
                case PrototypeCommand.RecruitMilitia: return 4;
                case PrototypeCommand.RecruitArcher: return 5;
                case PrototypeCommand.RecruitKnight: return 6;
                case PrototypeCommand.MoveUnits: return 7;
                case PrototypeCommand.AttackKingdom: return 8;
                case PrototypeCommand.HireMercenaries: return 9;
                case PrototypeCommand.ResearchTechnology: return 10;
                default: return -1;
            }
        }

        private void DrawDockContext(Rect dock, string title, string detail, Color accent)
        {
            Rect context = new Rect(dock.x + 18f, dock.yMax - 42f, dock.width - 36f, 28f);
            DrawContextIcon(new Rect(context.x, context.y + 2f, 24f, 24f), ContextIconTileInfo);
            DrawFittedLabel(new Rect(context.x + 34f, context.y, context.width - 34f, context.height),
                title + " · " + detail, tileCompactStyle);
        }

        private void DrawPassivePhaseDock(Rect dock)
        {
            GUI.Label(new Rect(dock.x + 18f, dock.y + 10f, 260f, 36f),
                game.GetPhaseLabel(), headingStyle);
            DrawFittedLabel(new Rect(dock.x + 290f, dock.y + 14f, dock.width - 310f, 28f),
                "지도와 선택 타일에서 이번 단계의 결과를 확인하세요.", tileCompactStyle);
            Rect summary = new Rect(dock.x + 18f, dock.y + 60f, dock.width - 36f,
                dock.height - 78f);
            DrawInnerNavyPanel(summary, GuardianTheme.Surface, GuardianTheme.Border);
            GUI.Label(new Rect(summary.x + 18f, summary.y + 14f,
                summary.width - 36f, summary.height - 28f), game.GetPhaseLongDescription(), smallStyle);
        }

        private void DrawNextPhaseControl()
        {
            DrawTurnPanel(NextPhaseReferenceRect);
        }

        private void DrawTileResourceLegend(Rect rect)
        {
            const float gap = 8f;
            float itemWidth = (rect.width - gap) * 0.5f;
            float rowHeight = rect.height / 3f;
            DrawTileResourceLegendItem(
                new Rect(rect.x, rect.y, itemWidth, rowHeight),
                "숲→목재");
            DrawTileResourceLegendItem(
                new Rect(rect.x + itemWidth + gap, rect.y, itemWidth, rowHeight),
                "평야→식량");
            DrawTileResourceLegendItem(
                new Rect(rect.x, rect.y + rowHeight, itemWidth, rowHeight),
                "산지→석재");
            DrawTileResourceLegendItem(
                new Rect(rect.x + itemWidth + gap, rect.y + rowHeight, itemWidth, rowHeight),
                "광산→철");
            DrawTileResourceLegendItem(
                new Rect(rect.x, rect.y + rowHeight * 2f, itemWidth, rowHeight),
                "유적→지식");
            DrawTileResourceLegendItem(
                new Rect(rect.x + itemWidth + gap, rect.y + rowHeight * 2f, itemWidth, rowHeight),
                "영토링 · 도로선");
        }

        private void DrawTileResourceLegendItem(Rect rect, string label)
        {
            DrawFittedLabel(rect, label, smallStyle);
        }

        private void DrawHelpOverlay()
        {
            DrawTabbedHelpOverlay();
            return;

#pragma warning disable CS0162
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight), new Color(0f, 0f, 0f, 0.78f));
            Rect card = new Rect(340f, 110f, 1240f, 850f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Teal);
            DrawContextIcon(new Rect(card.x + 70f, card.y + 26f, 46f, 46f), ContextIconHelp);
            GUI.Label(new Rect(card.x + 128f, card.y + 14f, card.width - 198f, 64f),
                "게임 플레이 안내", titleStyle);

            string help =
                "목표\n" +
                "매 라운드 정산이 끝났을 때 명성 20점 이상인 왕국 중 최고 명성 왕국이 승리합니다. 20점 이상 최고점이 같으면 해당 왕국들이 공동 승리합니다. 모든 왕국이 20점 미만이면 다음 라운드가 이어집니다. HUD의 '명성 X/20'과 왕국 순위에서 진행 상황을 확인하세요. 라운드 번호는 진행 경과를 나타냅니다.\n\n" +
                "초기 배치\n" +
                "새 게임을 시작하면 지도 중심에서 가장 먼 금색 테두리 외곽 자원 타일 중 하나를 선택하고 '선택 지역에서 시작'을 눌러 확정합니다. 내 왕국이 배치된 뒤 AI 왕국은 남은 시작 영토에 자동 배치되고 첫 생산이 진행됩니다. 매 새 게임마다 자원 위치가 새로 섞입니다.\n\n" +
                "라운드\n" +
                "생산 → 교역 → 행동 → 정산 순서입니다. 매 라운드 시작에 도로 또는 건물로 소유한 자원 타일이 자동 생산합니다. 도로·정착지·요새는 1개, 도시는 2개를 생산합니다. 행동 단계 제한시간은 60초이며, 도움말을 열거나 게임 창의 포커스가 해제되면 시간이 멈춥니다.\n\n" +
                "지도 자원 표시\n" +
                "보드에는 글자를 얹지 않고 지형 그림 자체로 목재·식량·석재·철·지식을 구분합니다. 안쪽 색 링은 영토, 황금색 연결선은 도로, 집·건물군·성벽 실루엣은 정착지·도시·요새, 소유자색 원형 받침 위 체스말은 병력을 뜻합니다. 같은 타일에 여러 병종이 있으면 민병대·궁병대·기사단이 왼쪽부터 각각 표시되고, 각 말의 작은 숫자는 해당 병종 수량입니다. 보라색 X는 생산 봉쇄입니다. 마우스를 올리거나 타일을 선택하면 정확한 자원·생산량·소유권·시설·병종 구성이 오른쪽 카드에 표시됩니다.\n\n" +
                "지도 조작\n" +
                "육각 타일을 클릭해 선택합니다. 행동 단계에는 도로망을 연결하고 건물과 병력을 배치할 수 있습니다. WASD/방향키와 마우스 가운데 버튼으로 지도를 이동하고 휠로 확대합니다.\n\n" +
                "병력 이동\n" +
                "내 병력이 있는 타일을 선택하고 '병력 이동'을 누른 뒤 하단에서 민병대·궁병대·기사단의 이동 수량을 -/+로 정합니다. 1명만 골라 개별 이동하거나 여러 병종을 묶어 이동할 수 있고, 선택하지 않은 병력은 출발지에 남습니다. 선택한 전원이 갈 수 있는 목적지만 강조되며, 청록색은 1칸, 주황색은 기사단만 선택했을 때 가능한 2칸입니다. 일반 이동은 상대 병력이 없는 중립 또는 내 영토로만 할 수 있으며 상대 타일에는 '왕국 공격'을 사용해야 합니다. 이동 한 번은 수량과 관계없이 행동 1회를 사용하고, '전체 선택'과 '이동 취소'를 사용할 수 있습니다.\n\n" +
                "병력 모집\n" +
                "민병대와 궁병대는 내가 소유한 정착지 또는 도시에서만 모집할 수 있습니다. 기사단은 내가 소유한 도시에서만 모집할 수 있고 영향력 3 이상이 필요합니다. 요새에서는 어떤 병력도 모집할 수 없습니다. 민병대 비용은 식량 2·철 1, 궁병대 비용은 목재 1·식량 2·철 1, 기사단 비용은 식량 2·철 3·지식 1이며 모집마다 행동 1회를 사용합니다. 군사 왕국은 모든 병력 모집의 철 비용이 1 감소합니다. 선택 지역 상세와 비활성 버튼 문구에서 현재 모집 조건을 확인하세요.\n\n" +
                "왕국 공격\n" +
                "내 병력 타일을 선택하고 '왕국 공격'을 누른 뒤 빨간 테두리의 다른 왕국 영토 또는 중립의 상대 병력 타일을 클릭합니다. 금색은 공격 출발지이며, 병력 소유자는 체스말의 원형 받침 색으로 구분합니다. 각 병종 말의 작은 숫자는 해당 병종 수량이며 정확한 공격·방어 수치는 타일 정보 카드에서 확인합니다. '왕국 공격 취소'는 행동을 소모하지 않습니다. 공격은 행동 2회를 사용하므로 행동이 2회 이상 남아 있어야 하며, 민병대·궁병대는 1칸, 기사단은 2칸까지 참가합니다. 혼합 병력이 2칸을 공격하면 기사단만 참가하고 나머지는 출발지에 남습니다. 공격력이 방어 병력의 방어력+건물 보너스(정착지 1, 도시 2, 요새 4)+지형 보너스(외곽 0, 개척 1, 중앙 2)보다 큰 경우에만 우세하며, 동률은 방어자 승리입니다. 양쪽 피해를 적용한 뒤 생존 공격군이 있으면 대상으로 이동하고 도로·건물을 점령하지만, 공격력이 우세해도 반격 후 생존 공격군이 0이면 상호 전멸로 처리되어 진격·점령하지 않습니다. 공격 실패 시 생존 공격군은 출발지에 남습니다. 현재 병력 유지비는 없습니다.\n\n" +
                "용병 약탈\n" +
                "행동 단계에 보라색 테두리로 표시된 다른 왕국 소유 타일을 선택하고 '용병 고용·약탈'을 누릅니다. 철 3과 행동 1회를 사용해 상대가 1개 이상 가진 자원 종류 중 하나를 균등하게 무작위 선택해 1개를 빼앗고, 해당 타일의 다음 2회 생산을 막습니다. 상대에게 자원이 없으면 이전되는 자원은 없지만 생산 봉쇄는 적용됩니다. 같은 타일을 다시 약탈하면 약탈은 다시 실행되지만 남은 봉쇄는 합산되지 않고 2회로 갱신됩니다. 봉쇄 타일에는 보라색 X가 표시되며 정확한 남은 횟수는 오른쪽 타일 정보에서 확인합니다. 생산 단계가 지날 때마다 1씩 줄어듭니다.\n\n" +
                "영토 개발\n" +
                "도로는 자원 타일을 생산망에 연결하고, 정착지와 도시는 생산 기반을 강화합니다. 정착지·도시·요새는 왕국 공격에서 각각 1·2·4의 건물 방어 보너스를 제공합니다.\n\n" +
                "현재 범위\n" +
                "영토 확장, 생산, 교역, 건설, 병력 이동, 왕국 공격·점령, 용병의 경제 약탈과 라운드 정산 후 명성 20점 승리를 오프라인 게임으로 구현했습니다. 실제 온라인 동기화는 다음 단계입니다.";

            Rect helpFrame = new Rect(card.x + 70f, card.y + 120f, card.width - 140f, 610f);
            DrawParchmentPanel(helpFrame);
            Rect helpViewport = new Rect(
                helpFrame.x + 34f,
                helpFrame.y + 26f,
                helpFrame.width - 68f,
                helpFrame.height - 52f);
            float helpContentWidth = helpViewport.width - 30f;
            float helpContentHeight = Mathf.Max(
                helpViewport.height,
                parchmentInfoStyle.CalcHeight(new GUIContent(help), helpContentWidth) + 12f);
            helpScroll = GUI.BeginScrollView(
                helpViewport,
                helpScroll,
                new Rect(0f, 0f, helpContentWidth, helpContentHeight));
            GUI.Label(new Rect(0f, 0f, helpContentWidth, helpContentHeight), help, parchmentInfoStyle);
            GUI.EndScrollView();
            if (GUI.Button(new Rect(card.x + card.width - 270f, card.y + card.height - 82f, 200f, 52f),
                "닫기 (Esc)", primaryButtonStyle))
            {
                SetHelpVisible(false);
            }
#pragma warning restore CS0162
        }

        private void DrawTabbedHelpOverlay()
        {
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.80f));
            Rect card = new Rect(260f, 74f, 1400f, 932f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Teal);
            DrawContextIcon(new Rect(card.x + 54f, card.y + 22f, 46f, 46f), ContextIconHelp);
            GUI.Label(new Rect(card.x + 114f, card.y + 10f, 760f, 64f),
                "게임 플레이 안내", titleStyle);

            bool tutorialEnabled = GuardianPlayerSettings.TutorialEnabled;
            string[] tabs = tutorialEnabled
                ? new[] { "빠른 시작", "라운드", "지도·생산", "건설·연구", "병력·전투", "교역·약탈" }
                : new[] { "라운드", "지도·생산", "건설·연구", "병력·전투", "교역·약탈" };
            if (!tutorialEnabled && helpTab == 0) helpTab = 1;
            float tabWidth = (card.width - 108f - (tabs.Length - 1) * 8f) / tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                int tabId = tutorialEnabled ? i : i + 1;
                GUIStyle style = helpTab == tabId ? selectedCompactButtonStyle : compactButtonStyle;
                if (GUI.Button(new Rect(card.x + 54f + i * (tabWidth + 8f), card.y + 84f,
                        tabWidth, 46f), tabs[i], style))
                {
                    helpTab = tabId;
                    tutorialStep = 0;
                    helpScroll = Vector2.zero;
                }
            }

            Rect frame = new Rect(card.x + 54f, card.y + 150f, card.width - 108f, 660f);
            DrawParchmentPanel(frame);
            Rect viewport = new Rect(frame.x + 34f, frame.y + 30f,
                frame.width - 68f, frame.height - 60f);

            if (helpTab == 0)
            {
                DrawTutorialSteps(viewport);
            }
            else
            {
                string content = GetHelpTabContent(helpTab);
                float contentWidth = viewport.width - 28f;
                float contentHeight = Mathf.Max(viewport.height,
                    parchmentInfoStyle.CalcHeight(new GUIContent(content), contentWidth) + 16f);
                helpScroll = GUI.BeginScrollView(viewport, helpScroll,
                    new Rect(0f, 0f, contentWidth, contentHeight));
                GUI.Label(new Rect(0f, 0f, contentWidth, contentHeight),
                    content, parchmentInfoStyle);
                GUI.EndScrollView();
            }

            GUI.Label(new Rect(card.x + 58f, card.y + 832f, card.width - 380f, 42f),
                "상황별 도움말 · Esc로 닫기 · 도움말을 보는 동안 행동 시간 정지",
                mutedStyle);
            if (GUI.Button(new Rect(card.x + card.width - 270f, card.y + 828f, 212f, 58f),
                    "닫기 (Esc)", primaryButtonStyle))
            {
                SetHelpVisible(false);
            }
        }

        private void DrawTutorialSteps(Rect viewport)
        {
            string[] titles =
            {
                "1. 외곽에서 시작 영지 선택",
                "2. 생산과 지도 렌즈 확인",
                "3. 도로·도시로 영토 개발",
                "4. 병력 이동과 공격 준비",
                "5. 명성 20점으로 승리",
            };
            string[] details =
            {
                "금색 외곽 후보를 클릭하고 우측 타일 카드의 자원·방어를 비교한 뒤 하단에서 확정하세요.",
                "보유한 도로·정착지·요새는 매 라운드 자원 1개, 도시는 2개를 생산합니다. 지도 상단 렌즈로 자원·영토·군사·생산 정보를 바꿔 보세요.",
                "행동 단계에서 내 타일을 고른 뒤 건설 탭을 사용합니다. 도로는 생산망과 이동을 연결하고 도시와 요새는 생산·방어를 강화합니다.",
                "병력 탭에서 이동 수량을 병종별로 정합니다. 전투 탭에서 출발지와 빨간 대상을 고르면 예상 전투 결과를 확인한 후 확정할 수 있습니다.",
                "도시·요새·기술·목표에서 명성을 확보하세요. 라운드 정산 후 명성 20점 이상 최고 왕국이 승리하며 라운드 제한은 없습니다.",
            };
            tutorialStep = Mathf.Clamp(tutorialStep, 0, titles.Length - 1);
            GUI.Label(new Rect(viewport.x + 18f, viewport.y + 24f,
                viewport.width - 36f, 48f), titles[tutorialStep], parchmentMetricStyle);
            GUI.Label(new Rect(viewport.x + 18f, viewport.y + 92f,
                viewport.width - 36f, 210f), details[tutorialStep], parchmentInfoStyle);
            GUI.Label(new Rect(viewport.x + 18f, viewport.y + 318f,
                viewport.width - 36f, 70f),
                "진행 " + (tutorialStep + 1) + " / " + titles.Length +
                "  ·  언제든 도움말의 다른 탭에서 세부 규칙을 확인할 수 있습니다.",
                parchmentCenteredStyle);

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && tutorialStep > 0;
            if (GUI.Button(new Rect(viewport.x + 18f, viewport.yMax - 78f, 210f, 56f),
                    "← 이전", buttonStyle))
            {
                tutorialStep--;
            }
            GUI.enabled = previousEnabled && tutorialStep < titles.Length - 1;
            if (GUI.Button(new Rect(viewport.xMax - 228f, viewport.yMax - 78f, 210f, 56f),
                    "다음 →", primaryButtonStyle))
            {
                tutorialStep++;
            }
            GUI.enabled = previousEnabled;
        }

        private static string GetHelpTabContent(int tab)
        {
            switch (tab)
            {
                case 1:
                    return "라운드 흐름\n\n생산 → 교역 → 행동 → 정산 순서입니다. 행동 단계는 60초이며 도움말·메뉴가 열리거나 창 포커스를 잃으면 시간이 멈춥니다. 남은 행동이 있는 상태에서 턴을 끝내면 확인 창이 표시됩니다.\n\n승리\n\n정산 후 명성 20점 이상인 최고 왕국이 승리합니다. 현재 보유한 정착지·도시·요새와 도로 이정표 명성에 연구·개인 목표 명성을 더하며, 정복으로 잃은 영토 명성은 즉시 사라집니다. 최고점이 같으면 공동 승리하며 라운드 제한은 없습니다.";
                case 2:
                    return "지도 조작\n\n타일 클릭으로 선택, WASD·방향키 또는 가운데 마우스 드래그로 이동, 휠로 확대합니다. 상단 렌즈는 기본·자원·영토·군사·생산 정보를 지도 위에 표시합니다.\n\n생산\n\n도로·정착지·요새가 있는 소유 타일은 자원 1개, 도시는 2개를 생산합니다. 보라색 X는 용병에 의한 생산 봉쇄이며 남은 횟수는 타일 카드에서 확인합니다.";
                case 3:
                    return "건설\n\n도로는 생산망과 이동 경로를 연결합니다. 정착지와 도시는 생산 기반, 요새는 강한 방어 거점입니다. 건설 전에 우측 타일 카드와 하단 비용을 확인하세요.\n\n연구\n\n경제·군사·방어 세 계열 중 하나를 선택합니다. 경제는 생산·시장·도로, 군사는 병종·공격·이동, 방어는 성벽·요새·주둔을 강화합니다. 선행 기술과 비용은 연구 화면에 표시됩니다.";
                case 4:
                    return "병력 이동\n\n민병대·궁병대·기사단을 -/+로 각각 골라 이동합니다. 선택하지 않은 병력은 출발지에 남으며 도로와 지형에 따라 이동 가능 거리가 달라집니다.\n\n왕국 공격\n\n공격은 행동 2회를 사용합니다. 대상을 고른 뒤 참여 병력을 선택하고 공격력·방어력·예상 피해·점령 여부를 확인한 다음 확정합니다. 동률은 방어자 우세이며 궁병대는 원거리 지원, 기사단은 기동 공격에 특화됩니다.";
                case 5:
                    return "교역\n\n제공·요청 자원과 상대 왕국을 선택합니다. 상대 재고와 교환 비율을 확인하고 중립 시장 또는 왕국 1:1 거래를 실행하세요. 상업 왕국은 성공한 거래로 영향력을 얻습니다.\n\n용병 약탈\n\n철 3과 행동 1회를 사용합니다. 상대 자원 하나를 무작위로 약탈하고 대상 타일 생산을 2회 막습니다. 요새와 강한 주둔군은 약탈을 방어할 수 있습니다.";
                default:
                    return string.Empty;
            }
        }

        private void DrawFlowStrip(Rect rect)
        {
            DrawInnerNavyPanel(rect, GuardianTheme.Surface, GuardianTheme.TealMuted);
            GUI.Label(new Rect(rect.x + 24f, rect.y + 8f, rect.width - 48f, rect.height - 16f),
                "생산  →  교역  →  건설·이동·전투·약탈  →  정산  →  명성 20점 승리",
                centeredStyle);
        }

        private void DrawSettingsOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.82f));
            Rect card = new Rect(430f, 86f, 1060f, 908f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Teal);
            GUI.Label(new Rect(card.x + 62f, card.y + 16f, card.width - 124f, 62f),
                "설정 · 접근성", titleStyle);
            GUI.Label(new Rect(card.x + 62f, card.y + 78f, card.width - 124f, 32f),
                "이 기기의 설정으로 저장되며 게임 저장 파일과 별도로 유지됩니다.", mutedStyle);

            Rect viewport = new Rect(card.x + 54f, card.y + 126f, card.width - 108f, 650f);
            Rect content = new Rect(0f, 0f, viewport.width - 24f, 1050f);
            settingsScroll = GUI.BeginScrollView(viewport, settingsScroll, content);

            DrawSettingsSection(new Rect(0f, 0f, content.width, 138f),
                "화면과 가독성", GuardianTheme.Gold);
            GUI.Label(new Rect(24f, 44f, 250f, 30f), "UI 글자 배율", smallStyle);
            if (GUI.Button(new Rect(286f, 38f, 52f, 42f), "−", compactButtonStyle))
            {
                GuardianPlayerSettings.UiScale =
                    Mathf.Round((GuardianPlayerSettings.UiScale - 0.1f) * 10f) / 10f;
            }
            GUI.Label(new Rect(348f, 38f, 124f, 42f),
                Mathf.RoundToInt(GuardianPlayerSettings.UiScale * 100f) + "%", centeredStyle);
            if (GUI.Button(new Rect(482f, 38f, 52f, 42f), "+", compactButtonStyle))
            {
                GuardianPlayerSettings.UiScale =
                    Mathf.Round((GuardianPlayerSettings.UiScale + 0.1f) * 10f) / 10f;
            }
            string colorMode = GetColorVisionModeLabel(GuardianPlayerSettings.ColorVisionMode);
            if (GUI.Button(new Rect(560f, 38f, content.width - 584f, 42f),
                    "색 구분: " + colorMode + "  ↻", buttonStyle))
            {
                int next = ((int)GuardianPlayerSettings.ColorVisionMode + 1) %
                           Enum.GetValues(typeof(GuardianColorVisionMode)).Length;
                GuardianPlayerSettings.ColorVisionMode = (GuardianColorVisionMode)next;
            }
            GUI.Label(new Rect(24f, 88f, content.width - 48f, 34f),
                "작은 화면에서는 글자를 우선 확대하고 패널은 1920×1080 안전 영역 안에 유지합니다.",
                mutedStyle);

            DrawSettingsSection(new Rect(0f, 154f, content.width, 238f),
                "화면 출력", GuardianTheme.ResourceMana);
            GUI.Label(new Rect(24f, 198f, 170f, 32f), "해상도", smallStyle);
            float resolutionButtonWidth = (content.width - 218f - 18f) / 4f;
            for (int i = 0; i < GuardianPlayerSettings.SupportedResolutions.Length; i++)
            {
                Vector2Int resolution = GuardianPlayerSettings.SupportedResolutions[i];
                bool selectedResolution = GuardianPlayerSettings.ResolutionWidth == resolution.x &&
                                          GuardianPlayerSettings.ResolutionHeight == resolution.y;
                GUIStyle resolutionStyle = selectedResolution
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                if (GUI.Button(new Rect(194f + i * (resolutionButtonWidth + 6f), 190f,
                        resolutionButtonWidth, 48f),
                        resolution.x + "×" + resolution.y, resolutionStyle))
                {
                    GuardianPlayerSettings.SelectResolution(resolution.x, resolution.y);
                }
            }
            GuardianPlayerSettings.Fullscreen = DrawSettingToggle(
                new Rect(24f, 250f, 214f, 52f), "전체 화면", GuardianPlayerSettings.Fullscreen);
            GuardianPlayerSettings.VSync = DrawSettingToggle(
                new Rect(248f, 250f, 184f, 52f), "VSync", GuardianPlayerSettings.VSync);
            GUI.Label(new Rect(450f, 260f, 94f, 32f), "FPS", smallStyle);
            for (int i = 0; i < GuardianPlayerSettings.SupportedFrameRates.Length; i++)
            {
                int frameRate = GuardianPlayerSettings.SupportedFrameRates[i];
                GUIStyle frameStyle = GuardianPlayerSettings.TargetFrameRate == frameRate
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                if (GUI.Button(new Rect(536f + i * 92f, 250f, 84f, 52f),
                        frameRate.ToString(), frameStyle))
                {
                    GuardianPlayerSettings.TargetFrameRate = frameRate;
                }
            }
            if (GUI.Button(new Rect(content.width - 178f, 250f, 154f, 52f),
                    "화면 적용", primaryButtonStyle))
            {
                GuardianPlayerSettings.ApplyDisplaySettings();
                ShowToast(GuardianPlayerSettings.ResolutionWidth + "×" +
                          GuardianPlayerSettings.ResolutionHeight + " · " +
                          GuardianPlayerSettings.TargetFrameRate + " FPS를 적용했습니다.");
                GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
            }
            GUI.Label(new Rect(24f, 318f, content.width - 48f, 54f),
                "전체 화면·VSync·FPS는 '화면 적용'을 누르면 즉시 반영됩니다. 에디터에서는 해상도 대신 Game 뷰 크기를 사용합니다.",
                mutedStyle);

            DrawSettingsSection(new Rect(0f, 408f, content.width, 200f),
                "소리", GuardianTheme.Teal);
            DrawVolumeSetting(new Rect(24f, 452f, content.width - 48f, 38f),
                "전체 음량", GuardianPlayerSettings.MasterVolume,
                value => GuardianPlayerSettings.MasterVolume = value);
            DrawVolumeSetting(new Rect(24f, 498f, content.width - 48f, 38f),
                "음악", GuardianPlayerSettings.MusicVolume,
                value => GuardianPlayerSettings.MusicVolume = value);
            DrawVolumeSetting(new Rect(24f, 544f, content.width - 48f, 38f),
                "효과음", GuardianPlayerSettings.EffectsVolume,
                value => GuardianPlayerSettings.EffectsVolume = value);

            DrawSettingsSection(new Rect(0f, 624f, content.width, 260f),
                "게임 편의", GuardianTheme.ResourceMana);
            GuardianPlayerSettings.ReduceMotion = DrawSettingToggle(
                new Rect(24f, 670f, (content.width - 58f) * 0.5f, 52f),
                "화면 움직임 줄이기", GuardianPlayerSettings.ReduceMotion);
            GuardianPlayerSettings.ConfirmDangerousActions = DrawSettingToggle(
                new Rect(34f + (content.width - 58f) * 0.5f, 670f,
                    (content.width - 58f) * 0.5f, 52f),
                "위험 행동 확인", GuardianPlayerSettings.ConfirmDangerousActions);
            GuardianPlayerSettings.TutorialEnabled = DrawSettingToggle(
                new Rect(24f, 734f, (content.width - 58f) * 0.5f, 52f),
                "초보자 안내", GuardianPlayerSettings.TutorialEnabled);
            GuardianPlayerSettings.ShowYieldOverlay = DrawSettingToggle(
                new Rect(34f + (content.width - 58f) * 0.5f, 734f,
                    (content.width - 58f) * 0.5f, 52f),
                "생산량 지도 표시", GuardianPlayerSettings.ShowYieldOverlay);
            GUI.Label(new Rect(24f, 802f, content.width - 48f, 60f),
                "위험 행동 확인을 끄면 미처리 행동 종료·불러오기·재시작 확인이 생략될 수 있습니다. 생산량 표시는 생산 렌즈에서 지도 위 숫자를 제어합니다.",
                mutedStyle);

            if (GUI.Button(new Rect(24f, 922f, 250f, 56f),
                    "기본값으로 복원", dangerButtonStyle))
            {
                GuardianPlayerSettings.ResetToDefaults();
                GuardianPlayerSettings.ApplyDisplaySettings();
                GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
            }
            GUI.EndScrollView();

            if (GUI.Button(new Rect(card.x + card.width - 282f, card.y + 812f, 220f, 58f),
                    "완료", primaryButtonStyle))
            {
                showSettings = false;
                GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
            }
            GUI.Label(new Rect(card.x + 62f, card.y + 820f, card.width - 370f, 46f),
                "변경 내용은 즉시 적용됩니다.", statusHintStyle);
            GUI.enabled = previousEnabled;
        }

        private void DrawLoadGameOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.82f));
            Rect card = new Rect(500f, 142f, 920f, 796f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Teal);
            GUI.Label(new Rect(card.x + 58f, card.y + 18f, card.width - 116f, 62f),
                "저장 게임 불러오기", titleStyle);
            GUI.Label(new Rect(card.x + 58f, card.y + 80f, card.width - 116f, 34f),
                "자동 저장과 수동 저장 슬롯의 라운드·단계·저장 시각을 확인하세요.", mutedStyle);

            IReadOnlyList<GuardianGameController.SaveSlotMetadata> slots = game.GetSaveSlots();
            string[] labels = { "자동 저장", "수동 슬롯 1", "수동 슬롯 2", "수동 슬롯 3" };
            for (int i = 0; i < labels.Length; i++)
            {
                GuardianGameController.SaveSlotMetadata metadata = slots?.FirstOrDefault(slot =>
                    slot != null && slot.SlotIndex == i);
                bool selectable = metadata != null && metadata.Exists && !metadata.IsCorrupt;
                Rect slotRect = new Rect(card.x + 58f, card.y + 126f + i * 88f,
                    card.width - 116f, 76f);
                GUIStyle slotStyle = selectedSaveSlot == i
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                bool enabledBeforeSlot = GUI.enabled;
                GUI.enabled = enabledBeforeSlot && selectable;
                string stateLabel = metadata != null && metadata.IsCorrupt
                    ? "손상됨 · 백업 복구 필요"
                    : GetSaveSlotSummary(i);
                if (GUI.Button(slotRect, labels[i] + "\n" + stateLabel, slotStyle))
                {
                    selectedSaveSlot = i;
                }
                GUI.enabled = enabledBeforeSlot;
            }

            GuardianGameController.SaveSlotMetadata selected = slots?.FirstOrDefault(slot =>
                slot != null && slot.SlotIndex == selectedSaveSlot);
            bool canLoad = selected != null && selected.Exists && !selected.IsCorrupt;
            GuardianGameController.SaveSlotMetadata recovery = game.GetPreviousAutoSaveMetadata();
            bool canRecover = recovery != null && recovery.Exists && !recovery.IsCorrupt;
            bool enabledBeforeRecovery = GUI.enabled;
            GUI.enabled = enabledBeforeRecovery && canRecover;
            if (GUI.Button(new Rect(card.x + 58f, card.y + 486f,
                    card.width - 116f, 76f),
                    canRecover
                        ? "이전 자동 저장 복구\n" + GetSaveMetadataSummary(recovery)
                        : "이전 자동 저장 복구 · 복구본 없음",
                    canRecover ? selectedCompactButtonStyle : compactButtonStyle))
            {
                TryLoadPreviousAutoSave();
                showLoadOverlay = false;
            }
            GUI.enabled = enabledBeforeRecovery;

            if (GUI.Button(new Rect(card.x + 58f, card.y + 608f, 300f, 64f),
                    "취소", buttonStyle))
            {
                showLoadOverlay = false;
            }
            bool enabledBeforeLoad = GUI.enabled;
            GUI.enabled = enabledBeforeLoad && canLoad;
            if (GUI.Button(new Rect(card.xMax - 358f, card.y + 608f, 300f, 64f),
                    canLoad ? "선택한 게임 불러오기" : "불러올 저장을 선택하세요",
                    primaryButtonStyle))
            {
                if (game.HasGame && GuardianPlayerSettings.ConfirmDangerousActions)
                {
                    showLoadOverlay = false;
                    OpenConfirmation(ConfirmDialog.LoadGame,
                        "현재 진행을 닫고 선택한 저장 슬롯을 불러옵니다.");
                }
                else
                {
                    TryLoadSelectedSlot();
                    showLoadOverlay = false;
                }
            }
            GUI.enabled = enabledBeforeLoad;
            GUI.enabled = previousEnabled;
        }

        private void DrawSettingsSection(Rect rect, string label, Color accent)
        {
            DrawInnerNavyPanel(rect,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.72f), accent);
            GUI.Label(new Rect(rect.x + 20f, rect.y + 8f, rect.width - 40f, 30f),
                label, sectionStyle);
        }

        private void DrawVolumeSetting(Rect rect, string label, float value, Action<float> setter)
        {
            GUI.Label(new Rect(rect.x, rect.y, 150f, rect.height), label, smallStyle);
            float updated = GUI.HorizontalSlider(
                new Rect(rect.x + 166f, rect.y + 11f, rect.width - 260f, 24f), value, 0f, 1f);
            GUI.Label(new Rect(rect.xMax - 82f, rect.y, 82f, rect.height),
                Mathf.RoundToInt(updated * 100f) + "%", numberStyle);
            if (!Mathf.Approximately(updated, value)) setter(updated);
        }

        private bool DrawSettingToggle(Rect rect, string label, bool value)
        {
            GUIStyle style = value ? selectedCompactButtonStyle : compactButtonStyle;
            if (GUI.Button(rect, (value ? "✓  " : "○  ") + label, style))
            {
                return !value;
            }
            return value;
        }

        private void InitializePendingAttackSelection()
        {
            if (game == null || !game.AwaitingAttackTarget) return;
            if (game.PendingAttackUnitCount <= 0) game.SelectAllPendingAttackUnits();
        }

        private void DrawAttackConfirmationOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.82f));
            Rect card = new Rect(354f, 118f, 1212f, 824f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Danger);
            DrawContextIcon(new Rect(card.x + 58f, card.y + 20f, 48f, 48f), ContextIconAttack);
            GUI.Label(new Rect(card.x + 120f, card.y + 10f, card.width - 180f, 60f),
                "왕국 공격 준비", titleStyle);

            if (!game.AwaitingAttackTarget || pendingAttackTargetIndex < 0 ||
                pendingAttackTargetIndex >= game.State.Tiles.Count)
            {
                GUI.Label(new Rect(card.x + 70f, card.y + 150f, card.width - 140f, 120f),
                    "공격 명령이 취소되었거나 대상이 더 이상 유효하지 않습니다.", statusHintStyle);
                if (GUI.Button(new Rect(card.center.x - 120f, card.yMax - 100f, 240f, 58f),
                        "닫기", primaryButtonStyle))
                {
                    showAttackConfirmation = false;
                    pendingAttackTargetIndex = -1;
                }
                GUI.enabled = previousEnabled;
                return;
            }

            TileVisualData source = game.GetTileVisual(game.AttackSourceTileIndex);
            TileVisualData target = game.GetTileVisual(pendingAttackTargetIndex);
            GUI.Label(new Rect(card.x + 60f, card.y + 82f, card.width - 120f, 38f),
                "출발 " + source.CoordinateLabel + "  →  대상 " + target.CoordinateLabel +
                " · 행동 2 소모", resultSummaryStyle);

            Rect selector = new Rect(card.x + 58f, card.y + 142f, card.width - 116f, 188f);
            DrawInnerNavyPanel(selector, GuardianTheme.Surface, GuardianTheme.GoldDark);
            GUI.Label(new Rect(selector.x + 20f, selector.y + 10f, selector.width - 40f, 30f),
                "참여 병력 · 남길 병력은 수량에서 제외하세요", sectionStyle);
            const float gap = 12f;
            float unitWidth = (selector.width - 40f - gap * 2f) / 3f;
            DrawPendingAttackUnitCard(new Rect(selector.x + 20f, selector.y + 52f,
                unitWidth, 112f), UnitType.Militia, "민병대", 4);
            DrawPendingAttackUnitCard(new Rect(selector.x + 20f + unitWidth + gap,
                selector.y + 52f, unitWidth, 112f), UnitType.Archer, "궁병대", 5);
            DrawPendingAttackUnitCard(new Rect(selector.x + 20f + (unitWidth + gap) * 2f,
                selector.y + 52f, unitWidth, 112f), UnitType.Knight, "기사단", 6);

            KingdomAttackResult preview = game.GetPendingAttackPreview(pendingAttackTargetIndex);
            Rect previewPanel = new Rect(card.x + 58f, card.y + 350f,
                card.width - 116f, 288f);
            DrawParchmentPanel(previewPanel);
            GUI.Label(new Rect(previewPanel.x + 34f, previewPanel.y + 22f,
                    previewPanel.width - 68f, 36f),
                "예상 전투 결과", parchmentMetricStyle);
            if (!preview.Success)
            {
                GUI.Label(new Rect(previewPanel.x + 34f, previewPanel.y + 76f,
                        previewPanel.width - 68f, 154f),
                    string.IsNullOrEmpty(preview.FailureReason)
                        ? "현재 선택으로 공격할 수 없습니다."
                        : preview.FailureReason,
                    parchmentCenteredStyle);
            }
            else
            {
                float metricWidth = (previewPanel.width - 92f) / 3f;
                DrawTileMetricCard(new Rect(previewPanel.x + 34f, previewPanel.y + 72f,
                        metricWidth, 92f),
                    "공격력", preview.AttackPower.ToString(),
                    "궁병 지원 " + preview.RangedAttackPower);
                DrawTileMetricCard(new Rect(previewPanel.x + 46f + metricWidth,
                        previewPanel.y + 72f, metricWidth, 92f),
                    "방어력", preview.DefensePower.ToString(),
                    "시설 " + preview.StructureDefenseBonus + " · 지형 " +
                    preview.TerrainDefenseBonus);
                DrawTileMetricCard(new Rect(previewPanel.x + 58f + metricWidth * 2f,
                        previewPanel.y + 72f, metricWidth, 92f),
                    preview.AttackersWon ? "우세" : "열세",
                    preview.AttackersWon ? "승리 예상" : "패배 예상",
                    "동률은 방어 우세");
                string outcome = "예상 생존 · 공격 " + preview.SurvivingAttackerCount +
                                 "명 / 수비 " + preview.SurvivingDefenderCount + "명\n" +
                                 (preview.TerritoryCaptured
                                     ? "승리 시 영토와 시설을 점령합니다."
                                     : preview.AttackersAdvanced
                                         ? "승리 시 생존 병력이 전진합니다."
                                         : "현재 예상으로는 점령하지 못합니다.");
                GUI.Label(new Rect(previewPanel.x + 40f, previewPanel.y + 182f,
                        previewPanel.width - 80f, 74f), outcome, parchmentCenteredStyle);
            }

            if (GUI.Button(new Rect(card.x + 58f, card.y + 674f, 240f, 62f),
                    "전체 선택", buttonStyle))
            {
                game.SelectAllPendingAttackUnits();
            }
            if (GUI.Button(new Rect(card.x + 316f, card.y + 674f, 240f, 62f),
                    "대상 다시 선택", buttonStyle))
            {
                showAttackConfirmation = false;
                pendingAttackTargetIndex = -1;
            }
            bool canConfirm = preview != null && preview.Success;
            bool enabledBeforeConfirm = GUI.enabled;
            GUI.enabled = enabledBeforeConfirm && canConfirm;
            if (GUI.Button(new Rect(card.xMax - 556f, card.y + 674f, 240f, 62f),
                    "공격 확정", dangerButtonStyle))
            {
                bool completed = game.ConfirmPendingAttack(pendingAttackTargetIndex);
                showAttackConfirmation = false;
                pendingAttackTargetIndex = -1;
                if (completed && game.LastAttackResult != null)
                {
                    showAttackResult = true;
                    GuardianFeedback.Play(GuardianFeedbackCue.Combat);
                }
            }
            GUI.enabled = enabledBeforeConfirm;
            if (GUI.Button(new Rect(card.xMax - 298f, card.y + 674f, 240f, 62f),
                    "공격 취소", dangerButtonStyle))
            {
                showAttackConfirmation = false;
                pendingAttackTargetIndex = -1;
                game.CancelAttack();
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawPendingAttackUnitCard(Rect rect, UnitType unitType, string unitName,
            int iconIndex)
        {
            int selected = game.GetPendingAttackSelectedCount(unitType);
            int available = game.GetPendingAttackAvailableCount(unitType);
            DrawInnerNavyPanel(rect, GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.96f),
                selected > 0 ? GuardianTheme.Gold : GuardianTheme.Border);
            DrawCommandIcon(new Rect(rect.x + 12f, rect.y + 14f, 38f, 38f), iconIndex);
            GUI.Label(new Rect(rect.x + 58f, rect.y + 8f, rect.width - 70f, 28f),
                unitName + " · 보유 " + available, tileValueStyle);
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && selected > 0;
            if (GUI.Button(new Rect(rect.x + 58f, rect.y + 52f, 42f, 42f),
                    "−", compactButtonStyle))
            {
                game.AdjustPendingAttackUnitCount(unitType, -1);
            }
            GUI.enabled = previousEnabled;
            GUI.Label(new Rect(rect.x + 110f, rect.y + 52f, rect.width - 220f, 42f),
                selected + " / " + available, centeredStyle);
            GUI.enabled = previousEnabled && selected < available;
            if (GUI.Button(new Rect(rect.xMax - 100f, rect.y + 52f, 42f, 42f),
                    "+", compactButtonStyle))
            {
                game.AdjustPendingAttackUnitCount(unitType, 1);
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawAttackResultOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.80f));
            Rect card = new Rect(570f, 176f, 780f, 720f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Gold);
            KingdomAttackResult result = game.LastAttackResult;
            GUI.Label(new Rect(card.x + 60f, card.y + 20f, card.width - 120f, 64f),
                result != null && result.AttackersWon ? "전투 승리" : "전투 결과",
                resultHeadingStyle);
            Rect body = new Rect(card.x + 60f, card.y + 110f, card.width - 120f, 430f);
            DrawParchmentPanel(body);
            if (result == null)
            {
                GUI.Label(body, "표시할 전투 결과가 없습니다.", parchmentCenteredStyle);
            }
            else
            {
                string resultText =
                    "공격력 " + result.AttackPower + "  대  방어력 " + result.DefensePower +
                    "\n\n공격 생존 " + result.SurvivingAttackerCount + "명 · 수비 생존 " +
                    result.SurvivingDefenderCount + "명\n\n" +
                    (result.TerritoryCaptured ? "영토와 시설을 점령했습니다." :
                        result.AttackersAdvanced ? "생존 공격군이 전진했습니다." :
                        result.AttackersWon ? "승리했지만 점령 병력이 남지 않았습니다." :
                        "공격군이 물러났습니다.") +
                    (result.PrestigeTransferred > 0
                        ? "\n\n정복 명성 " + result.PrestigeTransferred + "점 이전"
                        : string.Empty);
                GUI.Label(new Rect(body.x + 42f, body.y + 44f,
                    body.width - 84f, body.height - 88f), resultText, parchmentCenteredStyle);
            }
            if (GUI.Button(new Rect(card.center.x - 150f, card.y + 584f, 300f, 68f),
                    "지도에서 계속", primaryButtonStyle))
            {
                showAttackResult = false;
            }
            GUI.enabled = previousEnabled;
        }

        private void DrawResearchOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.82f));
            Rect card = new Rect(286f, 116f, 1348f, 828f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.ResourceMana);
            GUI.Label(new Rect(card.x + 60f, card.y + 18f, card.width - 120f, 64f),
                "왕국 기술 연구", titleStyle);
            GUI.Label(new Rect(card.x + 60f, card.y + 80f, card.width - 120f, 34f),
                "세 계열 중 다음 기술 하나를 선택합니다 · 행동 1회 사용", mutedStyle);

            string[] branchNames = { "경제", "군사", "방어" };
            string[] branchRoles =
            {
                "생산 · 시장 · 도로",
                "병종 · 공격 · 이동",
                "도시 · 요새 · 주둔",
            };
            float columnWidth = 392f;
            for (int i = 0; i < 3; i++)
            {
                TechnologyBranch branch = (TechnologyBranch)i;
                Rect column = new Rect(card.x + 58f + i * (columnWidth + 28f),
                    card.y + 136f, columnWidth, 500f);
                Color accent = i == 0 ? GuardianTheme.Teal :
                    i == 1 ? GuardianTheme.Danger : GuardianTheme.Gold;
                DrawInnerNavyPanel(column,
                    GuardianTheme.WithAlpha(GuardianTheme.Surface, 0.96f), accent);
                GUI.Label(new Rect(column.x + 22f, column.y + 16f,
                    column.width - 44f, 40f), branchNames[i], headingStyle);
                GUI.Label(new Rect(column.x + 22f, column.y + 58f,
                    column.width - 44f, 28f), branchRoles[i], tileCompactStyle);

                IReadOnlyList<TechnologyDefinition> definitions = game.GetTechnologyOptions(branch);
                int researchedTier = game.GetTechnologyTier(0, branch);
                for (int tier = 0; tier < 3; tier++)
                {
                    TechnologyDefinition definition = definitions != null && tier < definitions.Count
                        ? definitions[tier]
                        : null;
                    bool researched = definition != null && researchedTier >= definition.Tier;
                    Rect techRect = new Rect(column.x + 20f, column.y + 106f + tier * 92f,
                        column.width - 40f, 78f);
                    DrawInnerNavyPanel(techRect,
                        GuardianTheme.WithAlpha(researched
                            ? GuardianTheme.TealMuted
                            : GuardianTheme.BackgroundDeep, 0.84f),
                        researched ? GuardianTheme.TealBright : GuardianTheme.Border);
                    GUI.Label(new Rect(techRect.x + 14f, techRect.y + 8f,
                            techRect.width - 28f, 24f),
                        definition == null ? "기술 정보 없음" :
                            "티어 " + definition.Tier + " · " + definition.DisplayName +
                            (researched ? "  ✓" : string.Empty),
                        tileValueStyle);
                    GUI.Label(new Rect(techRect.x + 14f, techRect.y + 34f,
                            techRect.width - 28f, 36f),
                        definition?.Description ?? string.Empty, dockContextDetailStyle);
                }

                bool canResearch = game.CanResearchTechnology(branch, out string reason);
                GUIStyle branchStyle = researchBranch == i
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                bool branchEnabled = GUI.enabled;
                GUI.enabled = branchEnabled && canResearch;
                if (GUI.Button(new Rect(column.x + 20f, column.y + 400f,
                        column.width - 40f, 62f),
                        canResearch ? branchNames[i] + " 계열 선택" : reason,
                        branchStyle))
                {
                    researchBranch = i;
                }
                GUI.enabled = branchEnabled;
            }

            TechnologyBranch selectedBranch = (TechnologyBranch)Mathf.Clamp(researchBranch, 0, 2);
            bool selectedCanResearch = game.CanResearchTechnology(selectedBranch,
                out string selectedFailure);
            TechnologyDefinition next = game.GetNextTechnology(0, selectedBranch);
            GUI.Label(new Rect(card.x + 62f, card.y + 664f, 760f, 54f),
                selectedCanResearch && next != null
                    ? "선택: " + next.DisplayName + " · " + next.Description
                    : selectedFailure,
                statusHintStyle);
            if (GUI.Button(new Rect(card.x + 846f, card.y + 664f, 210f, 60f),
                    "취소", buttonStyle))
            {
                showResearchPicker = false;
            }
            bool enabledBeforeResearch = GUI.enabled;
            GUI.enabled = enabledBeforeResearch && selectedCanResearch;
            if (GUI.Button(new Rect(card.x + 1074f, card.y + 664f, 210f, 60f),
                    "연구 확정", primaryButtonStyle))
            {
                if (game.ResearchTechnology(selectedBranch))
                {
                    showResearchPicker = false;
                    GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
                }
            }
            GUI.enabled = enabledBeforeResearch;
            GUI.enabled = previousEnabled;
        }

        private void DrawPauseOverlay()
        {
            DrawExpandedPauseOverlay();
            return;

#pragma warning disable CS0162
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;

            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.78f));
            Rect card = new Rect(650f, 180f, 620f, 720f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Teal);

            DrawContextIcon(new Rect(card.x + 70f, card.y + 20f, 44f, 44f), ContextIconMenu);
            GUI.Label(new Rect(card.x + 126f, card.y + 10f, card.width - 196f, 58f),
                "게임 일시정지", titleStyle);
            GUI.Label(new Rect(card.x + 70f, card.y + 108f, card.width - 140f, 38f),
                "Esc 키 또는 계속하기 버튼으로 게임에 돌아갑니다.", mutedStyle);

            Rect status = new Rect(card.x + 70f, card.y + 174f, card.width - 140f, 154f);
            DrawParchmentPanel(status);
            GUI.Label(new Rect(status.x + 24f, status.y + 14f, status.width - 48f, 34f),
                "현재 진행", parchmentHeaderStyle);
            GUI.Label(new Rect(status.x + 20f, status.y + 58f, status.width - 40f, 80f),
                "라운드 " + game.State.RoundNumber + " · " + game.GetPhaseLabel() + "\n" +
                "명성 목표 " + game.PrestigeVictoryTarget + "점 · 라운드 제한 없음\n" +
                "현재 진행은 메인 메뉴로 이동할 때 자동 저장됩니다.",
                parchmentInfoStyle);

            if (GUI.Button(new Rect(card.x + 70f, card.y + 378f, card.width - 140f, 70f),
                "계속하기", primaryButtonStyle))
            {
                SetPauseMenuVisible(false);
            }
            if (GUI.Button(new Rect(card.x + 70f, card.y + 468f, card.width - 140f, 58f),
                "게임 방법", buttonStyle))
            {
                returnToPauseAfterHelp = true;
                showPauseMenu = false;
                SetHelpVisible(true);
            }
            if (GUI.Button(new Rect(card.x + 70f, card.y + 546f, card.width - 140f, 58f),
                "저장하고 타이틀로", buttonStyle))
            {
                showPauseMenu = false;
                returnToPauseAfterHelp = false;
                frontendScreen = FrontendScreen.Title;
                game.ReturnToMenu();
            }
            GUI.Label(new Rect(card.x + 70f, card.y + 636f, card.width - 140f, 34f),
                "도움말을 보는 동안에도 행동 시간은 멈춥니다.", statusHintStyle);

            GUI.enabled = previousEnabled;
#pragma warning restore CS0162
        }

        private void DrawExpandedPauseOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.80f));
            Rect card = new Rect(388f, 92f, 1144f, 896f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Teal);
            DrawContextIcon(new Rect(card.x + 56f, card.y + 20f, 44f, 44f), ContextIconMenu);
            GUI.Label(new Rect(card.x + 114f, card.y + 10f, card.width - 180f, 58f),
                "게임 일시정지", titleStyle);
            // The generated modal frame has a header divider at this height. Keep live phase
            // text in the body below it so the Korean baseline never sits on the gold rule.
            GUI.Label(new Rect(card.x + 56f, card.y + 94f, card.width - 112f, 30f),
                "라운드 " + game.State.RoundNumber + " · " + game.GetPhaseLabel() +
                " · 행동 시간 정지", mutedStyle);

            Rect left = new Rect(card.x + 54f, card.y + 136f, 492f, 618f);
            Rect right = new Rect(card.x + 566f, card.y + 136f, 524f, 618f);
            DrawInnerNavyPanel(left, GuardianTheme.Surface, GuardianTheme.GoldDark);
            DrawInnerNavyPanel(right, GuardianTheme.Surface, GuardianTheme.TealMuted);

            GUI.Label(new Rect(left.x + 24f, left.y + 16f, left.width - 48f, 32f),
                "게임 계속", headingStyle);
            if (GUI.Button(new Rect(left.x + 24f, left.y + 60f, left.width - 48f, 66f),
                    "계속하기", primaryButtonStyle))
            {
                SetPauseMenuVisible(false);
            }
            if (GUI.Button(new Rect(left.x + 24f, left.y + 142f, left.width - 48f, 56f),
                    "게임 방법 · 튜토리얼", buttonStyle))
            {
                returnToPauseAfterHelp = true;
                showPauseMenu = false;
                SetHelpVisible(true);
            }
            if (GUI.Button(new Rect(left.x + 24f, left.y + 214f, left.width - 48f, 56f),
                    "설정 · 접근성", buttonStyle))
            {
                showSettings = true;
                settingsScroll = Vector2.zero;
            }

            DrawSectionHeader(new Rect(left.x + 24f, left.y + 294f, left.width - 48f, 28f),
                "위험한 작업");
            if (GUI.Button(new Rect(left.x + 24f, left.y + 334f, left.width - 48f, 54f),
                    "현재 게임 다시 시작", dangerButtonStyle))
            {
                OpenConfirmation(ConfirmDialog.RestartGame,
                    "현재 진행을 버리고 같은 인원으로 새 대륙을 시작합니다.");
            }
            if (GUI.Button(new Rect(left.x + 24f, left.y + 404f, left.width - 48f, 54f),
                    "저장하고 타이틀로", buttonStyle))
            {
                OpenConfirmation(ConfirmDialog.ReturnToTitle,
                    "현재 진행을 자동 저장하고 메인 메뉴로 이동합니다.");
            }
            if (GUI.Button(new Rect(left.x + 24f, left.y + 474f, left.width - 48f, 54f),
                    "게임 종료", dangerButtonStyle))
            {
                OpenConfirmation(ConfirmDialog.QuitApplication,
                    "현재 진행을 저장한 뒤 게임을 종료하시겠습니까?");
            }

            GUI.Label(new Rect(right.x + 24f, right.y + 16f, right.width - 48f, 32f),
                "저장 · 불러오기", headingStyle);
            GUI.Label(new Rect(right.x + 24f, right.y + 52f, right.width - 48f, 42f),
                "자동 저장 1개와 수동 슬롯 3개를 관리합니다.", mutedStyle);
            string[] slotLabels = { "자동 저장", "수동 슬롯 1", "수동 슬롯 2", "수동 슬롯 3" };
            for (int i = 0; i < slotLabels.Length; i++)
            {
                Rect slotRect = new Rect(right.x + 24f, right.y + 106f + i * 76f,
                    right.width - 48f, 62f);
                GUIStyle slotStyle = selectedSaveSlot == i
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                string metadata = GetSaveSlotSummary(i);
                if (GUI.Button(slotRect, slotLabels[i] + "\n" + metadata, slotStyle))
                {
                    selectedSaveSlot = i;
                }
            }

            bool canManualSave = selectedSaveSlot > 0;
            bool enabledBeforeSave = GUI.enabled;
            GUI.enabled = enabledBeforeSave && canManualSave;
            if (GUI.Button(new Rect(right.x + 24f, right.y + 430f, 218f, 60f),
                    canManualSave ? "선택 슬롯에 저장" : "자동 저장 사용 중", primaryButtonStyle))
            {
                TrySaveSelectedSlot();
            }
            GUI.enabled = enabledBeforeSave;
            if (GUI.Button(new Rect(right.x + 258f, right.y + 430f, 218f, 60f),
                    "선택 슬롯 불러오기", buttonStyle))
            {
                OpenConfirmation(ConfirmDialog.LoadGame,
                    "현재 진행을 닫고 선택한 저장 슬롯을 불러옵니다.");
            }
            Rect saveNotice = new Rect(right.x + 24f, right.y + 510f, right.width - 48f, 88f);
            DrawInnerNoticePanel(saveNotice, GuardianTheme.Teal);
            GUI.Label(new Rect(saveNotice.x + 16f, saveNotice.y + 10f,
                    saveNotice.width - 32f, saveNotice.height - 20f),
                "단계 전환과 주요 행동 후 자동 저장됩니다. 저장 실패 시 상단 알림으로 원인과 재시도를 안내합니다.",
                statusHintStyle);

            GUI.Label(new Rect(card.x + 58f, card.y + 786f, card.width - 116f, 38f),
                "Esc로 계속하기 · 설정과 도움말을 보는 동안에도 행동 시간은 멈춥니다.",
                statusHintStyle);
            GUI.enabled = previousEnabled;
        }

        private void DrawResultOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;

            // The concept art is used only as a layout reference. This screen is
            // composed from the existing backdrop, crests, panels and live game data.
            DrawFrontendBackdrop();
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.42f));

            VictoryResult victory = game.CurrentVictoryResult;
            List<PlayerRanking> rankings = victory != null && victory.Rankings != null &&
                                           victory.Rankings.Count > 0
                ? victory.Rankings
                : currentRankings;
            List<int> winnerPlayerIds = victory != null && victory.WinnerPlayerIds != null
                ? victory.WinnerPlayerIds
                : new List<int>();

            Rect card = new Rect(326f, 58f, 1268f, 964f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Gold);

            DrawContextIcon(new Rect(card.center.x - 278f, card.y + 32f, 58f, 58f),
                ContextIconResult);
            GUI.Label(new Rect(card.x + 120f, card.y + 22f, card.width - 240f, 82f),
                string.IsNullOrEmpty(game.ResultTitle) ? "명성 경쟁 결과" : game.ResultTitle,
                resultHeadingStyle);
            GUI.Label(new Rect(card.x + 160f, card.y + 98f, card.width - 320f, 34f),
                "라운드 " + game.State.RoundNumber + " 정산 완료 · 명성 " +
                game.PrestigeVictoryTarget + "점 승리",
                resultSummaryStyle);

            Rect winnerPanel = new Rect(card.x + 74f, card.y + 146f, card.width - 148f, 246f);
            DrawInnerNavyPanel(
                winnerPanel,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.96f),
                GuardianTheme.GoldDark);
            DrawResultWinnerSummary(winnerPanel, winnerPlayerIds, rankings);

            string[] resultTabs = { "최종 순위", "왕국 통계" };
            for (int i = 0; i < resultTabs.Length; i++)
            {
                GUIStyle resultTabStyle = resultTab == i
                    ? selectedCompactButtonStyle
                    : compactButtonStyle;
                if (GUI.Button(new Rect(card.x + 74f + i * 190f, card.y + 408f, 178f, 38f),
                        resultTabs[i], resultTabStyle))
                {
                    resultTab = i;
                    resultScroll = Vector2.zero;
                }
            }

            Rect rankingPanel = new Rect(card.x + 74f, card.y + 454f, card.width - 148f, 326f);
            DrawParchmentPanel(rankingPanel);
            if (resultTab == 0)
            {
                GUI.Label(new Rect(rankingPanel.x + 40f, rankingPanel.y + 18f,
                        rankingPanel.width - 80f, 36f),
                    "최종 왕국 순위", parchmentMetricStyle);
                int visibleRankingCount = Mathf.Min(rankings != null ? rankings.Count : 0, 4);
                float rankingY = rankingPanel.y + 58f;
                for (int i = 0; i < visibleRankingCount; i++)
                {
                    PlayerRanking ranking = rankings[i];
                    bool isWinner = winnerPlayerIds.Contains(ranking.PlayerId);
                    DrawResultRankingRow(
                        new Rect(rankingPanel.x + 34f, rankingY,
                            rankingPanel.width - 68f, 58f),
                        ranking,
                        isWinner);
                    rankingY += 62f;
                }
            }
            else
            {
                DrawResultStatistics(rankingPanel, rankings);
            }

            if (GUI.Button(new Rect(card.x + 74f, card.y + 818f, 330f, 66f),
                    "최종 지도 보기", primaryButtonStyle))
            {
                showFinalMap = true;
                mapLens = (int)MapLens.Territory;
                RefreshBoard();
            }
            if (GUI.Button(new Rect(card.x + 469f, card.y + 818f, 330f, 66f),
                    "같은 인원으로 새 게임", primaryButtonStyle))
            {
                showPauseMenu = false;
                returnToPauseAfterHelp = false;
                game.RestartGame();
                resultScroll = Vector2.zero;
                ResetCamera();
            }
            if (GUI.Button(new Rect(card.xMax - 404f, card.y + 818f, 330f, 66f),
                    "메인 메뉴로", buttonStyle))
            {
                showPauseMenu = false;
                returnToPauseAfterHelp = false;
                frontendScreen = FrontendScreen.Title;
                game.ReturnToMenu();
                resultScroll = Vector2.zero;
            }
            GUI.Label(new Rect(card.x + 160f, card.y + 900f, card.width - 320f, 32f),
                "라운드 제한 없이 명성 " + game.PrestigeVictoryTarget +
                "점에 먼저 도달한 왕국이 승리합니다.",
                titleRuleStyle);

            GUI.enabled = previousEnabled;
        }

        private void DrawFinalMapViewOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            Rect controls = IsCompactGameplayLayout
                ? new Rect(16f, 836f, 1136f, 228f) : CommandDockReferenceRect;
            DrawMainPanel(controls, GuardianTheme.BackgroundDeep, GuardianTheme.Gold);
            GUI.Label(new Rect(controls.x + 24f, controls.y + 16f,
                controls.width - 48f, 38f), "최종 대륙 지도", headingStyle);
            DrawFittedLabel(new Rect(controls.x + 24f, controls.y + 60f,
                controls.width - 48f, 30f), "지도 렌즈를 바꾸어 마지막 영토와 병력을 확인하세요.",
                smallStyle);
            string[] labels = { "기본", "지형", "자원", "영토", "군사", "생산" };
            float lensWidth = (controls.width - 356f) / labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                GUIStyle style = mapLens == i ? selectedCompactButtonStyle : compactButtonStyle;
                if (GUI.Button(new Rect(controls.x + 24f + i * (lensWidth + 8f),
                        controls.y + 124f, lensWidth, 64f), labels[i], style))
                {
                    mapLens = i;
                    RefreshBoard();
                }
            }
            if (GUI.Button(new Rect(controls.xMax - 274f, controls.y + 124f, 250f, 64f),
                    "결과 다시 열기", primaryButtonStyle))
                showFinalMap = false;
            GUI.enabled = previousEnabled;
        }

        private void DrawResultWinnerSummary(
            Rect rect,
            List<int> winnerPlayerIds,
            List<PlayerRanking> rankings)
        {
            int winnerCount = winnerPlayerIds != null ? winnerPlayerIds.Count : 0;
            if (winnerCount <= 0 && rankings != null && rankings.Count > 0)
            {
                winnerPlayerIds = new List<int> { rankings[0].PlayerId };
                winnerCount = 1;
            }

            float crestAreaWidth = winnerCount > 1 ? 430f : 310f;
            float crestWidth = winnerCount > 0
                ? Mathf.Min(142f, (crestAreaWidth - 24f * (winnerCount - 1)) / winnerCount)
                : 142f;
            float crestStartX = rect.x + 34f +
                (crestAreaWidth - (crestWidth * winnerCount + 24f * Mathf.Max(0, winnerCount - 1))) * 0.5f;
            for (int i = 0; i < winnerCount; i++)
            {
                DrawRosterShield(
                    new Rect(crestStartX + i * (crestWidth + 24f), rect.y + 22f,
                        crestWidth, rect.height - 44f),
                    winnerPlayerIds[i]);
            }

            string[] winnerNames = winnerPlayerIds
                .Select(playerId =>
                {
                    PlayerState player = game.State.FindPlayer(playerId);
                    return GetCompactKingdomName(player?.DisplayName ?? ("왕국 " + (playerId + 1)));
                })
                .ToArray();
            int highestPrestige = rankings != null && rankings.Count > 0
                ? rankings.Max(ranking => ranking.Prestige)
                : 0;
            string winnerLabel = winnerNames.Length > 0
                ? string.Join(" · ", winnerNames)
                : "승리 왕국";
            string outcomeLabel = winnerNames.Length > 1 ? "공동 명성 승리" : "대륙의 수호자";

            float textX = rect.x + 58f + crestAreaWidth;
            float textWidth = rect.xMax - textX - 48f;
            GUI.Label(new Rect(textX, rect.y + 38f, textWidth, 48f),
                outcomeLabel, resultSummaryStyle);
            GUI.Label(new Rect(textX, rect.y + 86f, textWidth, 64f),
                winnerLabel, resultWinnerStyle);
            GUI.Label(new Rect(textX, rect.y + 154f, textWidth, 42f),
                "최고 명성 " + highestPrestige + "점 · " +
                (winnerCount > 1 ? "공동 1위" : "최종 1위"),
                resultScoreStyle);
        }

        private void DrawResultRankingRow(Rect rect, PlayerRanking ranking, bool isWinner)
        {
            DrawParchmentInsetPanel(rect);
            DrawRosterShield(new Rect(rect.x + 12f, rect.y + 5f, 50f, 52f), ranking.PlayerId);

            string rankLabel = ranking.IsTied ? "공동 " + ranking.Rank + "위" : ranking.Rank + "위";
            GUI.Label(new Rect(rect.x + 76f, rect.y + 8f, 126f, rect.height - 16f),
                rankLabel, resultRankStyle);
            GUI.Label(new Rect(rect.x + 206f, rect.y + 7f, 420f, 28f),
                GetCompactKingdomName(ranking.DisplayName), parchmentHeaderStyle);
            GUI.Label(new Rect(rect.x + 206f, rect.y + 33f, 520f, 22f),
                "도시 " + ranking.CityCount + " · 목표 " + ranking.CompletedPersonalGoals +
                " · 보유 자원 " + ranking.RemainingResourceCount,
                parchmentValueStyle);

            Rect scoreRect = new Rect(rect.xMax - 248f, rect.y + 8f, 224f, 46f);
            if (isWinner)
            {
                DrawInnerNavyPanel(
                    scoreRect,
                    GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.96f),
                    GuardianTheme.GoldDark);
                GUI.Label(scoreRect, "승리 · 명성 " + ranking.Prestige, resultScoreStyle);
            }
            else
            {
                GUI.Label(scoreRect, "명성 " + ranking.Prestige, resultScoreStyle);
            }
        }

        private static string GetCompactKingdomName(string displayName)
        {
            return (displayName ?? string.Empty)
                .Replace(" (플레이어)", string.Empty)
                .Replace(" AI", string.Empty)
                .Trim();
        }

        private void DrawMiniPhaseFlow(Rect rect)
        {
            string[] labels = { "배치", "생산", "교역", "행동", "정산" };
            GamePhase[] phases = { GamePhase.Setup, GamePhase.Production, GamePhase.Trade,
                GamePhase.Action, GamePhase.RoundEnd };
            float gap = 4f;
            float width = (rect.width - gap * 4f) / 5f;
            for (int i = 0; i < labels.Length; i++)
            {
                bool active = game.State.Phase == phases[i];
                Rect cell = new Rect(rect.x + i * (width + gap), rect.y, width, rect.height);
                DrawInnerNavyPanel(cell, active ? GuardianTheme.Teal : GuardianTheme.SurfaceRaised,
                    active ? GuardianTheme.Gold : GuardianTheme.Border);
                DrawPhaseIcon(new Rect(cell.center.x - 10f, cell.y + 5f, 20f, 20f), i);
                DrawFittedLabel(new Rect(cell.x + 3f, cell.y + 28f, cell.width - 6f,
                    cell.height - 31f), labels[i], chipStyle);
            }
        }

        private void DrawActionTimer(Rect rect, bool compact)
        {
            if (game == null || !game.HasGame || game.State.Phase != GamePhase.Action)
            {
                return;
            }

            float remaining = Mathf.Max(0f, game.ActionTimeRemainingSeconds);
            int seconds = Mathf.CeilToInt(remaining);
            bool paused = game.IsActionTimerPaused;

            string label = paused
                ? "일시정지 · " + seconds + "초"
                : (compact ? "행동 시간 · " : "남은 시간 · ") + seconds + "초";
            DrawFittedLabel(new Rect(rect.x + 8f, rect.y + 3f, rect.width - 16f, rect.height - 10f),
                label,
                chipStyle);
        }

        private void DrawResourceEntry(Rect rect, string label, int amount, int iconIndex)
        {
            DrawResourceIcon(new Rect(rect.x + 4f, rect.y + 8f, 30f, 30f), iconIndex);
            DrawFittedLabel(new Rect(rect.x + 42f, rect.y, rect.width - 48f, 21f),
                label, tileCompactStyle);
            DrawFittedLabel(new Rect(rect.x + 42f, rect.y + 21f, rect.width - 48f, 27f),
                amount.ToString(), numberStyle);
        }

        private void DrawResourceIcon(Rect rect, int iconIndex)
        {
            DrawAtlasIcon(rect, resourceIconAtlas, resourceIconUvs, resourceIconAspects, iconIndex);
        }

        private void DrawCommandIcon(Rect rect, int iconIndex)
        {
            DrawAtlasIcon(rect, commandIconAtlas, commandIconUvs, commandIconAspects, iconIndex);
        }

        private void DrawPhaseIcon(Rect rect, int iconIndex)
        {
            DrawAtlasIcon(rect, phaseIconAtlas, phaseIconUvs, phaseIconAspects, iconIndex);
        }

        private void DrawContextIcon(Rect rect, int iconIndex)
        {
            DrawAtlasIcon(rect, contextIconAtlas, contextIconUvs, contextIconAspects, iconIndex);
        }

        private static void DrawAtlasIcon(
            Rect rect,
            Texture2D atlas,
            Rect[] uvRects,
            float[] aspects,
            int iconIndex)
        {
            if (atlas == null || uvRects == null || aspects == null || iconIndex < 0 ||
                iconIndex >= uvRects.Length || iconIndex >= aspects.Length)
            {
                return;
            }

            Rect fittedRect = FitRectToAspect(rect, aspects[iconIndex]);
            GUI.DrawTextureWithTexCoords(fittedRect, atlas, uvRects[iconIndex], true);
        }

        private static Rect FitRectToAspect(Rect bounds, float sourceAspect)
        {
            if (bounds.width <= 0f || bounds.height <= 0f || sourceAspect <= 0f)
            {
                return bounds;
            }

            float targetAspect = bounds.width / bounds.height;
            if (targetAspect > sourceAspect)
            {
                float width = bounds.height * sourceAspect;
                return new Rect(
                    bounds.x + (bounds.width - width) * 0.5f,
                    bounds.y,
                    width,
                    bounds.height);
            }

            float height = bounds.width / sourceAspect;
            return new Rect(
                bounds.x,
                bounds.y + (bounds.height - height) * 0.5f,
                bounds.width,
                height);
        }

        private static void BuildHorizontalIconSlices(
            Texture2D atlas,
            int expectedCount,
            out Rect[] uvRects,
            out float[] aspects)
        {
            uvRects = null;
            aspects = null;
            if (atlas == null || expectedCount <= 0)
            {
                return;
            }

            if (!atlas.isReadable)
            {
                BuildEqualIconSlices(atlas, expectedCount, out uvRects, out aspects);
                return;
            }

            Color32[] pixels = atlas.GetPixels32();
            var occupiedColumns = new bool[atlas.width];
            for (int x = 0; x < atlas.width; x++)
            {
                for (int y = 0; y < atlas.height; y++)
                {
                    if (pixels[y * atlas.width + x].a <= 8)
                    {
                        continue;
                    }

                    occupiedColumns[x] = true;
                    break;
                }
            }

            var horizontalRuns = new List<Vector2Int>();
            int runStart = -1;
            for (int x = 0; x <= atlas.width; x++)
            {
                bool occupied = x < atlas.width && occupiedColumns[x];
                if (occupied && runStart < 0)
                {
                    runStart = x;
                }
                else if (!occupied && runStart >= 0)
                {
                    horizontalRuns.Add(new Vector2Int(runStart, x - 1));
                    runStart = -1;
                }
            }

            if (horizontalRuns.Count != expectedCount)
            {
                BuildEqualIconSlices(atlas, expectedCount, out uvRects, out aspects);
                return;
            }

            uvRects = new Rect[expectedCount];
            aspects = new float[expectedCount];
            const int padding = 2;
            for (int i = 0; i < expectedCount; i++)
            {
                Vector2Int run = horizontalRuns[i];
                int minY = atlas.height;
                int maxY = -1;
                for (int x = run.x; x <= run.y; x++)
                {
                    for (int y = 0; y < atlas.height; y++)
                    {
                        if (pixels[y * atlas.width + x].a <= 8)
                        {
                            continue;
                        }

                        minY = Mathf.Min(minY, y);
                        maxY = Mathf.Max(maxY, y);
                    }
                }

                if (maxY < minY)
                {
                    minY = 0;
                    maxY = atlas.height - 1;
                }

                int minX = Mathf.Max(0, run.x - padding);
                int maxX = Mathf.Min(atlas.width - 1, run.y + padding);
                minY = Mathf.Max(0, minY - padding);
                maxY = Mathf.Min(atlas.height - 1, maxY + padding);
                float width = maxX - minX + 1f;
                float height = maxY - minY + 1f;
                uvRects[i] = new Rect(
                    minX / (float)atlas.width,
                    minY / (float)atlas.height,
                    width / atlas.width,
                    height / atlas.height);
                aspects[i] = width / Mathf.Max(1f, height);
            }
        }

        private static void BuildEqualIconSlices(
            Texture2D atlas,
            int count,
            out Rect[] uvRects,
            out float[] aspects)
        {
            uvRects = new Rect[count];
            aspects = new float[count];
            float cellWidth = 1f / count;
            float cellAspect = (atlas.width * cellWidth) / Mathf.Max(1f, atlas.height);
            for (int i = 0; i < count; i++)
            {
                uvRects[i] = new Rect(i * cellWidth, 0f, cellWidth, 1f);
                aspects[i] = cellAspect;
            }
        }

        private void DrawToast(string message)
        {
            Rect rect = GetToastRect(message);
            DrawNoticePanel(rect, GuardianTheme.Teal);
            DrawContextIcon(new Rect(rect.x + 23f, rect.y + 8f, 26f, 26f), ContextIconHelp);
            GUI.Label(new Rect(rect.x + 86f, rect.y + 3f, rect.width - 100f, rect.height - 6f),
                message, statusHintStyle);
        }

        private Rect GetToastRect(string message)
        {
            Rect board = ActiveBoardRect;
            float width = Mathf.Min(840f, board.width - 32f);
            float height = Mathf.Clamp(statusHintStyle.CalcHeight(
                new GUIContent(message), width - 100f) + 24f, 56f, 112f);
            return new Rect(board.center.x - width * 0.5f, board.yMax - height - 16f,
                width, height);
        }

        private void HandleStateChanged()
        {
            EnsureBoardRoot();
            bool hasGame = game != null && game.HasGame;
            bool wasActiveGame = hadActiveGame;
            if (!hasGame)
            {
                if (hadActiveGame)
                {
                    frontendScreen = FrontendScreen.Title;
                    showPauseMenu = false;
                    showHelp = false;
                    showResearchPicker = false;
                    showAttackConfirmation = false;
                    showAttackResult = false;
                    confirmDialog = ConfirmDialog.None;
                    pendingAttackTargetIndex = -1;
                    returnToPauseAfterHelp = false;
                }
                hadActiveGame = false;
                tutorialAutoShownForSession = false;
                tutorialHelpWasAutoOpened = false;
                showFinalMap = false;
                SyncHelpTimerPause();
                ResetPointerInteraction();
                if (boardRoot != null) boardRoot.gameObject.SetActive(false);
                detailScroll = Vector2.zero;
                resultScroll = Vector2.zero;
                lastSelectedTileIndex = int.MinValue;
                lastInspectedTileIndex = int.MinValue;
                lastLogSignature = int.MinValue;
                currentRankings.Clear();
                return;
            }

            hadActiveGame = true;
            if (!wasActiveGame && !tutorialAutoShownForSession &&
                GuardianPlayerSettings.TutorialEnabled && !game.IsGameOver &&
                game.State != null && game.State.Phase == GamePhase.Setup)
            {
                tutorialAutoShownForSession = true;
                helpTab = 0;
                tutorialStep = 0;
                helpScroll = Vector2.zero;
                returnToPauseAfterHelp = false;
                showHelp = true;
                tutorialHelpWasAutoOpened = true;
            }
            if (game.IsGameOver)
            {
                showPauseMenu = false;
                showResearchPicker = false;
                showAttackConfirmation = false;
                showAttackResult = false;
                confirmDialog = ConfirmDialog.None;
                pendingAttackTargetIndex = -1;
                returnToPauseAfterHelp = false;
            }
            else if (!game.AwaitingAttackTarget && showAttackConfirmation)
            {
                showAttackConfirmation = false;
                pendingAttackTargetIndex = -1;
            }
            // External start/resume/restart paths can reset the controller's manual pause
            // reason. Reapply the final modal state after every controller transition.
            SyncHelpTimerPause();

            if (!game.IsGameOver)
            {
                resultScroll = Vector2.zero;
            }

            if (game.SelectedTileIndex != lastSelectedTileIndex)
            {
                detailScroll = Vector2.zero;
                lastSelectedTileIndex = game.SelectedTileIndex;
                lastInspectedTileIndex = game.SelectedTileIndex;
            }

            currentRankings = GuardianRules.GetRankings(game.State);
            boardRoot.gameObject.SetActive(true);
            if (tileViews.Count != game.State.Tiles.Count)
            {
                RebuildBoard();
                ResetCamera();
            }
            RefreshBoard();
            int logSignature = ComputeLogSignature();
            if (logSignature != lastLogSignature)
            {
                logScroll.y = 0f;
                lastLogSignature = logSignature;
            }
        }

        private void RebuildBoard()
        {
            ResetPointerInteraction();
            for (int i = boardRoot.childCount - 1; i >= 0; i--)
            {
                Destroy(boardRoot.GetChild(i).gameObject);
            }
            tileViews.Clear();

            for (int i = 0; i < game.State.Tiles.Count; i++)
            {
                TileVisualData data = game.GetTileVisual(i);
                var tileObject = new GameObject("Hex " + i);
                tileObject.transform.SetParent(boardRoot, false);
                var view = tileObject.AddComponent<GuardianHexView>();
                // GuardianUI owns click dispatch through the new Input System. Passing no
                // legacy callback prevents one release from selecting the same tile twice.
                view.Initialize(
                    data.TileId,
                    data.WorldPosition,
                    0.76f,
                    data.BaseColor,
                    string.Empty,
                    null,
                    GuardianHexOrientation.PointyTop);
                view.SetWorldTextVisible(false);
                // Keep terrain as rule data, but render the established resource-specific
                // tile artwork (forest/plains/mountain/mine/ruins) on the board.
                view.SetTerrainVariant(0);
                view.SetTerrainTexture(data.HasResource
                    ? GuardianArtCatalog.GetTileTexture(data.ResourceType)
                    : null);
                view.SetUnitCompositionSprites(
                    GuardianArtCatalog.GetUnitSprite(UnitType.Militia),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Archer),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Knight));
                view.SetHoverGuard(IsPointerOverInteractiveBoard);
                view.SetLegacyPointerMessagesEnabled(false);
                tileViews.Add(view);
            }
        }

        private bool TrySelectTileAtScreenPosition(Vector2 screenPointer)
        {
            if (game == null || !game.HasGame || showHelp || showSettings || showLoadOverlay ||
                showPauseMenu ||
                showResearchPicker || showAttackConfirmation || showAttackResult ||
                confirmDialog != ConfirmDialog.None || game.IsGameOver ||
                worldCamera == null || !IsPointerOverInteractiveBoard(screenPointer))
            {
                return false;
            }

            GuardianHexView tile = FindTileAtScreenPosition(screenPointer);
            if (tile == null)
            {
                return false;
            }

            if (game.AwaitingAttackTarget && game.IsValidAttackTarget(tile.Id))
            {
                pendingAttackTargetIndex = tile.Id;
                InitializePendingAttackSelection();
                showAttackConfirmation = true;
                ResetPointerInteraction();
                return true;
            }

            game.SelectTile(tile.Id);
            if (IsCompactGameplayLayout) compactPanelTab = 1;
            return true;
        }

        private GuardianHexView FindTileAtScreenPosition(Vector2 screenPointer)
        {
            if (worldCamera == null)
            {
                return null;
            }

            Vector3 screenPoint = new Vector3(
                screenPointer.x,
                screenPointer.y,
                Mathf.Abs(worldCamera.transform.position.z));
            Vector3 worldPoint = worldCamera.ScreenToWorldPoint(screenPoint);
            Collider2D hit = Physics2D.OverlapPoint(new Vector2(worldPoint.x, worldPoint.y));
            GuardianHexView tile = hit != null ? hit.GetComponentInParent<GuardianHexView>() : null;
            return tile != null && tile.IsInteractable ? tile : null;
        }

        private void SetPointerHoveredTile(GuardianHexView tile)
        {
            if (pointerHoveredTile == tile)
            {
                return;
            }

            if (pointerHoveredTile != null)
            {
                pointerHoveredTile.SetHovered(false);
            }

            pointerHoveredTile = tile;
            if (pointerHoveredTile != null)
            {
                pointerHoveredTile.SetHovered(true);
            }
        }

        private void ResetLeftPointerPress()
        {
            leftPressTileId = -1;
            leftPressPosition = Vector2.zero;
        }

        private void HandleTileClickStarted(InputAction.CallbackContext context)
        {
            if (!TryReadPointerPosition(context, out Vector2 pointer) ||
                game == null || !game.HasGame || showHelp || showSettings ||
                showLoadOverlay ||
                showPauseMenu || showResearchPicker || showAttackConfirmation ||
                showAttackResult || confirmDialog != ConfirmDialog.None ||
                game.IsGameOver ||
                worldCamera == null)
            {
                ResetLeftPointerPress();
                return;
            }

            GuardianHexView tile = IsPointerOverInteractiveBoard(pointer)
                ? FindTileAtScreenPosition(pointer)
                : null;
            leftPressTileId = tile != null ? tile.Id : -1;
            leftPressPosition = pointer;
        }

        private void HandleTileClickCanceled(InputAction.CallbackContext context)
        {
            if (!TryReadPointerPosition(context, out Vector2 pointer))
            {
                ResetLeftPointerPress();
                return;
            }

            GuardianHexView tile = IsPointerOverInteractiveBoard(pointer)
                ? FindTileAtScreenPosition(pointer)
                : null;
            float referenceScale = Mathf.Max(0.01f,
                Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight));
            bool isTileClick = !isMiddleDragging && tile != null &&
                               tile.Id == leftPressTileId &&
                               Vector2.Distance(pointer, leftPressPosition) <=
                               BoardClickDragThresholdPixels * referenceScale;
            ResetLeftPointerPress();
            if (isTileClick)
            {
                TrySelectTileAtScreenPosition(pointer);
            }
        }

        private bool TryReadPointerPosition(
            InputAction.CallbackContext context,
            out Vector2 position)
        {
            if (context.control?.device is Touchscreen touchscreen)
            {
                // A real touch immediately takes ownership back from the virtual cursor.
                gamepadCursorActive = false;
                virtualClickStage = 0;
                position = touchscreen.primaryTouch.position.ReadValue();
                return true;
            }
            Mouse mouse = context.control?.device as Mouse ?? Mouse.current;
            if (mouse != null)
            {
                position = mouse.position.ReadValue();
                return true;
            }
            position = Vector2.zero;
            return false;
        }

        private void DisposeTileClickAction()
        {
            if (tileClickAction == null)
            {
                return;
            }

            tileClickAction.started -= HandleTileClickStarted;
            tileClickAction.canceled -= HandleTileClickCanceled;
            tileClickAction.Disable();
            tileClickAction.Dispose();
            tileClickAction = null;
        }

        private void ResetPointerInteraction()
        {
            SetPointerHoveredTile(null);
            ResetLeftPointerPress();
        }

        private void RefreshBoard()
        {
            bool boardInteractable = !showHelp && !showPauseMenu && !game.IsGameOver;
            bool awaitingMoveDestination = game.AwaitingMoveDestination;
            bool awaitingAttackTarget = game.AwaitingAttackTarget;
            int moveSourceTileIndex = awaitingMoveDestination ? game.MoveSourceTileIndex : -1;
            bool hasMoveSource = moveSourceTileIndex >= 0 && moveSourceTileIndex < game.State.Tiles.Count;
            int pendingMoveBudget = awaitingMoveDestination
                ? game.GetPendingMovePointBudget()
                : 0;
            var validMoveDestinations = awaitingMoveDestination && hasMoveSource
                ? new HashSet<int>(game.ValidMoveDestinationIndices ?? Array.Empty<int>())
                : null;
            int attackSourceTileIndex = awaitingAttackTarget ? game.AttackSourceTileIndex : -1;
            bool hasAttackSource = attackSourceTileIndex >= 0 && attackSourceTileIndex < game.State.Tiles.Count;
            var validAttackTargets = awaitingAttackTarget && hasAttackSource
                ? new HashSet<int>(game.ValidAttackTargetIndices ?? Array.Empty<int>())
                : null;
            var mercenaryTargets = !awaitingMoveDestination && !awaitingAttackTarget &&
                                   game.State.Phase == GamePhase.Action
                ? new HashSet<int>(game.GetMercenaryTargetTileIndices() ?? Array.Empty<int>())
                : null;
            var boardData = new TileVisualData[tileViews.Count];
            var tileByCoordinate = new Dictionary<Vector2Int, TileVisualData>(tileViews.Count);
            for (int i = 0; i < tileViews.Count; i++)
            {
                boardData[i] = game.GetTileVisual(i);
                tileByCoordinate[new Vector2Int(boardData[i].CoordQ, boardData[i].CoordR)] = boardData[i];
            }

            for (int i = 0; i < tileViews.Count; i++)
            {
                TileVisualData data = boardData[i];
                GuardianHexView view = tileViews[i];
                // Terrain remains authoritative for movement/defence and map lenses. The
                // board artwork intentionally stays resource-specific to preserve the
                // original tile set selected for this game's visual identity.
                bool showLensLabel = mapLens != (int)MapLens.Default ||
                                     GuardianPlayerSettings.ShowYieldOverlay;
                view.SetLabel(BuildMapLensLabel(data));
                view.SetWorldTextVisible(showLensLabel);
                view.SetBaseColor(GetMapLensBaseColor(data));
                view.SetTerrainVariant(0);
                view.SetTerrainTexture(data.HasResource
                    ? GuardianArtCatalog.GetTileTexture(data.ResourceType)
                    : null);
                view.SetState(
                    data.StructureLevel,
                    data.UnitCount,
                    data.ProductionBlocksRemaining,
                    data.OwnerColor,
                    data.HasOwner,
                    data.UnitOwnerColor,
                    data.HasUnitOwner,
                    data.UnitOwnerId,
                    data.MilitiaCount,
                    data.ArcherCount,
                    data.KnightCount);
                view.SetInfrastructure(
                    data.HasRoad,
                    data.StructureType,
                    BuildRoadConnectionMask(data, tileByCoordinate));
                view.SetUnitCompositionSprites(
                    GuardianArtCatalog.GetUnitSprite(UnitType.Militia),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Archer),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Knight));

                bool isMoveSource = awaitingMoveDestination && hasMoveSource && i == moveSourceTileIndex;
                bool isMoveDestination = awaitingMoveDestination && hasMoveSource &&
                                         validMoveDestinations.Contains(i);
                bool isAttackSource = awaitingAttackTarget && hasAttackSource && i == attackSourceTileIndex;
                bool isAttackTarget = awaitingAttackTarget && hasAttackSource &&
                                      validAttackTargets.Contains(i);
                view.SetSelected(data.IsSelected || isMoveSource || isAttackSource);
                if (awaitingMoveDestination)
                {
                    Color moveHintColor = GuardianTheme.Gold;
                    if (isMoveDestination)
                    {
                        int movementCost = game.GetPendingMovePathCost(i);
                        bool adjacentException = movementCost > pendingMoveBudget &&
                            GuardianRules.Distance(
                                game.State.Tiles[moveSourceTileIndex].Coord,
                                game.State.Tiles[i].Coord) == 1;
                        moveHintColor = adjacentException
                            ? GuardianTheme.Warning
                            : movementCost > 0 && pendingMoveBudget > 0 &&
                              movementCost * 2 <= pendingMoveBudget
                                ? GuardianTheme.TealBright
                                : GuardianTheme.Gold;
                        view.SetLabel("이동 " + movementCost + "/" + pendingMoveBudget +
                                      (adjacentException ? "\n인접 허용" : string.Empty));
                        view.SetWorldTextVisible(true);
                    }
                    else if (isMoveSource)
                    {
                        view.SetLabel("출발\n이동력 " + pendingMoveBudget);
                        view.SetWorldTextVisible(true);
                    }
                    view.SetPathHint(isMoveSource || isMoveDestination, moveHintColor);
                }
                else if (awaitingAttackTarget)
                {
                    view.SetPathHint(
                        isAttackSource || isAttackTarget,
                        isAttackTarget ? GuardianTheme.Danger : GuardianTheme.Gold);
                }
                else
                {
                    bool isSetupCandidate = game.State.Phase == GamePhase.Setup && data.IsPathHint;
                    bool isMercenaryTarget = mercenaryTargets != null && mercenaryTargets.Contains(i);
                    view.SetPathHint(
                        isSetupCandidate || isMercenaryTarget,
                        isMercenaryTarget ? GuardianTheme.ResourceMana : GuardianTheme.Gold);
                }
                if (view.IsInteractable != boardInteractable)
                {
                    view.SetInteractable(boardInteractable);
                }
            }
        }

        private static int BuildRoadConnectionMask(
            TileVisualData data,
            Dictionary<Vector2Int, TileVisualData> tileByCoordinate)
        {
            if (!data.HasRoad || data.RoadOwnerId < 0 || tileByCoordinate == null)
            {
                return 0;
            }

            int mask = 0;
            Vector2Int coordinate = new Vector2Int(data.CoordQ, data.CoordR);
            for (int direction = 0; direction < AxialNeighborOffsets.Length; direction++)
            {
                Vector2Int neighborCoordinate = coordinate + AxialNeighborOffsets[direction];
                if (tileByCoordinate.TryGetValue(neighborCoordinate, out TileVisualData neighbor) &&
                    neighbor.HasRoad && neighbor.RoadOwnerId == data.RoadOwnerId)
                {
                    mask |= 1 << direction;
                }
            }

            return mask;
        }

        private bool IsPointerOverInteractiveBoard()
        {
            Mouse mouse = Mouse.current;
            return mouse != null && IsPointerOverInteractiveBoard(mouse.position.ReadValue());
        }

        private bool IsPointerOverInteractiveBoard(Vector2 screenPointer)
        {
            return game != null && game.HasGame && !showHelp && !showSettings && !showLoadOverlay &&
                   !showPauseMenu &&
                   !showResearchPicker && !showAttackConfirmation && !showAttackResult &&
                   confirmDialog == ConfirmDialog.None && !game.IsGameOver &&
                   PointerIsOverBoard(screenPointer) && !IsPointerBlockedByToast(screenPointer);
        }

        private void SetHelpVisible(bool visible)
        {
            bool restorePause = !visible && returnToPauseAfterHelp &&
                                game != null && game.HasGame && !game.IsGameOver;
            showHelp = visible;
            tutorialHelpWasAutoOpened = false;
            if (visible)
            {
                helpScroll = Vector2.zero;
            }
            else
            {
                returnToPauseAfterHelp = false;
                if (restorePause)
                {
                    showPauseMenu = true;
                }
            }
            isMiddleDragging = false;
            lastPointerPosition = Vector2.zero;
            ResetPointerInteraction();

            UpdateBoardInteractivity();
            SyncHelpTimerPause();
        }

        private void SetPauseMenuVisible(bool visible)
        {
            showPauseMenu = visible && game != null && game.HasGame && !game.IsGameOver;
            if (showPauseMenu)
            {
                showHelp = false;
                returnToPauseAfterHelp = false;
            }
            isMiddleDragging = false;
            lastPointerPosition = Vector2.zero;
            ResetPointerInteraction();

            UpdateBoardInteractivity();
            SyncHelpTimerPause();
        }

        private void UpdateBoardInteractivity()
        {
            bool boardInteractable = game != null && game.HasGame && !showHelp &&
                                     !showPauseMenu && !game.IsGameOver;
            for (int i = 0; i < tileViews.Count; i++)
            {
                GuardianHexView view = tileViews[i];
                if (view != null && view.IsInteractable != boardInteractable)
                {
                    view.SetInteractable(boardInteractable);
                }
            }
        }

        private void SyncHelpTimerPause()
        {
            if (game != null)
            {
                // Window focus/application pause is tracked independently by the controller.
                // This request represents only the UI modal pause reason.
                game.SetActionTimerPaused(game.HasGame &&
                                          (showHelp || showPauseMenu || game.IsGameOver));
            }
        }

        private void EnsureBoardRoot()
        {
            if (boardRoot != null)
            {
                return;
            }

            var boardObject = new GameObject("Hex Board");
            boardObject.transform.SetParent(transform, false);
            boardRoot = boardObject.transform;
        }

        private void ResetCamera()
        {
            if (worldCamera == null) return;
            UpdateBoardViewport();
            lastCameraAspectScale = GetCameraAspectScale();
            worldCamera.orthographicSize = Mathf.Clamp(
                GetCameraBoardFitSize() * lastCameraAspectScale,
                GetCameraMinimumSize(lastCameraAspectScale),
                GetCameraMaximumSize(lastCameraAspectScale));
            worldCamera.transform.position = GetCameraBoardCenterPosition();
        }

        private void UpdateCameraForAspect()
        {
            UpdateBoardViewport();
            float aspectScale = GetCameraAspectScale();
            float minimumSize = GetCameraMinimumSize(aspectScale);
            float maximumSize = GetCameraMaximumSize(aspectScale);
            if (lastCameraAspectScale <= 0f)
            {
                lastCameraAspectScale = aspectScale;
                worldCamera.orthographicSize = Mathf.Clamp(
                    worldCamera.orthographicSize,
                    minimumSize,
                    maximumSize);
                return;
            }

            if (Mathf.Approximately(lastCameraAspectScale, aspectScale))
            {
                // The minimum changes when Setup ends, even if the window aspect does not.
                // Clamping every frame also protects Setup games started outside the menu UI.
                worldCamera.orthographicSize = Mathf.Clamp(
                    worldCamera.orthographicSize,
                    minimumSize,
                    maximumSize);
                return;
            }

            float relativeSize = worldCamera.orthographicSize / lastCameraAspectScale;
            worldCamera.orthographicSize = Mathf.Clamp(
                relativeSize * aspectScale,
                minimumSize,
                maximumSize);
            lastCameraAspectScale = aspectScale;
        }

        private float GetCameraMinimumSize(float aspectScale)
        {
            bool isSetup = game != null && game.HasGame && game.State.Phase == GamePhase.Setup;
            return GetCameraBoardFitSize() * (isSetup ? 1f : 0.52f) * aspectScale;
        }

        private float GetCameraBoardFitSize()
        {
            return GetBoardContentBounds().extents.y;
        }

        private float GetCameraMaximumSize(float aspectScale)
        {
            return GetCameraBoardFitSize() * 1.8f * aspectScale;
        }

        private Vector3 GetCameraBoardCenterPosition()
        {
            Vector3 center = GetBoardContentBounds().center;
            return new Vector3(center.x, center.y, -10f);
        }

        private float GetCameraAspectScale()
        {
            Bounds bounds = GetBoardContentBounds();
            float aspect = ActiveBoardRect.width / Mathf.Max(1f, ActiveBoardRect.height);
            return Mathf.Max(1f, bounds.extents.x / Mathf.Max(0.01f, bounds.extents.y * aspect));
        }

        private int ComputeLogSignature()
        {
            unchecked
            {
                int signature = 17;
                for (int i = 0; i < game.Logs.Count; i++)
                {
                    signature = signature * 31 + (game.Logs[i]?.GetHashCode() ?? 0);
                }
                return signature * 31 + game.Logs.Count;
            }
        }

        private bool PointerIsOverBoard(Vector2 screenPointer)
        {
            return TryGetReferencePointer(screenPointer, out Vector2 referencePointer) &&
                   ActiveBoardRect.Contains(referencePointer);
        }

        private bool IsPointerOverGameplayHud(Vector2 referencePointer)
        {
            return !ActiveBoardRect.Contains(referencePointer);
        }

        private bool IsPointerBlockedByToast(Vector2 screenPointer)
        {
            return !string.IsNullOrEmpty(toastMessage) && Time.unscaledTime < toastUntil &&
                   TryGetReferencePointer(screenPointer, out Vector2 referencePointer) &&
                   GetToastRect(toastMessage).Contains(referencePointer);
        }

        private bool TryGetReferencePointer(
            Vector2 screenPointer,
            out Vector2 referencePointer)
        {
            if (!TryGetReferenceTransform(out float scale, out Vector2 offset))
            {
                referencePointer = Vector2.zero;
                return false;
            }

            referencePointer = new Vector2(
                (screenPointer.x - offset.x) / scale,
                (Screen.height - screenPointer.y - offset.y) / scale);
            return true;
        }

        private bool TryGetReferenceTransform(out float scale, out Vector2 offset)
        {
            float activeWidth = GetActiveReferenceWidth();
            float fitScale = Mathf.Min(Screen.width / activeWidth, Screen.height / ReferenceHeight);
            // Values below 100% shrink the complete reference canvas. Values above 100%
            // are handled by readable style scaling so edge controls never leave the safe
            // viewport. Pointer conversion uses this same transform.
            scale = fitScale * Mathf.Min(1f, GuardianPlayerSettings.UiScale);
            if (scale <= 0f || float.IsNaN(scale) || float.IsInfinity(scale))
            {
                offset = Vector2.zero;
                return false;
            }

            offset = new Vector2(
                (Screen.width - activeWidth * scale) * 0.5f,
                (Screen.height - ReferenceHeight * scale) * 0.5f);
            return true;
        }

        private float GetActiveReferenceWidth()
        {
            return IsCompactGameplayLayout ? CompactReferenceWidth : ReferenceWidth;
        }

        private bool IsCompactGameplayLayout
        {
            get
            {
                if (game == null || !game.HasGame)
                {
                    return false;
                }
                float aspect = Screen.width / Mathf.Max(1f, Screen.height);
                return aspect <= 1.50f || Screen.width < 1280;
            }
        }

        private static void DrawReferenceViewportBars(Rect viewport)
        {
            Color barColor = GuardianTheme.BackgroundDeep;
            if (viewport.xMin > 0f)
            {
                DrawSolidRect(new Rect(0f, 0f, viewport.xMin, Screen.height), barColor);
            }
            if (viewport.xMax < Screen.width)
            {
                DrawSolidRect(new Rect(
                    viewport.xMax,
                    0f,
                    Screen.width - viewport.xMax,
                    Screen.height), barColor);
            }
            if (viewport.yMin > 0f)
            {
                DrawSolidRect(new Rect(
                    viewport.xMin,
                    0f,
                    viewport.width,
                    viewport.yMin), barColor);
            }
            if (viewport.yMax < Screen.height)
            {
                DrawSolidRect(new Rect(
                    viewport.xMin,
                    viewport.yMax,
                    viewport.width,
                    Screen.height - viewport.yMax), barColor);
            }
        }

        private void ShowToast(string message)
        {
            toastMessage = message ?? string.Empty;
            toastUntil = Time.unscaledTime + 3.2f;
        }

        private void EnsureStyles()
        {
            float desiredStyleScale = GetReadableStyleScale();
            if (stylesReady &&
                titleStyle != null &&
                titleCenteredStyle != null &&
                titleSubtitleCenteredStyle != null &&
                titleRuleStyle != null &&
                resultHeadingStyle != null &&
                resultWinnerStyle != null &&
                resultSummaryStyle != null &&
                resultRankStyle != null &&
                resultScoreStyle != null &&
                buttonStyle != null &&
                mainPanelStyle != null &&
                newGameSummaryHeadingStyle != null &&
                newGameKingdomCountStyle != null &&
                newGamePlayerMixStyle != null &&
                newGameRuleStyle != null &&
                newGamePrimaryButtonStyle != null &&
                Mathf.Approximately(stylesUiScale, desiredStyleScale))
            {
                return;
            }

            // Unity can preserve the serialized readiness flag across a Play Mode script
            // reload while newly added runtime-only GUIStyle fields return as null.
            stylesReady = false;

            Font font = GuardianTheme.GetKoreanFont(48);
            titleStyle = MakeLabelStyle(font, 50, GuardianTheme.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            titleCenteredStyle = MakeLabelStyle(font, 76, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            titleSubtitleCenteredStyle = MakeLabelStyle(font, 31, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            titleRuleStyle = MakeLabelStyle(font, 21, GuardianTheme.TextPrimary,
                FontStyle.Normal, TextAnchor.MiddleCenter, true);
            resultHeadingStyle = MakeLabelStyle(font, 56, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            resultWinnerStyle = MakeLabelStyle(font, 36, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            resultSummaryStyle = MakeLabelStyle(font, 21, GuardianTheme.TealBright,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            resultScoreStyle = MakeLabelStyle(font, 20, GuardianTheme.Gold,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            resultRankStyle = MakeLabelStyle(font, 21, GuardianTheme.InkText,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            subtitleStyle = MakeLabelStyle(font, 27, GuardianTheme.TealBright, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            headingStyle = MakeLabelStyle(font, 28, GuardianTheme.TextPrimary, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            newGameSummaryHeadingStyle = MakeLabelStyle(font, 28, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            newGameKingdomCountStyle = MakeLabelStyle(font, 40, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            newGamePlayerMixStyle = MakeLabelStyle(font, 19, GuardianTheme.TextPrimary,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            newGameRuleStyle = MakeLabelStyle(font, 18, GuardianTheme.TextPrimary,
                FontStyle.Normal, TextAnchor.MiddleLeft, true);
            bodyStyle = MakeLabelStyle(font, 21, GuardianTheme.TextPrimary, FontStyle.Normal, TextAnchor.UpperLeft, true);
            bodyStyle.wordWrap = true;
            smallStyle = MakeLabelStyle(font, 18, GuardianTheme.TextPrimary, FontStyle.Normal, TextAnchor.MiddleLeft, true);
            smallStyle.wordWrap = true;
            mutedStyle = MakeLabelStyle(font, 17, GuardianTheme.TextSecondary, FontStyle.Normal, TextAnchor.UpperLeft, true);
            mutedStyle.wordWrap = true;
            chipStyle = MakeLabelStyle(font, 17, GuardianTheme.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            centeredStyle = MakeLabelStyle(font, 20, GuardianTheme.TextPrimary, FontStyle.Bold, TextAnchor.MiddleCenter, true);
            centeredStyle.wordWrap = true;
            numberStyle = MakeLabelStyle(font, 23, GuardianTheme.TextPrimary, FontStyle.Bold, TextAnchor.MiddleRight, true);
            tileValueStyle = MakeLabelStyle(font, 17, GuardianTheme.TextPrimary, FontStyle.Bold,
                TextAnchor.MiddleLeft, true);
            tileCompactStyle = MakeLabelStyle(font, 15, GuardianTheme.TextSecondary, FontStyle.Normal,
                TextAnchor.MiddleLeft, true);
            dockContextDetailStyle = MakeLabelStyle(font, 13, GuardianTheme.TextSecondary,
                FontStyle.Normal, TextAnchor.UpperLeft, true);
            dockContextDetailStyle.wordWrap = true;
            disabledButtonLabelStyle = MakeLabelStyle(font, 17, GuardianTheme.TextSecondary,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            disabledButtonLabelStyle.wordWrap = true;
            parchmentInfoStyle = MakeLabelStyle(font, 18, GuardianTheme.InkText,
                FontStyle.Normal, TextAnchor.UpperLeft, true);
            parchmentInfoStyle.wordWrap = true;
            parchmentHeaderStyle = MakeLabelStyle(font, 22, GuardianTheme.InkText,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            parchmentCoordinateStyle = MakeLabelStyle(font, 15, GuardianTheme.InkMuted,
                FontStyle.Normal, TextAnchor.MiddleRight, true);
            parchmentValueStyle = MakeLabelStyle(font, 17, GuardianTheme.InkText,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            parchmentValueRightStyle = MakeLabelStyle(font, 16, GuardianTheme.InkText,
                FontStyle.Bold, TextAnchor.MiddleRight, true);
            parchmentMetricStyle = MakeLabelStyle(font, 20, GuardianTheme.InkText,
                FontStyle.Bold, TextAnchor.MiddleLeft, true);
            parchmentCompactStyle = MakeLabelStyle(font, 15, GuardianTheme.InkMuted,
                FontStyle.Normal, TextAnchor.MiddleLeft, true);
            parchmentCompactRightStyle = MakeLabelStyle(font, 15, GuardianTheme.InkMuted,
                FontStyle.Normal, TextAnchor.MiddleRight, true);
            parchmentMicroStyle = MakeLabelStyle(font, 14, GuardianTheme.InkMuted,
                FontStyle.Normal, TextAnchor.MiddleLeft, true);
            parchmentCenteredStyle = MakeLabelStyle(font, 18, GuardianTheme.InkText,
                FontStyle.Bold, TextAnchor.MiddleCenter, true);
            parchmentCenteredStyle.wordWrap = true;
            sectionStyle = MakeLabelStyle(font, 16, GuardianTheme.TealBright, FontStyle.Bold,
                TextAnchor.MiddleLeft, true);
            statusHintStyle = MakeLabelStyle(font, 16, GuardianTheme.TextPrimary, FontStyle.Bold,
                TextAnchor.MiddleCenter, true);
            statusHintStyle.wordWrap = true;
            rankingNameStyle = MakeLabelStyle(font, 15, GuardianTheme.TextPrimary, FontStyle.Bold,
                TextAnchor.MiddleLeft, true);
            rankingScoreStyle = MakeLabelStyle(font, 15, GuardianTheme.TealBright, FontStyle.Bold,
                TextAnchor.MiddleRight, true);

            frontendBackdropTexture = GuardianArtCatalog.GetFrontendBackdrop();
            rosterShieldsTexture = GuardianArtCatalog.GetRosterShields();
            selectedTilePanelTexture = ResizeTextureToHeight(
                TrimTransparentTexture(
                    ClearConnectedLightBackground(
                        GuardianArtCatalog.GetUiTexture("ui_selected_tile_panel_v1"),
                        "Guardian Selected Tile Panel Alpha"),
                    "Guardian Selected Tile Panel Source"),
                Mathf.RoundToInt(TileCardReferenceRect.height),
                "Guardian Selected Tile Panel");

            mainPanelStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_panel_atlas_navy_9slice_v2"),
                256, 24, 24, 22, 22, false,
                "Guardian Historical Main Panel", out panelFrameTexture);
            descriptionPanelStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_panel_modal_navy_v2"),
                384, 32, 32, 30, 30, false,
                "Guardian Historical Modal Panel", out descriptionPanelFrameTexture);
            topIdentityPanelStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_top_identity_plaque_v2"),
                128, 24, 24, 18, 18, false,
                "Guardian Top Identity Panel", out _);
            topPhasePanelStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_top_phase_timer_v1"),
                128, 24, 24, 18, 18, false,
                "Guardian Top Phase Panel", out _);
            parchmentPanelStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_panel_parchment_9slice_v2"),
                512, 30, 30, 28, 28, false,
                "Guardian Parchment Detail Panel", out _);
            parchmentInsetStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_panel_parchment_inset_v1"),
                128, 18, 18, 10, 10, false,
                "Guardian Parchment Inset", out _);
            navyInsetStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_panel_navy_inset_v1"),
                128, 18, 18, 8, 8, false,
                "Guardian Navy Inset", out _);
            innerNavyPanelStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_inner_panel_slate_9slice_v3"),
                128, 16, 16, 8, 8, false,
                "Guardian Inner Slate Panel", out _);
            noticeBannerStyle = MakeSlicedPanelStyle(
                GuardianArtCatalog.GetUiTexture("ui_notice_banner_v1"),
                96, 22, 22, 10, 10, false,
                "Guardian Notice Banner", out _);
            resourceIconAtlas = TrimTransparentTexture(
                ClearConnectedLightBackground(
                    GuardianArtCatalog.GetUiTexture("ui_resource_icons_atlas"),
                    "Guardian Atlas Resource Icons Alpha"),
                "Guardian Atlas Resource Icons");
            BuildHorizontalIconSlices(
                resourceIconAtlas,
                7,
                out resourceIconUvs,
                out resourceIconAspects);

            commandIconAtlas = ResizeTextureToHeight(
                TrimTransparentTexture(
                    GuardianArtCatalog.GetUiTexture("ui_command_icons_atlas_v1"),
                    "Guardian Command Icons Source"),
                256,
                "Guardian Command Icons");
            BuildHorizontalIconSlices(
                commandIconAtlas,
                11,
                out commandIconUvs,
                out commandIconAspects);

            phaseIconAtlas = ResizeTextureToHeight(
                TrimTransparentTexture(
                    GuardianArtCatalog.GetUiTexture("ui_phase_icons_atlas_v1"),
                    "Guardian Phase Icons Source"),
                192,
                "Guardian Phase Icons");
            BuildHorizontalIconSlices(
                phaseIconAtlas,
                6,
                out phaseIconUvs,
                out phaseIconAspects);

            contextIconAtlas = ResizeTextureToHeight(
                TrimTransparentTexture(
                    GuardianArtCatalog.GetUiTexture("ui_context_icons_atlas_v1"),
                    "Guardian Context Icons Source"),
                192,
                "Guardian Context Icons");
            BuildHorizontalIconSlices(
                contextIconAtlas,
                12,
                out contextIconUvs,
                out contextIconAspects);

            compactTexture = LoadUiButtonTexture(
                "ui_button_atlas_navy_v2", 52, "Guardian Atlas Compact Button");
            if (compactTexture == null)
            {
                compactTexture = MakeFramedTexture(
                    GuardianTheme.SurfaceRaised,
                    GuardianTheme.Border,
                    GuardianTheme.Lighten(GuardianTheme.SurfaceRaised, 0.05f),
                    "Guardian Compact Button Fallback");
            }
            compactHoverTexture = MakeTintedTexture(
                compactTexture, 1.08f, "Guardian Compact Button Hover");
            compactActiveTexture = MakeTintedTexture(
                compactTexture, 0.88f, "Guardian Compact Button Pressed");
            compactButtonStyle = MakeButtonStyle(
                font,
                compactTexture,
                compactHoverTexture,
                compactActiveTexture,
                compactHoverTexture,
                14,
                14);
            compactButtonStyle.fontSize = 16;
            selectedCompactButtonStyle = new GUIStyle(compactButtonStyle);
            selectedCompactButtonStyle.normal.background = compactHoverTexture;
            selectedCompactButtonStyle.focused.background = compactHoverTexture;

            iconButtonTexture = LoadUiButtonTexture(
                "ui_button_atlas_navy_v2", 52, "Guardian Atlas Icon Button");
            if (iconButtonTexture == null)
            {
                iconButtonTexture = MakeFramedTexture(
                    GuardianTheme.SurfaceRaised,
                    GuardianTheme.Border,
                    GuardianTheme.Lighten(GuardianTheme.SurfaceRaised, 0.05f),
                    "Guardian Icon Button Fallback");
            }
            iconButtonHoverTexture = MakeTintedTexture(
                iconButtonTexture, 1.08f, "Guardian Icon Button Hover");
            iconButtonActiveTexture = MakeTintedTexture(
                iconButtonTexture, 0.88f, "Guardian Icon Button Pressed");
            iconButtonStyle = MakeButtonStyle(
                font,
                iconButtonTexture,
                iconButtonHoverTexture,
                iconButtonActiveTexture,
                iconButtonHoverTexture,
                6,
                6);
            iconButtonStyle.fontSize = 18;
            iconButtonStyle.padding = new RectOffset(2, 2, 2, 2);

            buttonTexture = LoadUiButtonTexture(
                "ui_button_atlas_navy_v2", 72, "Guardian Atlas Secondary Button");
            if (buttonTexture == null)
            {
                buttonTexture = MakeFramedTexture(
                    GuardianTheme.SurfaceRaised,
                    GuardianTheme.Border,
                    GuardianTheme.Lighten(GuardianTheme.SurfaceRaised, 0.05f),
                    "Guardian Secondary Button Fallback");
            }
            buttonHoverTexture = MakeTintedTexture(
                buttonTexture, 1.08f, "Guardian Secondary Button Hover");
            buttonActiveTexture = MakeTintedTexture(
                buttonTexture, 0.88f, "Guardian Secondary Button Pressed");

            primaryTexture = MakePaletteMappedTexture(
                buttonTexture,
                GuardianTheme.BackgroundDeep,
                GuardianTheme.AgedBrass,
                GuardianTheme.BrassHighlight,
                "Guardian Atlas Primary Button");
            if (primaryTexture == null)
            {
                primaryTexture = MakeFramedTexture(
                    GuardianTheme.TealMuted,
                    GuardianTheme.Teal,
                    GuardianTheme.Lighten(GuardianTheme.TealMuted, 0.08f),
                    "Guardian Primary Button Fallback");
            }
            primaryHoverTexture = MakeTintedTexture(
                primaryTexture, 1.08f, "Guardian Primary Button Hover");
            primaryActiveTexture = MakeTintedTexture(
                primaryTexture, 0.88f, "Guardian Primary Button Pressed");

            dangerTexture = MakePaletteMappedTexture(
                buttonTexture,
                GuardianTheme.BackgroundDeep,
                GuardianTheme.Darken(GuardianTheme.Danger, 0.38f),
                GuardianTheme.Danger,
                "Guardian Atlas Danger Button");
            if (dangerTexture == null)
            {
                Color dangerFill = GuardianTheme.Darken(GuardianTheme.Danger, 0.55f);
                dangerTexture = MakeFramedTexture(
                    dangerFill,
                    GuardianTheme.Darken(GuardianTheme.Danger, 0.25f),
                    GuardianTheme.Lighten(dangerFill, 0.06f),
                    "Guardian Danger Button Fallback");
            }
            dangerHoverTexture = MakeTintedTexture(
                dangerTexture, 1.08f, "Guardian Danger Button Hover");
            dangerActiveTexture = MakeTintedTexture(
                dangerTexture, 0.88f, "Guardian Danger Button Pressed");
            buttonSelectedTexture = primaryTexture;

            buttonStyle = MakeButtonStyle(font, buttonTexture, buttonHoverTexture, buttonActiveTexture,
                buttonSelectedTexture, 21, 21);
            primaryButtonStyle = MakeButtonStyle(font, primaryTexture, primaryHoverTexture,
                primaryActiveTexture, primaryHoverTexture, 21, 21);
            primaryButtonStyle.fontSize = 22;
            SetButtonTextColor(primaryButtonStyle, GuardianTheme.InkText);
            newGamePrimaryButtonStyle = new GUIStyle(primaryButtonStyle)
            {
                fontSize = 23,
            };
            SetButtonTextColor(newGamePrimaryButtonStyle, GuardianTheme.BackgroundDeep);
            dangerButtonStyle = MakeButtonStyle(font, dangerTexture, dangerHoverTexture, dangerActiveTexture,
                dangerTexture, 21, 21);
            commandButtonStyle = MakeCommandButtonStyle(buttonStyle);
            primaryCommandButtonStyle = MakeCommandButtonStyle(primaryButtonStyle);
            dangerCommandButtonStyle = MakeCommandButtonStyle(dangerButtonStyle);
            disabledCommandLabelStyle = new GUIStyle(disabledButtonLabelStyle)
            {
                padding = new RectOffset(56, 10, 7, 7),
            };
            ApplyReadableStyleScale(desiredStyleScale);
            stylesUiScale = desiredStyleScale;
            stylesReady = true;
        }

        private float GetReadableStyleScale()
        {
            float fit = Mathf.Min(Screen.width / GetActiveReferenceWidth(),
                Screen.height / ReferenceHeight);
            float automaticReadability = fit > 0f
                ? Mathf.Clamp(0.80f / fit, 1f, 1.18f) : 1f;
            return Mathf.Clamp(Mathf.Max(GuardianPlayerSettings.UiScale,
                automaticReadability), 0.80f, 1.50f);
        }

        private void ApplyReadableStyleScale(float scale)
        {
            GUIStyle[] styles =
            {
                titleStyle, titleCenteredStyle, titleSubtitleCenteredStyle, titleRuleStyle,
                resultHeadingStyle, resultWinnerStyle, resultSummaryStyle, resultRankStyle,
                resultScoreStyle, subtitleStyle, headingStyle, newGameSummaryHeadingStyle,
                newGameKingdomCountStyle, newGamePlayerMixStyle, newGameRuleStyle, bodyStyle,
                smallStyle, mutedStyle, chipStyle, centeredStyle, numberStyle, tileValueStyle,
                tileCompactStyle, dockContextDetailStyle, disabledButtonLabelStyle,
                parchmentInfoStyle, parchmentHeaderStyle, parchmentCoordinateStyle,
                parchmentValueStyle, parchmentValueRightStyle, parchmentMetricStyle,
                parchmentCompactStyle, parchmentCompactRightStyle, parchmentMicroStyle,
                parchmentCenteredStyle, sectionStyle, statusHintStyle, rankingNameStyle,
                rankingScoreStyle, compactButtonStyle, selectedCompactButtonStyle,
                iconButtonStyle, buttonStyle, primaryButtonStyle, newGamePrimaryButtonStyle,
                dangerButtonStyle, commandButtonStyle, primaryCommandButtonStyle,
                dangerCommandButtonStyle, disabledCommandLabelStyle,
            };
            for (int i = 0; i < styles.Length; i++)
            {
                GUIStyle style = styles[i];
                if (style == null || style.fontSize <= 0) continue;
                // Large display headings already have generous physical size.  Scaling them
                // less aggressively preserves the fixed historical frames while compact
                // labels receive the full accessibility/readability benefit.
                float applied = style.fontSize >= 28 ? Mathf.Lerp(1f, scale, 0.55f) : scale;
                style.fontSize = Mathf.Max(12, Mathf.RoundToInt(style.fontSize * applied));
            }
        }

        private static GUIStyle MakeLabelStyle(Font font, int size, Color color, FontStyle fontStyle, TextAnchor alignment, bool richText)
        {
            return new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = size,
                normal = { textColor = color },
                fontStyle = fontStyle,
                alignment = alignment,
                richText = richText,
                clipping = TextClipping.Clip,
            };
        }

        private static GUIStyle MakeSlicedPanelStyle(
            Texture2D source,
            int runtimeHeight,
            int left,
            int right,
            int top,
            int bottom,
            bool clearCenter,
            string textureName,
            out Texture2D preparedTexture)
        {
            preparedTexture = ResizeTextureToHeight(
                TrimTransparentTexture(source, textureName + " Source"),
                runtimeHeight,
                textureName);
            if (clearCenter)
            {
                preparedTexture = ClearNineSliceCenter(
                    preparedTexture,
                    left,
                    right,
                    top,
                    bottom,
                    textureName + " Frame");
            }

            var style = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(left, right, top, bottom),
                padding = new RectOffset(0, 0, 0, 0),
            };
            style.normal.background = preparedTexture;
            return style;
        }

        private static GUIStyle MakeButtonStyle(
            Font font,
            Texture2D normal,
            Texture2D hover,
            Texture2D active,
            Texture2D selected,
            int horizontalBorder = 48,
            int verticalBorder = 18)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(12, 12, 7, 7),
                border = new RectOffset(horizontalBorder, horizontalBorder, verticalBorder, verticalBorder),
            };
            style.normal.background = normal;
            style.normal.textColor = GuardianTheme.TextPrimary;
            style.hover.background = hover;
            style.hover.textColor = Color.white;
            style.active.background = active;
            style.active.textColor = Color.white;
            style.focused.background = normal;
            style.focused.textColor = GuardianTheme.TextPrimary;
            style.onNormal.background = selected;
            style.onNormal.textColor = Color.white;
            style.onHover.background = active;
            style.onHover.textColor = Color.white;
            style.onActive.background = active;
            style.onActive.textColor = Color.white;
            style.onFocused.background = selected;
            style.onFocused.textColor = Color.white;
            return style;
        }

        private static GUIStyle MakeCommandButtonStyle(GUIStyle source)
        {
            var style = new GUIStyle(source)
            {
                fontSize = 16,
                padding = new RectOffset(56, 10, 7, 7),
                wordWrap = true,
            };
            return style;
        }

        private void DrawSectionHeader(Rect rect, string label)
        {
            GUI.Label(rect, label, sectionStyle);
        }

        private static Texture2D LoadUiButtonTexture(
            string assetName,
            int runtimeHeight,
            string textureName)
        {
            return ResizeTextureToHeight(
                TrimTransparentTexture(
                    GuardianArtCatalog.GetUiTexture(assetName),
                    textureName + " Source"),
                runtimeHeight,
                textureName);
        }

        private static Texture2D MakeFramedTexture(
            Color fill,
            Color border,
            Color innerHighlight,
            string textureName)
        {
            const int size = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };

            var pixels = new Color32[size * size];
            Color lowerFill = GuardianTheme.Darken(fill, 0.035f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isOuterEdge = x == 0 || x == size - 1 || y == 0 || y == size - 1;
                    Color pixel = isOuterEdge
                        ? border
                        : (y == size - 2 ? innerHighlight : (y == 1 ? lowerFill : fill));
                    pixels[y * size + x] = pixel;
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D TrimTransparentTexture(Texture2D source, string textureName)
        {
            if (source == null || !source.isReadable)
            {
                return source;
            }

            Color32[] sourcePixels = source.GetPixels32();
            int minX = source.width;
            int minY = source.height;
            int maxX = -1;
            int maxY = -1;
            for (int y = 0; y < source.height; y++)
            {
                int row = y * source.width;
                for (int x = 0; x < source.width; x++)
                {
                    if (sourcePixels[row + x].a <= 8)
                    {
                        continue;
                    }

                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                }
            }

            if (maxX < minX || maxY < minY)
            {
                return source;
            }

            int width = maxX - minX + 1;
            int height = maxY - minY + 1;
            if (width == source.width && height == source.height)
            {
                return source;
            }

            var trimmedPixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                Array.Copy(
                    sourcePixels,
                    (minY + y) * source.width + minX,
                    trimmedPixels,
                    y * width,
                    width);
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(trimmedPixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D ClearConnectedLightBackground(
            Texture2D source,
            string textureName)
        {
            if (source == null || !source.isReadable)
            {
                return source;
            }

            int width = source.width;
            int height = source.height;
            Color32[] pixels = source.GetPixels32();
            var visited = new bool[pixels.Length];
            var queue = new Queue<int>();

            void EnqueueIfBackground(int index)
            {
                if (visited[index] || !IsLightNeutralBackgroundPixel(pixels[index]))
                {
                    return;
                }

                visited[index] = true;
                queue.Enqueue(index);
            }

            for (int x = 0; x < width; x++)
            {
                EnqueueIfBackground(x);
                EnqueueIfBackground((height - 1) * width + x);
            }
            for (int y = 1; y < height - 1; y++)
            {
                EnqueueIfBackground(y * width);
                EnqueueIfBackground(y * width + width - 1);
            }

            while (queue.Count > 0)
            {
                int index = queue.Dequeue();
                int x = index % width;
                int y = index / width;
                pixels[index].a = 0;

                if (x > 0) EnqueueIfBackground(index - 1);
                if (x + 1 < width) EnqueueIfBackground(index + 1);
                if (y > 0) EnqueueIfBackground(index - width);
                if (y + 1 < height) EnqueueIfBackground(index + width);
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static bool IsLightNeutralBackgroundPixel(Color32 pixel)
        {
            int minimum = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
            int maximum = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
            return pixel.a > 0 && minimum >= 218 && maximum - minimum <= 20;
        }

        private static Texture2D ResizeTextureToHeight(
            Texture2D source,
            int height,
            string textureName)
        {
            if (source == null)
            {
                return null;
            }

            int width = Mathf.Max(1, Mathf.RoundToInt(
                source.width * (height / (float)Mathf.Max(1, source.height))));
            return ResizeTexture(source, width, height, textureName);
        }

        private static Texture2D ResizeTexture(
            Texture2D source,
            int width,
            int height,
            string textureName)
        {
            if (source == null || !source.isReadable)
            {
                return source;
            }

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    pixels[y * width + x] = source.GetPixelBilinear(u, v);
                }
            }

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D ClearNineSliceCenter(
            Texture2D source,
            int left,
            int right,
            int top,
            int bottom,
            string textureName)
        {
            if (source == null || !source.isReadable)
            {
                return source;
            }

            int minX = Mathf.Clamp(left, 0, source.width);
            int maxX = Mathf.Clamp(source.width - right, minX, source.width);
            int minY = Mathf.Clamp(bottom, 0, source.height);
            int maxY = Mathf.Clamp(source.height - top, minY, source.height);
            Color32[] pixels = source.GetPixels32();
            for (int y = minY; y < maxY; y++)
            {
                int row = y * source.width;
                for (int x = minX; x < maxX; x++)
                {
                    pixels[row + x].a = 0;
                }
            }

            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D MakeTintedTexture(Texture2D source, float brightness, string textureName)
        {
            if (source == null || !source.isReadable)
            {
                return source;
            }

            Color32[] pixels = source.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 pixel = pixels[i];
                pixel.r = (byte)Mathf.Clamp(Mathf.RoundToInt(pixel.r * brightness), 0, 255);
                pixel.g = (byte)Mathf.Clamp(Mathf.RoundToInt(pixel.g * brightness), 0, 255);
                pixel.b = (byte)Mathf.Clamp(Mathf.RoundToInt(pixel.b * brightness), 0, 255);
                pixels[i] = pixel;
            }

            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static Texture2D MakePaletteMappedTexture(
            Texture2D source,
            Color shadow,
            Color body,
            Color highlight,
            string textureName)
        {
            if (source == null || !source.isReadable)
            {
                return source;
            }

            Color32[] pixels = source.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 sourcePixel = pixels[i];
                if (sourcePixel.a == 0)
                {
                    continue;
                }

                float sourceValue = Mathf.Max(
                    sourcePixel.r / 255f,
                    Mathf.Max(sourcePixel.g / 255f, sourcePixel.b / 255f));
                float mapped = Mathf.Clamp01((sourceValue - 0.02f) / 0.72f);
                Color target = mapped < 0.34f
                    ? Color.Lerp(shadow, body, mapped / 0.34f)
                    : Color.Lerp(body, highlight, (mapped - 0.34f) / 0.66f);
                target.a = sourcePixel.a / 255f;
                pixels[i] = target;
            }

            var texture = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false)
            {
                name = textureName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }

        private static void SetButtonTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            style.onNormal.textColor = color;
            style.onHover.textColor = color;
            style.onActive.textColor = color;
            style.onFocused.textColor = color;
        }

        private void DrawMainPanel(Rect rect, Color fill, Color border)
        {
            DrawTexturedPanel(rect, fill, border, mainPanelStyle, Color.white);
        }

        private void DrawOrnatePanel(Rect rect, Color fill, Color border)
        {
            DrawTexturedPanel(rect, fill, border, mainPanelStyle, Color.white);
        }

        private void DrawDescriptionPanel(Rect rect, Color fill, Color border)
        {
            DrawTexturedPanel(rect, fill, border, descriptionPanelStyle, Color.white);
        }

        private void DrawParchmentPanel(Rect rect)
        {
            DrawTexturedPanel(
                rect,
                GuardianTheme.Parchment,
                GuardianTheme.ParchmentEdge,
                parchmentPanelStyle,
                Color.white);
        }

        private void DrawParchmentInsetPanel(Rect rect)
        {
            DrawTexturedPanel(
                rect,
                GuardianTheme.ParchmentRaised,
                GuardianTheme.ParchmentEdge,
                parchmentInsetStyle,
                Color.white);
        }

        private void DrawNavyInsetPanel(Rect rect, Color fill, Color border)
        {
            DrawTexturedPanel(rect, fill, border, navyInsetStyle, Color.white);
        }

        private void DrawInnerNavyPanel(Rect rect, Color fill, Color border)
        {
            DrawTexturedPanel(rect, fill, border, innerNavyPanelStyle, Color.white);
        }

        private void DrawInnerNoticePanel(Rect rect, Color accent)
        {
            DrawTexturedPanel(
                rect,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.98f),
                accent,
                innerNavyPanelStyle,
                Color.white);
        }

        private void DrawNoticePanel(Rect rect, Color accent)
        {
            DrawTexturedPanel(
                rect,
                GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.98f),
                accent,
                noticeBannerStyle,
                Color.white);
        }

        private static void DrawTexturedPanel(
            Rect rect,
            Color fill,
            Color border,
            GUIStyle style,
            Color tint)
        {
            if (style == null || style.normal.background == null)
            {
                DrawPanel(rect, fill, GuardianTheme.WithAlpha(border, 0.82f));
                return;
            }

            Color previous = GUI.color;
            GUI.color = tint;
            GUI.Box(rect, GUIContent.none, style);
            GUI.color = previous;
        }

        private static void DrawPanel(Rect rect, Color fill, Color border)
        {
            DrawSolidRect(new Rect(rect.x - 1f, rect.y - 1f, rect.width + 2f, rect.height + 2f), border);
            DrawSolidRect(rect, fill);
        }

        private static void DrawSolidRect(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void DrawArt(Rect rect, Texture2D texture, ScaleMode scaleMode, Color tint)
        {
            if (texture == null)
            {
                return;
            }

            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(rect, texture, scaleMode, true);
            GUI.color = previous;
        }

        private static string NormalizeKingdomName(string value)
        {
            string normalized = (value ?? string.Empty).Trim();
            if (normalized.EndsWith("(플레이어)", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(0,
                    normalized.Length - "(플레이어)".Length).Trim();
            }
            return string.IsNullOrEmpty(normalized) ? "청록 왕국" : normalized;
        }

        private static string GetMenuTraitLabel(int index)
        {
            string[] labels = { "상업", "채광", "농업", "군사", "학술", "요새" };
            return labels[Mathf.Clamp(index, 0, labels.Length - 1)];
        }

        private static string GetAiDifficultyLabel(int index)
        {
            string[] labels = { "개척자", "군주", "정복자" };
            return labels[Mathf.Clamp(index, 0, labels.Length - 1)];
        }

        private static GuardianGameController.AiDifficulty GetMenuAiDifficulty(int index)
        {
            switch (Mathf.Clamp(index, 0, 2))
            {
                case 0: return GuardianGameController.AiDifficulty.Easy;
                case 2: return GuardianGameController.AiDifficulty.Hard;
                default: return GuardianGameController.AiDifficulty.Normal;
            }
        }

        private static string GetColorVisionModeLabel(GuardianColorVisionMode mode)
        {
            switch (mode)
            {
                case GuardianColorVisionMode.Deuteranopia: return "녹색약 보정";
                case GuardianColorVisionMode.Protanopia: return "적색약 보정";
                case GuardianColorVisionMode.Tritanopia: return "청황색약 보정";
                case GuardianColorVisionMode.HighContrast: return "고대비";
                default: return "표준";
            }
        }

        private PlayerState GetSelectedTradePartner()
        {
            if (game?.State?.Players == null || game.State.Players.Count <= 1)
            {
                tradePartnerPlayerId = -1;
                return null;
            }
            PlayerState selected = game.State.Players.FirstOrDefault(player =>
                player != null && player.PlayerId == tradePartnerPlayerId && player.PlayerId != 0);
            if (selected != null) return selected;
            selected = game.State.Players.FirstOrDefault(player =>
                player != null && player.PlayerId != 0);
            tradePartnerPlayerId = selected?.PlayerId ?? -1;
            return selected;
        }

        private void CycleTradePartner()
        {
            if (game?.State?.Players == null) return;
            List<PlayerState> partners = game.State.Players
                .Where(player => player != null && player.PlayerId != 0)
                .OrderBy(player => player.PlayerId)
                .ToList();
            if (partners.Count == 0)
            {
                tradePartnerPlayerId = -1;
                return;
            }
            int current = partners.FindIndex(player => player.PlayerId == tradePartnerPlayerId);
            tradePartnerPlayerId = partners[(current + 1 + partners.Count) % partners.Count].PlayerId;
        }

        private void ExecuteDirectTrade(int partnerPlayerId)
        {
            if (game.DirectTradeWithAI(partnerPlayerId))
            {
                GuardianFeedback.Play(GuardianFeedbackCue.Confirm);
            }
        }

        private string BuildMapLensLabel(TileVisualData data)
        {
            switch ((MapLens)Mathf.Clamp(mapLens, 0, (int)MapLens.Production))
            {
                case MapLens.Terrain:
                    if (data.TileId < 0 || data.TileId >= game.State.Tiles.Count)
                        return "지형 없음";
                    TileState terrainTile = game.State.Tiles[data.TileId];
                    return GuardianRules.GetTerrainDisplayName(terrainTile.Terrain) +
                           " · 이" + GuardianRules.GetTerrainMovementCost(terrainTile,
                               game.State.Config) + " · 방" +
                           GuardianRules.GetTerrainDefenseBonus(terrainTile,
                               game.State.Config);
                case MapLens.Resources:
                    return data.HasResource ? GetResourceDisplayName(data.ResourceType) : "없음";
                case MapLens.Territory:
                    return data.TerritoryOwnerId >= 0
                        ? GetOwnerShortId(data.TerritoryOwnerId)
                        : "중립";
                case MapLens.Military:
                    if (data.UnitCount <= 0) return "병력 없음";
                    return "병 " + data.UnitCount + " · 공 " + data.UnitAttackPower;
                case MapLens.Production:
                    if (data.IsProductionBlocked || data.ProductionBlocksRemaining > 0)
                        return "봉쇄 " + data.ProductionBlocksRemaining;
                    return data.CurrentProductionAmount > 0
                        ? GetResourceDisplayName(data.ResourceType) + " +" +
                          data.CurrentProductionAmount
                        : "생산 없음";
                default:
                    if (!data.HasResource) return string.Empty;
                    return data.CurrentProductionAmount > 0
                        ? GetResourceDisplayName(data.ResourceType) + " +" +
                          data.CurrentProductionAmount
                        : GetResourceDisplayName(data.ResourceType);
            }
        }

        private Color GetMapLensBaseColor(TileVisualData data)
        {
            switch ((MapLens)Mathf.Clamp(mapLens, 0, (int)MapLens.Production))
            {
                case MapLens.Terrain:
                    if (data.TileId < 0 || data.TileId >= game.State.Tiles.Count)
                        return data.BaseColor;
                    switch (game.State.Tiles[data.TileId].Terrain)
                    {
                        case TerrainType.Forest:
                            return Color.Lerp(data.BaseColor, new Color(0.12f, 0.38f, 0.20f), 0.46f);
                        case TerrainType.Hills:
                            return Color.Lerp(data.BaseColor, new Color(0.48f, 0.37f, 0.25f), 0.46f);
                        case TerrainType.Marsh:
                            return Color.Lerp(data.BaseColor, new Color(0.28f, 0.32f, 0.18f), 0.52f);
                        case TerrainType.Coast:
                            return Color.Lerp(data.BaseColor, new Color(0.18f, 0.43f, 0.56f), 0.50f);
                        default:
                            return Color.Lerp(data.BaseColor, new Color(0.55f, 0.50f, 0.32f), 0.22f);
                    }
                case MapLens.Territory:
                    return data.HasOwner
                        ? Color.Lerp(data.BaseColor, data.OwnerColor, 0.58f)
                        : Color.Lerp(data.BaseColor, GuardianTheme.BackgroundDeep, 0.42f);
                case MapLens.Military:
                    return data.UnitCount > 0 && data.HasUnitOwner
                        ? Color.Lerp(data.BaseColor, data.UnitOwnerColor, 0.62f)
                        : Color.Lerp(data.BaseColor, GuardianTheme.BackgroundDeep, 0.56f);
                case MapLens.Production:
                    if (data.IsProductionBlocked || data.ProductionBlocksRemaining > 0)
                        return Color.Lerp(data.BaseColor, GuardianTheme.ResourceMana, 0.58f);
                    return data.CurrentProductionAmount > 0
                        ? Color.Lerp(data.BaseColor, GuardianTheme.Teal, 0.42f)
                        : Color.Lerp(data.BaseColor, GuardianTheme.BackgroundDeep, 0.48f);
                case MapLens.Resources:
                    return Color.Lerp(data.BaseColor, Color.white, 0.08f);
                default:
                    return data.BaseColor;
            }
        }

        private string BuildSetupCandidateComparison(int tileIndex)
        {
            if (tileIndex < 0 || tileIndex >= game.State.Tiles.Count) return string.Empty;
            TileVisualData data = game.GetTileVisual(tileIndex);
            TileState tile = game.State.Tiles[tileIndex];
            int adjacentExpansionCount = game.State.Tiles.Count(candidate =>
                candidate != null && candidate != tile &&
                GuardianRules.Distance(tile.Coord, candidate.Coord) == 1);
            int defense = data.TerrainDefensePower;
            int score = adjacentExpansionCount + defense * 2;
            if (data.ResourceType == ResourceType.Iron ||
                data.ResourceType == ResourceType.Knowledge) score += 2;
            string recommendation = score >= 9 ? "추천 높음" : score >= 7 ? "추천 보통" : "확장 주의";
            string terrain = GuardianRules.GetTerrainDisplayName(tile.Terrain);
            int movement = GuardianRules.GetTerrainMovementCost(tile, game.State.Config);
            return GetResourceDisplayName(data.ResourceType) + " +1 · 인접 " +
                   adjacentExpansionCount + "칸 · " + recommendation + "\n" + terrain +
                   " 이동 " + movement + " · 방어 +" + defense;
        }

        private void DrawResultStatistics(Rect panel, List<PlayerRanking> rankings)
        {
            GUI.Label(new Rect(panel.x + 40f, panel.y + 18f, panel.width - 80f, 36f),
                "왕국별 최종 비교", parchmentMetricStyle);
            Rect header = new Rect(panel.x + 34f, panel.y + 56f, panel.width - 68f, 28f);
            GUI.Label(new Rect(header.x + 10f, header.y, 210f, header.height),
                "왕국", parchmentValueStyle);
            float metricStart = header.x + 220f;
            float metricWidth = (header.width - 230f) / 4f;
            string[] metricLabels = { "명성", "영토", "경제", "군사" };
            for (int i = 0; i < metricLabels.Length; i++)
            {
                GUI.Label(new Rect(metricStart + i * metricWidth, header.y,
                    metricWidth - 8f, header.height), metricLabels[i], parchmentCenteredStyle);
            }

            int count = Mathf.Min(game.State.Players != null ? game.State.Players.Count : 0, 4);
            int[] prestige = new int[count];
            int[] territory = new int[count];
            int[] economy = new int[count];
            int[] military = new int[count];
            for (int i = 0; i < count; i++)
            {
                PlayerState player = game.State.Players[i];
                if (player == null) continue;
                prestige[i] = game.GetVictoryPrestige(player.PlayerId);
                territory[i] = game.State.Tiles.Count(tile =>
                    GuardianRules.GetTerritoryOwnerId(game.State, tile) == player.PlayerId);
                int developed = game.State.Tiles.Count(tile => tile != null &&
                    tile.StructureOwnerId == player.PlayerId && tile.Structure != StructureType.None);
                economy[i] = Mathf.Max(0, player.Resources?.Total ?? 0) +
                             Mathf.Max(0, player.SuccessfulTrades) * 2 + developed;
                military[i] = player.Units != null
                    ? player.Units.Where(stack => stack != null).Sum(stack =>
                        Mathf.Max(0, stack.Count) * (stack.Type == UnitType.Knight ? 3 :
                            stack.Type == UnitType.Archer ? 2 : 1))
                    : 0;
            }
            int prestigeMax = Mathf.Max(1, prestige.DefaultIfEmpty(0).Max());
            int territoryMax = Mathf.Max(1, territory.DefaultIfEmpty(0).Max());
            int economyMax = Mathf.Max(1, economy.DefaultIfEmpty(0).Max());
            int militaryMax = Mathf.Max(1, military.DefaultIfEmpty(0).Max());
            float y = panel.y + 88f;
            for (int i = 0; i < count; i++)
            {
                PlayerState player = game.State.Players[i];
                if (player == null) continue;
                Rect row = new Rect(panel.x + 34f, y, panel.width - 68f, 52f);
                DrawParchmentInsetPanel(row);
                GUI.Label(new Rect(row.x + 10f, row.y + 5f, 210f, 42f),
                    GetCompactKingdomName(player.DisplayName), parchmentValueStyle);
                Color color = GuardianTheme.GetPlayerColor(player.PlayerId);
                DrawResultMetricBar(new Rect(row.x + 220f, row.y + 8f,
                    metricWidth - 8f, 36f), prestige[i], prestigeMax, color);
                DrawResultMetricBar(new Rect(row.x + 220f + metricWidth, row.y + 8f,
                    metricWidth - 8f, 36f), territory[i], territoryMax, color);
                DrawResultMetricBar(new Rect(row.x + 220f + metricWidth * 2f, row.y + 8f,
                    metricWidth - 8f, 36f), economy[i], economyMax, color);
                DrawResultMetricBar(new Rect(row.x + 220f + metricWidth * 3f, row.y + 8f,
                    metricWidth - 8f, 36f), military[i], militaryMax, color);
                y += 56f;
            }
        }

        private void DrawResultMetricBar(Rect rect, int value, int maximum, Color color)
        {
            DrawSolidRect(rect, GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.36f));
            float fill = rect.width * Mathf.Clamp01(value / (float)Mathf.Max(1, maximum));
            if (fill > 0f)
            {
                DrawSolidRect(new Rect(rect.x, rect.y, Mathf.Max(3f, fill), rect.height),
                    GuardianTheme.WithAlpha(color, 0.92f));
            }
            GUI.Label(rect, value.ToString(), parchmentCenteredStyle);
        }

        private string GetSaveSlotSummary(int slotIndex)
        {
            IReadOnlyList<GuardianGameController.SaveSlotMetadata> slots = game.GetSaveSlots();
            GuardianGameController.SaveSlotMetadata metadata = slots?.FirstOrDefault(slot =>
                slot != null && slot.SlotIndex == slotIndex);
            return GetSaveMetadataSummary(metadata);
        }

        private static string GetSaveMetadataSummary(
            GuardianGameController.SaveSlotMetadata metadata)
        {
            if (metadata == null || !metadata.Exists) return "비어 있음";
            if (metadata.IsCorrupt) return "손상됨 · 복구 필요";
            string time = "저장됨";
            if (metadata.SavedAtUtcTicks > 0)
            {
                try
                {
                    time = new DateTime(metadata.SavedAtUtcTicks, DateTimeKind.Utc)
                        .ToLocalTime().ToString("MM-dd HH:mm");
                }
                catch
                {
                    time = "시간 정보 없음";
                }
            }
            return "라운드 " + metadata.RoundNumber + " · " + metadata.Phase +
                   " · " + time + (metadata.UsesBackup ? " · 백업 복구" : string.Empty);
        }

        private void TrySaveSelectedSlot()
        {
            bool success = game.TrySaveToSlot(selectedSaveSlot,
                out GuardianGameController.PersistenceOperationResult result);
            // PersistenceCompleted is the single source of user-facing save feedback,
            // including automatic-save failures that are otherwise easy to miss.
            if (result == null)
            {
                ShowToast(success ? "저장했습니다." : "저장하지 못했습니다.");
            }
        }

        private void TryLoadSelectedSlot()
        {
            bool success = game.TryResumeFromSlot(selectedSaveSlot,
                out GuardianGameController.PersistenceOperationResult result);
            if (success)
            {
                showPauseMenu = false;
                ResetCamera();
            }
            else if (result == null)
            {
                ShowToast("불러오지 못했습니다.");
            }
        }

        private void TryLoadPreviousAutoSave()
        {
            bool success = game.TryResumePreviousAutoSave(
                out GuardianGameController.PersistenceOperationResult result);
            if (success)
            {
                showPauseMenu = false;
                ResetCamera();
            }
            else if (result == null)
            {
                ShowToast("이전 자동 저장을 복구하지 못했습니다.");
            }
        }

        private void RequestStartNewGame(GuardianGameController.NewGameOptions options)
        {
            if (options == null || game == null) return;
            GuardianGameController.SaveSlotMetadata autoSave = game.GetSaveSlots()
                ?.FirstOrDefault(slot => slot != null && slot.SlotIndex == 0 && slot.Exists);
            if (autoSave != null)
            {
                pendingNewGameOptions = options;
                confirmDialog = ConfirmDialog.NewGameOverwrite;
                confirmDialogDetail = "자동 저장(라운드 " + autoSave.RoundNumber + " · " +
                                      autoSave.Phase + ")이 있습니다. 새 게임을 시작하면 " +
                                      "현재 자동 저장은 이전 자동 저장 복구본으로 보존되고 새 진행으로 교체됩니다.";
                return;
            }
            StartPendingNewGame(options);
        }

        private void StartPendingNewGame(GuardianGameController.NewGameOptions options)
        {
            if (options == null || game == null) return;
            pendingNewGameOptions = null;
            showPauseMenu = false;
            showFinalMap = false;
            returnToPauseAfterHelp = false;
            tutorialAutoShownForSession = false;
            game.StartNewGame(options);
            ResetCamera();
        }

        private void OpenConfirmation(ConfirmDialog dialog, string detail)
        {
            confirmDialog = dialog;
            confirmDialogDetail = detail ?? string.Empty;
            if (!GuardianPlayerSettings.ConfirmDangerousActions)
            {
                ExecuteConfirmation();
            }
        }

        private void DrawConfirmationOverlay()
        {
            bool previousEnabled = GUI.enabled;
            GUI.enabled = true;
            DrawSolidRect(new Rect(0f, 0f, ReferenceWidth, ReferenceHeight),
                new Color(0f, 0f, 0f, 0.84f));
            Rect card = new Rect(590f, 294f, 740f, 492f);
            DrawDescriptionPanel(card, GuardianTheme.Surface, GuardianTheme.Danger);
            GUI.Label(new Rect(card.x + 62f, card.y + 28f, card.width - 124f, 54f),
                GetConfirmationTitle(confirmDialog), titleStyle);
            Rect detail = new Rect(card.x + 62f, card.y + 112f, card.width - 124f, 176f);
            DrawParchmentPanel(detail);
            GUI.Label(new Rect(detail.x + 34f, detail.y + 28f,
                detail.width - 68f, detail.height - 56f), confirmDialogDetail,
                parchmentCenteredStyle);
            if (GUI.Button(new Rect(card.x + 62f, card.y + 342f, 280f, 64f),
                    "취소", buttonStyle))
            {
                confirmDialog = ConfirmDialog.None;
                confirmDialogDetail = string.Empty;
                pendingNewGameOptions = null;
            }
            if (GUI.Button(new Rect(card.xMax - 342f, card.y + 342f, 280f, 64f),
                    "확인", dangerButtonStyle))
            {
                ExecuteConfirmation();
            }
            GUI.enabled = previousEnabled;
        }

        private static string GetConfirmationTitle(ConfirmDialog dialog)
        {
            switch (dialog)
            {
                case ConfirmDialog.EndPhase: return "남은 행동 포기";
                case ConfirmDialog.RestartGame: return "게임 다시 시작";
                case ConfirmDialog.ReturnToTitle: return "메인 메뉴로 이동";
                case ConfirmDialog.LoadGame: return "저장 게임 불러오기";
                case ConfirmDialog.QuitApplication: return "게임 종료";
                case ConfirmDialog.NewGameOverwrite: return "기존 자동 저장 보존";
                default: return "확인";
            }
        }

        private void ExecuteConfirmation()
        {
            ConfirmDialog action = confirmDialog;
            confirmDialog = ConfirmDialog.None;
            confirmDialogDetail = string.Empty;
            switch (action)
            {
                case ConfirmDialog.EndPhase:
                    game.NextPhase();
                    break;
                case ConfirmDialog.RestartGame:
                    showPauseMenu = false;
                    game.RestartGame();
                    ResetCamera();
                    break;
                case ConfirmDialog.ReturnToTitle:
                    showPauseMenu = false;
                    returnToPauseAfterHelp = false;
                    frontendScreen = FrontendScreen.Title;
                    game.ReturnToMenu();
                    break;
                case ConfirmDialog.LoadGame:
                    TryLoadSelectedSlot();
                    break;
                case ConfirmDialog.QuitApplication:
                    if (game != null && game.HasGame)
                    {
                        game.TrySaveCurrentGame(out _);
                    }
                    Application.Quit();
                    break;
                case ConfirmDialog.NewGameOverwrite:
                    StartPendingNewGame(pendingNewGameOptions);
                    break;
            }
        }

        private enum FrontendScreen
        {
            Title,
            NewGame,
        }

        private enum MapLens
        {
            Default,
            Terrain,
            Resources,
            Territory,
            Military,
            Production,
        }

        private enum TileInfoTab
        {
            Overview,
            Army,
            Actions,
        }

        private enum ConfirmDialog
        {
            None,
            EndPhase,
            RestartGame,
            ReturnToTitle,
            LoadGame,
            QuitApplication,
            NewGameOverwrite,
        }

    }
}
