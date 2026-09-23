using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace ContinentGuardian
{
    [DefaultExecutionOrder(-500)]
    public sealed class GuardianGameController : MonoBehaviour
    {
        private const int CurrentSaveVersion = 8;
        private const int InvaderRemovalSaveVersion = 3;
        private const int ActionTimerSaveVersion = 2;
        private const int PvPUnitOwnershipSaveVersion = 5;
        private const int PrestigeVictorySaveVersion = 6;
        private const int RecruitmentRulesSaveVersion = 7;
        private const int CapitalRemovalSaveVersion = 8;
        private const float DefaultActionTimeLimitSeconds = 60f;
        private const float MaximumActionTimerTickSeconds = 1f;
        private const int ActionTimerCheckpointIntervalSeconds = 10;
        private const int AutoSaveSlot = 0;
        private const int FirstManualSaveSlot = 1;
        private const int LastManualSaveSlot = 3;
        private const int MaximumAiActionEvents = 32;
        private const int MaximumSafeSerializedCounter = 1_000_000;
        private const int MaximumSafeUnitCount = 1_000;
        private const int MaximumSafeStatValue = 1_000;

        private static readonly HexCoord[] NeighborDirections =
        {
            new HexCoord(1, 0), new HexCoord(1, -1), new HexCoord(0, -1),
            new HexCoord(-1, 0), new HexCoord(-1, 1), new HexCoord(0, 1),
        };

        private static readonly ResourceType[] ResourceCycle =
        {
            ResourceType.Wood, ResourceType.Food, ResourceType.Stone,
            ResourceType.Iron, ResourceType.Knowledge,
        };

        private static readonly bool SuppressPersistenceForVisualCapture =
            Environment.GetCommandLineArgs().Any(argument =>
                string.Equals(argument, "-guardianCapture", StringComparison.OrdinalIgnoreCase));

        private GameState state;
        private readonly List<string> logs = new List<string>();
        private readonly HashSet<int> tradedPartnerIdsThisTradePhase = new HashSet<int>();
        private readonly Dictionary<int, int> highestRoadCountByPlayer = new Dictionary<int, int>();
        private string savePath;
        private int selectedTileIndex = -1;
        private int moveSourceTileIndex = -1;
        private int pendingMoveMilitiaCount;
        private int pendingMoveArcherCount;
        private int pendingMoveKnightCount;
        private int attackSourceTileIndex = -1;
        private readonly KingdomAttackSelection pendingAttackSelection =
            new KingdomAttackSelection();
        private int nextInvaderId = 1;
        private int lastPlayerCount = 3;
        private NewGameOptions lastNewGameOptions = new NewGameOptions();
        private AiDifficulty aiDifficulty = AiDifficulty.Normal;
        private int activeSaveSlot = AutoSaveSlot;
        private int actionTimerCheckpointSecond = -1;
        private int phaseAdvanceSuppressedFrame = -1;
        private bool hasGame;
        private bool isGameOver;
        private bool isActionTimerManuallyPaused;
        private bool isActionTimerFocusPaused;
        private bool isActionTimerApplicationPaused;
        private bool isActionTimerFaultPaused;
        private bool isActionTimeoutTransitioning;
        // Deep smoke tests may opt into real persistence only for an isolated temp path.
        // Normal DontSave/editor/capture objects remain unable to touch player saves.
        private bool allowTemporaryTestPersistence;
        private string resultTitle = string.Empty;
        private string resultBody = string.Empty;
        private KingdomAttackResult lastAttackResult;
        private readonly List<AiActionEvent> pendingAiActionEvents = new List<AiActionEvent>();
        private readonly List<ProductionGainEntry> lastProductionGains =
            new List<ProductionGainEntry>();
        private long nextAiActionEventSequence = 1L;
        private PersistenceOperationResult lastPersistenceResult =
            PersistenceOperationResult.NotAttempted();
        private ResourceType marketGive = ResourceType.Wood;
        private ResourceType marketWant = ResourceType.Food;

        public event Action StateChanged;
        public event Action<string> MessageRaised;
        public event Action<AiActionEvent> AiActionQueued;
        public event Action<PersistenceOperationResult> PersistenceCompleted;
        public event Action<IReadOnlyList<ProductionGainEntry>> ProductionResolved;

        public GameState State => state;
        public IReadOnlyList<string> Logs => logs;
        public bool HasGame => hasGame && state != null;
        public bool CanResume => !string.IsNullOrEmpty(savePath) &&
                                 (File.Exists(savePath) || File.Exists(GetBackupSavePath(savePath)));
        public bool IsUsingTemporaryAutomationPersistence =>
            allowTemporaryTestPersistence && IsPathUnderTemporaryRoot(savePath);
        public string TemporaryAutomationSavePath => IsUsingTemporaryAutomationPersistence
            ? savePath
            : string.Empty;
        public bool IsGameOver => isGameOver;
        public bool AwaitingMoveDestination => moveSourceTileIndex >= 0;
        public int MoveSourceTileIndex => AwaitingMoveDestination ? moveSourceTileIndex : -1;
        public int PendingMoveMilitiaCount => AwaitingMoveDestination
            ? pendingMoveMilitiaCount
            : 0;
        public int PendingMoveArcherCount => AwaitingMoveDestination
            ? pendingMoveArcherCount
            : 0;
        public int PendingMoveKnightCount => AwaitingMoveDestination
            ? pendingMoveKnightCount
            : 0;
        public int PendingMoveUnitCount => PendingMoveMilitiaCount + PendingMoveArcherCount +
                                           PendingMoveKnightCount;
        public int[] ValidMoveDestinationIndices => GetValidMoveDestinationIndices();
        public bool AwaitingAttackTarget => attackSourceTileIndex >= 0;
        public int AttackSourceTileIndex => AwaitingAttackTarget ? attackSourceTileIndex : -1;
        public int PendingAttackMilitiaCount => AwaitingAttackTarget
            ? pendingAttackSelection.MilitiaCount
            : 0;
        public int PendingAttackArcherCount => AwaitingAttackTarget
            ? pendingAttackSelection.ArcherCount
            : 0;
        public int PendingAttackKnightCount => AwaitingAttackTarget
            ? pendingAttackSelection.KnightCount
            : 0;
        public int PendingAttackUnitCount => AwaitingAttackTarget
            ? pendingAttackSelection.TotalCount
            : 0;
        public int[] ValidAttackTargetIndices => GetValidAttackTargetIndices();
        public KingdomAttackResult LastAttackResult => lastAttackResult;
        public float ActionTimeRemainingSeconds => state?.ActionTimeRemainingSeconds ?? 0f;
        public float ActionTimeLimitSeconds
        {
            get
            {
                float configured = state?.Config != null
                    ? state.Config.ActionPhaseTimeLimitSeconds
                    : DefaultActionTimeLimitSeconds;
                return float.IsNaN(configured) || float.IsInfinity(configured) || configured <= 0f
                    ? DefaultActionTimeLimitSeconds
                    : configured;
            }
        }
        public bool IsActionTimerPaused => isActionTimerManuallyPaused || isActionTimerFocusPaused ||
                                           isActionTimerApplicationPaused || isActionTimerFaultPaused;
        public bool HasActionTimerFault => isActionTimerFaultPaused;
        public bool IsActionTimerRunning => HasGame && !isGameOver &&
                                            state.Phase == GamePhase.Action &&
                                            !IsActionTimerPaused;
        public bool IsActionTimerWarning => HasGame && state.Phase == GamePhase.Action &&
                                            ActionTimeRemainingSeconds <= 10f;
        public float ActionTimerProgress01 => ActionTimeLimitSeconds <= 0f
            ? 0f
            : Mathf.Clamp01(ActionTimeRemainingSeconds / ActionTimeLimitSeconds);
        public bool CanConfirmStartingTerritory => HasGame && !isGameOver &&
                                                   state.Phase == GamePhase.Setup &&
                                                   IsStartingTerritoryCandidate(selectedTileIndex);
        private bool CanAdvancePhaseIgnoringFrame => HasGame && !isGameOver &&
                                                     !AwaitingMoveDestination &&
                                                     !AwaitingAttackTarget &&
                                                     state.Phase != GamePhase.Setup;
        public bool CanAdvancePhase => CanAdvancePhaseIgnoringFrame &&
                                       Time.frameCount != phaseAdvanceSuppressedFrame;
        public int SelectedTileIndex => selectedTileIndex;
        public bool CanHireMercenaries
        {
            get
            {
                return HasGame && !isGameOver && !AwaitingMoveDestination &&
                       !AwaitingAttackTarget &&
                       GuardianRules.CanHireMercenaries(state, 0, selectedTileIndex, out _);
            }
        }
        public bool CanAttackFromSelectedTile => CanAttackFromTile(selectedTileIndex);
        public bool CanMoveFromSelectedTile => CanMoveFromTile(selectedTileIndex);
        // Compatibility API for presentation and automation. Zero means unlimited.
        public int MaxRounds => 0;
        public bool HasRoundLimit => false;
        public bool InvaderSystemEnabled => false;
        public int PrestigeVictoryTarget => GuardianRules.PrestigeVictoryTarget;
        public VictoryResult CurrentVictoryResult => HasGame
            ? GuardianRules.EvaluateVictory(state)
            : null;
        public ResourceType MarketGive => marketGive;
        public ResourceType MarketWant => marketWant;
        public string ResultTitle => resultTitle;
        public string ResultBody => resultBody;
        public AiDifficulty CurrentAiDifficulty => aiDifficulty;
        public int ActiveSaveSlot => activeSaveSlot;
        public PersistenceOperationResult LastPersistenceResult => lastPersistenceResult;
        public IReadOnlyList<AiActionEvent> PendingAiActionEvents => pendingAiActionEvents;
        public IReadOnlyList<ProductionGainEntry> LastProductionGains => lastProductionGains;

        public bool CanMoveFromTile(int tileIndex)
        {
            return HasGame && !isGameOver && !AwaitingMoveDestination &&
                   !AwaitingAttackTarget && state.Phase == GamePhase.Action &&
                   state.FindPlayer(0)?.ActionsRemaining > 0 && state.Tiles != null &&
                   tileIndex >= 0 && tileIndex < state.Tiles.Count &&
                   Enumerable.Range(0, state.Tiles.Count).Any(index =>
                       GetMovableStacksForDestination(0, tileIndex, index).Count > 0);
        }

        public bool CanAttackFromTile(int tileIndex)
        {
            return HasGame && !isGameOver && !AwaitingMoveDestination &&
                   !AwaitingAttackTarget && state.Phase == GamePhase.Action &&
                   state.FindPlayer(0)?.ActionsRemaining >=
                       GuardianRules.KingdomAttackActionCost && state.Tiles != null &&
                   tileIndex >= 0 && tileIndex < state.Tiles.Count &&
                   GuardianRules.IsKingdomAttackSource(state, 0, tileIndex) &&
                   HasKingdomAttackTarget(0, tileIndex);
        }

        public bool CanRecruit(UnitType unitType, out string failureReason)
        {
            if (!HasGame || isGameOver)
            {
                failureReason = "진행 중인 게임이 없습니다.";
                return false;
            }
            if (AwaitingMoveDestination || AwaitingAttackTarget)
            {
                failureReason = "대기 중인 병력 명령을 먼저 완료하거나 취소하세요.";
                return false;
            }
            return GuardianRules.CanRecruit(state, 0, selectedTileIndex, unitType,
                out failureReason);
        }

        public string GetRecruitmentFailureReason(UnitType unitType)
        {
            return CanRecruit(unitType, out string failureReason)
                ? string.Empty
                : failureReason;
        }

        public ResourceWallet GetRecruitmentCost(UnitType unitType)
        {
            PlayerState human = HasGame ? state.FindPlayer(0) : null;
            return GuardianRules.GetUnitCost(unitType, human, state?.Config);
        }

        public int[] GetMercenaryTargetTileIndices()
        {
            if (!HasGame || isGameOver || AwaitingMoveDestination || AwaitingAttackTarget ||
                state.Phase != GamePhase.Action || state.Tiles == null)
            {
                return Array.Empty<int>();
            }

            return state.Tiles.Select((tile, index) => index)
                .Where(IsMercenaryTarget)
                .ToArray();
        }

        public bool IsMercenaryTarget(int tileIndex)
        {
            return HasGame && !isGameOver && !AwaitingMoveDestination &&
                   !AwaitingAttackTarget &&
                   state.Phase == GamePhase.Action &&
                   GuardianRules.IsMercenaryRaidTarget(state, 0, tileIndex);
        }

        public int GetProductionBlocksRemaining(int tileIndex)
        {
            return HasGame && state.Tiles != null && tileIndex >= 0 && tileIndex < state.Tiles.Count
                ? Mathf.Max(0, state.Tiles[tileIndex].ProductionDisabledRoundsRemaining)
                : 0;
        }

        public int GetTileProductionAmount(int tileIndex)
        {
            return HasGame && state.Tiles != null && tileIndex >= 0 && tileIndex < state.Tiles.Count
                ? GuardianRules.GetTileProductionAmount(state, state.Tiles[tileIndex])
                : 0;
        }

        public string GetTileProductionLabel(int tileIndex)
        {
            if (!HasGame || state.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count)
            {
                return string.Empty;
            }

            TileState tile = state.Tiles[tileIndex];
            int ownerId = GuardianRules.GetTerritoryOwnerId(state, tile);
            int amount = GuardianRules.GetTileProductionAmount(state, tile);
            return BuildTileProductionLabel(tile, ownerId, amount);
        }

        public string NextPhaseLabel
        {
            get
            {
                if (state == null) return "다음 단계";
                switch (state.Phase)
                {
                    case GamePhase.Setup: return "시작 영지를 먼저 확정하세요";
                    case GamePhase.Production: return "교역 단계로";
                    case GamePhase.Trade: return "행동 단계로";
                    case GamePhase.Action: return "행동 종료 · 라운드 정산";
                    case GamePhase.RoundEnd: return "다음 라운드 · 자원 생산";
                    default: return "다음 단계";
                }
            }
        }

        private void Awake()
        {
            savePath = GetDefaultSavePath();
            isActionTimerFocusPaused = !Application.isFocused;
        }

        public bool TryUseTemporaryAutomationPersistence(string candidatePath,
            out string failureReason)
        {
            failureReason = string.Empty;
            if (!IsPathUnderTemporaryRoot(candidatePath))
            {
                failureReason = "Automation save path must be located under the operating-system Temp folder.";
                return false;
            }

            savePath = Path.GetFullPath(candidatePath);
            activeSaveSlot = AutoSaveSlot;
            allowTemporaryTestPersistence = true;
            return true;
        }

        public void RestoreDefaultPersistencePath()
        {
            allowTemporaryTestPersistence = false;
            savePath = GetDefaultSavePath();
            activeSaveSlot = AutoSaveSlot;
        }

        public bool CommitTemporaryAutomationStateChange()
        {
            if (!HasGame || !IsUsingTemporaryAutomationPersistence) return false;
            bool saved = TrySaveGameToPath(savePath, activeSaveSlot, out _);
            NotifyChanged();
            return saved;
        }

        private void Update()
        {
            TickActionTimer(Time.unscaledDeltaTime);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            SetFocusTimerPaused(!hasFocus);
        }

        private void OnApplicationPause(bool paused)
        {
            SetApplicationTimerPaused(paused);
            if (paused && HasGame) SaveGame();
        }

        private void OnApplicationQuit()
        {
            if (HasGame) SaveGame();
        }

        public void StartNewGame(int playerCount)
        {
            StartNewGame(new NewGameOptions
            {
                PlayerCount = playerCount,
            });
        }

        public void StartNewGame(NewGameOptions options)
        {
            NewGameOptions normalizedOptions = NormalizeNewGameOptions(options);
            lastNewGameOptions = normalizedOptions.Copy();
            PreservePreviousAutoSave();
            lastPlayerCount = normalizedOptions.PlayerCount;
            aiDifficulty = normalizedOptions.AiDifficulty;
            activeSaveSlot = AutoSaveSlot;
            if (!IsUsingTemporaryAutomationPersistence)
            {
                savePath = GetSaveSlotPath(AutoSaveSlot);
            }
            state = CreateInitialState(normalizedOptions);
            selectedTileIndex = -1;
            ClearPendingMove();
            ClearPendingAttack();
            nextInvaderId = 1;
            actionTimerCheckpointSecond = -1;
            phaseAdvanceSuppressedFrame = -1;
            hasGame = true;
            isGameOver = false;
            isActionTimerManuallyPaused = false;
            isActionTimerFocusPaused = !Application.isFocused;
            isActionTimerFaultPaused = false;
            isActionTimeoutTransitioning = false;
            resultTitle = string.Empty;
            resultBody = string.Empty;
            lastAttackResult = null;
            pendingAiActionEvents.Clear();
            lastProductionGains.Clear();
            nextAiActionEventSequence = 1L;
            marketGive = ResourceType.Wood;
            marketWant = ResourceType.Food;
            logs.Clear();
            tradedPartnerIdsThisTradePhase.Clear();
            highestRoadCountByPlayer.Clear();
            foreach (PlayerState player in state.Players)
            {
                highestRoadCountByPlayer[player.PlayerId] = CountRoads(player.PlayerId);
            }

            AddLog(lastPlayerCount + "개 왕국이 영토 개척 경쟁을 시작했습니다. " +
                   "강조된 외곽에서 시작 영지를 선택하세요.");
            SaveGame();
            NotifyChanged();
        }

        public bool IsStartingTerritoryCandidate(int tileIndex)
        {
            return HasGame && state.Phase == GamePhase.Setup &&
                   tileIndex >= 0 && tileIndex < state.Tiles.Count &&
                   IsStartingTerritoryCandidate(state.Tiles[tileIndex]);
        }

        public int[] GetStartingTerritoryCandidateIndices()
        {
            if (!HasGame || state.Phase != GamePhase.Setup || state.Tiles == null)
            {
                return Array.Empty<int>();
            }

            return state.Tiles
                .Select((tile, index) => new { Tile = tile, Index = index })
                .Where(item => IsStartingTerritoryCandidate(item.Tile))
                .OrderBy(item => item.Tile.Coord)
                .ThenBy(item => item.Tile.Resource)
                .Select(item => item.Index)
                .ToArray();
        }

        public void ConfirmStartingTerritory()
        {
            if (!HasGame || isGameOver)
            {
                RaiseMessage("먼저 새 게임을 시작하세요.");
                return;
            }
            if (state.Phase != GamePhase.Setup)
            {
                RaiseMessage("시작 영지 배치는 준비 단계에서만 확정할 수 있습니다.");
                return;
            }
            if (!IsStartingTerritoryCandidate(selectedTileIndex))
            {
                RaiseMessage("강조된 가장 바깥 고리의 미소유 자원 타일을 선택하세요.");
                return;
            }
            if (!IsSetupPlacementEmpty())
            {
                RaiseMessage("부분 배치된 준비 상태에서는 시작 영지를 확정할 수 없습니다. 새 게임을 시작하세요.");
                return;
            }

            var plannedPlacements = new List<KeyValuePair<int, int>>
            {
                new KeyValuePair<int, int>(0, selectedTileIndex),
            };
            PlayerState[] aiPlayers = state.Players
                .Where(player => player.PlayerId != 0)
                .OrderBy(player => player.PlayerId)
                .ToArray();
            int[] aiTileIndices = FindOptimalStartingTerritoryCombination(
                selectedTileIndex, aiPlayers.Length);
            if (aiTileIndices.Length != aiPlayers.Length)
            {
                RaiseMessage("모든 왕국을 배치할 시작 영지가 부족합니다.");
                return;
            }
            for (int i = 0; i < aiPlayers.Length; i++)
            {
                plannedPlacements.Add(new KeyValuePair<int, int>(
                    aiPlayers[i].PlayerId, aiTileIndices[i]));
            }

            foreach (KeyValuePair<int, int> placement in plannedPlacements)
            {
                PlaceStartingTerritory(state.FindPlayer(placement.Key), state.Tiles[placement.Value]);
            }
            highestRoadCountByPlayer.Clear();
            foreach (PlayerState player in state.Players)
            {
                highestRoadCountByPlayer[player.PlayerId] = CountRoads(player.PlayerId);
            }

            AddLog("모든 왕국의 시작 영지가 확정되었습니다.");
            EnterProductionPhase();
            SaveGame();
            NotifyChanged();
        }

        public void RestartGame()
        {
            StartNewGame(lastNewGameOptions?.Copy() ?? new NewGameOptions
            {
                PlayerCount = lastPlayerCount,
                AiDifficulty = aiDifficulty,
            });
        }

        public void ReturnToMenu()
        {
            if (HasGame && !isGameOver)
            {
                SaveGame();
            }
            hasGame = false;
            isGameOver = false;
            ClearPendingMove();
            ClearPendingAttack();
            actionTimerCheckpointSecond = -1;
            phaseAdvanceSuppressedFrame = -1;
            isActionTimerManuallyPaused = false;
            isActionTimeoutTransitioning = false;
            resultTitle = string.Empty;
            resultBody = string.Empty;
            lastAttackResult = null;
            pendingAiActionEvents.Clear();
            lastProductionGains.Clear();
            NotifyChanged();
        }

        public void ResumeGame()
        {
            if (!CanResume)
            {
                RaiseMessage("이어갈 저장 파일이 없습니다.");
                CompletePersistence(PersistenceOperation.Load, false, activeSaveSlot,
                    savePath, "이어갈 저장 파일이 없습니다.");
                return;
            }

            try
            {
                SaveEnvelope envelope;
                bool recoveredFromBackup = false;
                try
                {
                    envelope = ReadAndNormalizeSaveEnvelope(savePath);
                }
                catch (Exception mainException)
                {
                    string backupPath = GetBackupSavePath(savePath);
                    if (!File.Exists(backupPath)) throw;
                    Debug.LogWarning("[Continent Guardian] Main save was invalid; trying backup: " +
                                     mainException.Message);
                    envelope = ReadAndNormalizeSaveEnvelope(backupPath);
                    recoveredFromBackup = true;
                }

                // ReadAndNormalizeSaveEnvelope validates and normalizes a detached candidate.
                // Commit it only after the main/backup selection has succeeded so a rejected
                // save can never replace the currently running in-memory game.
                state = envelope.State;
                selectedTileIndex = Mathf.Clamp(envelope.SelectedTileIndex, -1, state.Tiles.Count - 1);
                nextInvaderId = 1;
                lastPlayerCount = state.Players.Count;
                aiDifficulty = Enum.IsDefined(typeof(AiDifficulty), envelope.AiDifficulty)
                    ? envelope.AiDifficulty
                    : AiDifficulty.Normal;
                activeSaveSlot = IsValidSaveSlot(envelope.SaveSlot)
                    ? envelope.SaveSlot
                    : ResolveSaveSlotFromPath(savePath);
                lastNewGameOptions = BuildResumeNewGameOptions(state, aiDifficulty);
                logs.Clear();
                bool migratedFromInvaderRules = envelope.SaveVersion < InvaderRemovalSaveVersion;
                bool needsSaveUpgrade = envelope.SaveVersion < CurrentSaveVersion ||
                                        envelope.PrestigeTargetWasNormalized ||
                                        envelope.TerminalPhaseWasNormalized ||
                                        envelope.RecruitmentConfigWasNormalized ||
                                        envelope.MapGenerationWasNormalized ||
                                        envelope.TechnologyChoicesWereMigrated ||
                                        envelope.TerrainWasNormalized;
                if (!migratedFromInvaderRules && envelope.Logs != null)
                {
                    logs.AddRange(envelope.Logs.Take(20));
                }
                tradedPartnerIdsThisTradePhase.Clear();
                if (state.Phase == GamePhase.Trade && envelope.TradedPartnerIdsThisTradePhase != null)
                {
                    foreach (int playerId in envelope.TradedPartnerIdsThisTradePhase)
                    {
                        if (state.FindPlayer(playerId) != null && playerId != 0)
                        {
                            tradedPartnerIdsThisTradePhase.Add(playerId);
                        }
                    }
                }
                highestRoadCountByPlayer.Clear();
                foreach (PlayerState player in state.Players)
                {
                    RoadCountRecord savedRecord = envelope.HighestRoadCounts?.FirstOrDefault(
                        record => record != null && record.PlayerId == player.PlayerId);
                    highestRoadCountByPlayer[player.PlayerId] = Mathf.Max(
                        CountRoads(player.PlayerId), savedRecord?.HighestRoadCount ?? 0);
                }
                isGameOver = false;
                hasGame = true;
                ClearPendingMove();
                ClearPendingAttack();
                actionTimerCheckpointSecond = state.Phase == GamePhase.Action
                    ? Mathf.CeilToInt(state.ActionTimeRemainingSeconds)
                    : -1;
                isActionTimerManuallyPaused = false;
                isActionTimerFocusPaused = !Application.isFocused;
                isActionTimerFaultPaused = false;
                isActionTimeoutTransitioning = false;
                phaseAdvanceSuppressedFrame = -1;
                RebuildOccupancyFlags();
                resultTitle = string.Empty;
                resultBody = string.Empty;
                lastAttackResult = null;
                pendingAiActionEvents.Clear();
                lastProductionGains.Clear();
                nextAiActionEventSequence = Math.Max(1L, envelope.NextAiActionEventSequence);
                if (migratedFromInvaderRules)
                {
                    AddLog("침략자 없는 무제한 라운드 규칙으로 저장을 전환했습니다.");
                }
                if (envelope.SaveVersion < PvPUnitOwnershipSaveVersion)
                {
                    AddLog("왕국 간 전투 규칙에 맞춰 병력 위치와 유지비를 전환했습니다.");
                }
                if (envelope.SaveVersion < RecruitmentRulesSaveVersion)
                {
                    AddLog("새 병력 모집 장소·비용·기사단 영향력 규칙으로 저장을 전환했습니다.");
                }
                if (envelope.TechnologyChoicesWereMigrated)
                {
                    AddLog("기존 연구 진행도를 경제·군사·방어 기술 계열 선택으로 전환했습니다.");
                }
                if (envelope.TerrainWasNormalized)
                {
                    AddLog("기존 지도를 평야·숲·언덕·습지·해안 지형 규칙으로 전환했습니다.");
                }
                AddLog(recoveredFromBackup
                    ? "백업 저장에서 원정대를 복구했습니다."
                    : "저장된 원정대를 불러왔습니다.");
                VictoryResult resumedVictory = GuardianRules.EvaluateVictory(state);
                bool restoredVictoryState = resumedVictory.IsGameOver &&
                                            state.Phase != GamePhase.Finished;
                if (resumedVictory.IsGameOver)
                {
                    ApplyPrestigeVictory(resumedVictory, false);
                }
                if (recoveredFromBackup || needsSaveUpgrade || restoredVictoryState)
                {
                    SaveGame();
                }
                if (recoveredFromBackup)
                {
                    RaiseMessage("주 저장 파일이 손상되어 백업 저장을 복구했습니다.");
                }
                CompletePersistence(PersistenceOperation.Load, true, activeSaveSlot,
                    recoveredFromBackup ? GetBackupSavePath(savePath) : savePath,
                    recoveredFromBackup ? "백업 저장을 복구했습니다." : "저장된 게임을 불러왔습니다.");
                NotifyChanged();
            }
            catch (Exception exception)
            {
                // Invalid/corrupt/future save data is a recoverable user-data problem, not an
                // unhandled gameplay exception. Keep the existing runtime state intact and
                // report it without poisoning the Editor/Player error stream.
                Debug.LogWarning("[Continent Guardian] Resume failed: " + exception.Message);
                RaiseMessage("저장 파일을 불러오지 못했습니다.");
                CompletePersistence(PersistenceOperation.Load, false, activeSaveSlot,
                    savePath, "저장 파일을 불러오지 못했습니다: " + exception.Message);
            }
        }

        public bool TryResumeFromSlot(int slotIndex, out PersistenceOperationResult result)
        {
            if (!IsValidSaveSlot(slotIndex))
            {
                result = CompletePersistence(PersistenceOperation.Load, false, slotIndex,
                    string.Empty, "저장 슬롯은 0~3만 사용할 수 있습니다.");
                return false;
            }
            string previousPath = savePath;
            int previousSlot = activeSaveSlot;
            string targetPath = GetSaveSlotPath(slotIndex);
            savePath = targetPath;
            activeSaveSlot = slotIndex;
            ResumeGame();
            result = lastPersistenceResult.Copy();
            if (result.Operation == PersistenceOperation.Load && result.Success)
            {
                savePath = GetSaveSlotPath(AutoSaveSlot);
                activeSaveSlot = AutoSaveSlot;
                return true;
            }

            savePath = previousPath;
            activeSaveSlot = previousSlot;
            return false;
        }

        public void NextPhase()
        {
            bool isInternalTimeoutAdvance = isActionTimeoutTransitioning && state != null &&
                                            state.Phase == GamePhase.Action;
            if (!CanAdvancePhase &&
                !(isInternalTimeoutAdvance && CanAdvancePhaseIgnoringFrame))
            {
                RaiseMessage(AwaitingMoveDestination ? "먼저 병력 이동 목적지를 선택하세요." :
                    AwaitingAttackTarget ? "먼저 공격 대상을 선택하세요." :
                    state != null && state.Phase == GamePhase.Setup
                        ? "시작 영지를 선택하고 확정해야 다음 단계로 진행할 수 있습니다."
                        : "지금은 진행할 수 없습니다.");
                return;
            }

            switch (state.Phase)
            {
                case GamePhase.Production:
                    state.Phase = GamePhase.Trade;
                    tradedPartnerIdsThisTradePhase.Clear();
                    AddLog("교역이 열렸습니다. 중립 시장이나 AI 왕국과 자원을 교환할 수 있습니다.");
                    break;

                case GamePhase.Trade:
                    state.Phase = GamePhase.Action;
                    state.ActionTimeRemainingSeconds = ActionTimeLimitSeconds;
                    actionTimerCheckpointSecond = Mathf.CeilToInt(
                        state.ActionTimeRemainingSeconds);
                    for (int i = 0; i < state.Players.Count; i++)
                    {
                        PlayerState phasePlayer = state.Players[i];
                        phasePlayer.ActionsRemaining = phasePlayer.PlayerId == 0
                            ? state.Config.ActionsPerRound
                            : GetAiActionsPerRound();
                    }
                    AddLog("행동 단계: 플레이어 " + state.Config.ActionsPerRound +
                           "회 · AI " + GetAiActionsPerRound() + "회(" +
                           GetAiDifficultyName(aiDifficulty) + ") · 제한 시간 " +
                           Mathf.CeilToInt(ActionTimeLimitSeconds) + "초입니다.");
                    break;

                case GamePhase.Action:
                    state.ActionTimeRemainingSeconds = 0f;
                    actionTimerCheckpointSecond = -1;
                    RunAiTurns();
                    state.Phase = GamePhase.RoundEnd;
                    ResolveRoundEnd();
                    isActionTimerFaultPaused = false;
                    break;

                case GamePhase.RoundEnd:
                    if (state.RoundNumber < int.MaxValue)
                    {
                        state.RoundNumber = GuardianRules.SaturatingAddCounter(
                            state.RoundNumber, 1);
                    }
                    else
                    {
                        AddLog("라운드 번호가 표시 상한에 도달했지만 게임은 계속됩니다.");
                    }
                    EnterProductionPhase();
                    break;
            }

            SaveGame();
            NotifyChanged();
        }

        public void TickActionTimer(float unscaledDeltaTime)
        {
            if (!IsActionTimerRunning || isActionTimeoutTransitioning ||
                unscaledDeltaTime <= 0f || float.IsNaN(unscaledDeltaTime) ||
                float.IsInfinity(unscaledDeltaTime))
            {
                return;
            }

            float safeDelta = Mathf.Min(unscaledDeltaTime, MaximumActionTimerTickSeconds);
            state.ActionTimeRemainingSeconds = Mathf.Max(0f,
                state.ActionTimeRemainingSeconds - safeDelta);
            if (state.ActionTimeRemainingSeconds <= 0f)
            {
                isActionTimeoutTransitioning = true;
                try
                {
                    bool canceledMove = AwaitingMoveDestination;
                    bool canceledAttack = AwaitingAttackTarget;
                    ClearPendingMove();
                    ClearPendingAttack();
                    phaseAdvanceSuppressedFrame = Time.frameCount;
                    AddLog("행동 시간이 종료되었습니다." +
                           (canceledMove ? " 대기 중이던 병력 이동을 취소했습니다." :
                               canceledAttack ? " 대기 중이던 왕국 공격을 취소했습니다." :
                               string.Empty));
                    // Reuse the normal Action -> RoundEnd transition so AI turns,
                    // settlement, persistence, and StateChanged are committed once.
                    NextPhase();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                    state.ActionTimeRemainingSeconds = 1f;
                    actionTimerCheckpointSecond = 1;
                    isActionTimerFaultPaused = true;
                    AddLog("자동 라운드 정산 중 오류가 발생해 행동 타이머를 안전하게 멈췄습니다.");
                    RaiseMessage("자동 정산 중 오류가 발생했습니다. 상태를 보존하고 타이머를 멈췄습니다.");
                    SaveGame();
                    NotifyChanged();
                }
                finally
                {
                    isActionTimeoutTransitioning = false;
                }
                return;
            }

            int remainingSecond = Mathf.CeilToInt(state.ActionTimeRemainingSeconds);
            if (actionTimerCheckpointSecond < 0)
            {
                actionTimerCheckpointSecond = remainingSecond;
            }
            else if (remainingSecond <= actionTimerCheckpointSecond -
                     ActionTimerCheckpointIntervalSeconds)
            {
                actionTimerCheckpointSecond = remainingSecond;
                SaveGame();
            }
        }

        public void SetActionTimerPaused(bool paused)
        {
            if (isActionTimerManuallyPaused == paused) return;
            isActionTimerManuallyPaused = paused;
            NotifyChanged();
        }

        private void SetApplicationTimerPaused(bool paused)
        {
            if (isActionTimerApplicationPaused == paused) return;
            isActionTimerApplicationPaused = paused;
            NotifyChanged();
        }

        private void SetFocusTimerPaused(bool paused)
        {
            if (isActionTimerFocusPaused == paused) return;
            isActionTimerFocusPaused = paused;
            NotifyChanged();
        }

        public void SelectTile(int tileId)
        {
            if (!HasGame || isGameOver)
            {
                return;
            }

            if (tileId < 0 || tileId >= state.Tiles.Count)
            {
                RaiseMessage("존재하지 않는 지도 타일입니다.");
                return;
            }

            if (AwaitingMoveDestination)
            {
                TryCompleteMove(tileId);
                return;
            }
            if (AwaitingAttackTarget)
            {
                TryCompleteKingdomAttack(tileId);
                return;
            }

            selectedTileIndex = tileId;
            if (state.Phase == GamePhase.Setup) SaveGame();
            NotifyChanged();
        }

        public bool IsValidMoveDestination(int tileIndex)
        {
            return CanMovePendingSelectionTo(tileIndex);
        }

        public int GetPendingMovePathCost(int tileIndex)
        {
            if (!AwaitingMoveDestination || !HasGame || state.Tiles == null ||
                tileIndex < 0 || tileIndex >= state.Tiles.Count)
            {
                return -1;
            }
            return GuardianRules.GetMinimumMovementPointCost(state, 0,
                moveSourceTileIndex, tileIndex, false);
        }

        public int GetPendingMovePointBudget()
        {
            if (!AwaitingMoveDestination || !HasGame) return 0;
            var budgets = new List<int>(3);
            if (pendingMoveMilitiaCount > 0)
                budgets.Add(GuardianRules.GetUnitMovementPoints(state, 0,
                    UnitType.Militia, moveSourceTileIndex));
            if (pendingMoveArcherCount > 0)
                budgets.Add(GuardianRules.GetUnitMovementPoints(state, 0,
                    UnitType.Archer, moveSourceTileIndex));
            if (pendingMoveKnightCount > 0)
                budgets.Add(GuardianRules.GetUnitMovementPoints(state, 0,
                    UnitType.Knight, moveSourceTileIndex));
            return budgets.Count == 0 ? 0 : budgets.Min();
        }

        public bool CanMoveTo(int tileIndex)
        {
            return IsValidMoveDestination(tileIndex);
        }

        public void CancelMove()
        {
            if (!AwaitingMoveDestination) return;
            ClearPendingMove();
            RaiseMessage("병력 이동을 취소했습니다.");
            NotifyChanged();
        }

        public int GetPendingMoveAvailableCount(UnitType unitType)
        {
            if (!AwaitingMoveDestination || !HasGame || state.Players == null ||
                state.Players.Count == 0 || moveSourceTileIndex < 0 ||
                moveSourceTileIndex >= state.Tiles.Count)
            {
                return 0;
            }

            return GetUnitCountAt(state.Players[0], state.Tiles[moveSourceTileIndex].Coord,
                unitType);
        }

        public int GetPendingMoveSelectedCount(UnitType unitType)
        {
            if (!AwaitingMoveDestination) return 0;
            switch (unitType)
            {
                case UnitType.Militia: return pendingMoveMilitiaCount;
                case UnitType.Archer: return pendingMoveArcherCount;
                case UnitType.Knight: return pendingMoveKnightCount;
                default: return 0;
            }
        }

        public bool TrySetPendingMoveSelection(int militiaCount, int archerCount,
            int knightCount, out string failureReason)
        {
            failureReason = string.Empty;
            if (!AwaitingMoveDestination || !HasGame || isGameOver ||
                state.Phase != GamePhase.Action)
            {
                failureReason = "먼저 병력이 있는 타일에서 병력 이동을 시작하세요.";
                return false;
            }
            if (militiaCount < 0 || archerCount < 0 || knightCount < 0)
            {
                failureReason = "이동 병력 수는 0명 이상이어야 합니다.";
                return false;
            }

            int availableMilitia = GetPendingMoveAvailableCount(UnitType.Militia);
            int availableArcher = GetPendingMoveAvailableCount(UnitType.Archer);
            int availableKnight = GetPendingMoveAvailableCount(UnitType.Knight);
            if (militiaCount > availableMilitia || archerCount > availableArcher ||
                knightCount > availableKnight)
            {
                failureReason = "출발 타일에 있는 병력 수보다 많이 선택할 수 없습니다.";
                return false;
            }

            pendingMoveMilitiaCount = militiaCount;
            pendingMoveArcherCount = archerCount;
            pendingMoveKnightCount = knightCount;
            NotifyChanged();
            return true;
        }

        public void AdjustPendingMoveUnitCount(UnitType unitType, int delta)
        {
            if (!AwaitingMoveDestination || delta == 0) return;
            int current = GetPendingMoveSelectedCount(unitType);
            int available = GetPendingMoveAvailableCount(unitType);
            int requested = Mathf.Clamp(current + delta, 0, available);
            if (requested == current) return;

            int militia = pendingMoveMilitiaCount;
            int archer = pendingMoveArcherCount;
            int knight = pendingMoveKnightCount;
            switch (unitType)
            {
                case UnitType.Militia: militia = requested; break;
                case UnitType.Archer: archer = requested; break;
                case UnitType.Knight: knight = requested; break;
                default: return;
            }
            TrySetPendingMoveSelection(militia, archer, knight, out _);
        }

        public void SelectAllPendingMoveUnits()
        {
            if (!AwaitingMoveDestination) return;
            TrySetPendingMoveSelection(
                GetPendingMoveAvailableCount(UnitType.Militia),
                GetPendingMoveAvailableCount(UnitType.Archer),
                GetPendingMoveAvailableCount(UnitType.Knight),
                out _);
        }

        public bool IsValidAttackTarget(int tileIndex)
        {
            return AwaitingAttackTarget && HasGame && !isGameOver &&
                   state.Phase == GamePhase.Action &&
                   GuardianRules.IsKingdomAttackTarget(state, 0, attackSourceTileIndex,
                       tileIndex);
        }

        public int GetPendingAttackAvailableCount(UnitType unitType)
        {
            if (!AwaitingAttackTarget || !HasGame || state.Tiles == null ||
                attackSourceTileIndex < 0 || attackSourceTileIndex >= state.Tiles.Count)
            {
                return 0;
            }

            return GetUnitCountAt(state.FindPlayer(0), state.Tiles[attackSourceTileIndex].Coord,
                unitType);
        }

        public int GetPendingAttackSelectedCount(UnitType unitType)
        {
            return AwaitingAttackTarget ? pendingAttackSelection.Get(unitType) : 0;
        }

        public bool TrySetPendingAttackSelection(int militiaCount, int archerCount,
            int knightCount, out string failureReason)
        {
            failureReason = string.Empty;
            if (!AwaitingAttackTarget || !HasGame || isGameOver ||
                state.Phase != GamePhase.Action)
            {
                failureReason = "먼저 병력이 있는 타일에서 왕국 공격을 시작하세요.";
                return false;
            }
            if (militiaCount < 0 || archerCount < 0 || knightCount < 0)
            {
                failureReason = "공격 병력 수는 0명 이상이어야 합니다.";
                return false;
            }
            if (militiaCount > GetPendingAttackAvailableCount(UnitType.Militia) ||
                archerCount > GetPendingAttackAvailableCount(UnitType.Archer) ||
                knightCount > GetPendingAttackAvailableCount(UnitType.Knight))
            {
                failureReason = "출발 타일에 있는 병력 수보다 많이 선택할 수 없습니다.";
                return false;
            }
            pendingAttackSelection.MilitiaCount = militiaCount;
            pendingAttackSelection.ArcherCount = archerCount;
            pendingAttackSelection.KnightCount = knightCount;
            NotifyChanged();
            return true;
        }

        public void AdjustPendingAttackUnitCount(UnitType unitType, int delta)
        {
            if (!AwaitingAttackTarget || delta == 0) return;
            int requested = Mathf.Clamp(GetPendingAttackSelectedCount(unitType) + delta, 0,
                GetPendingAttackAvailableCount(unitType));
            int militia = pendingAttackSelection.MilitiaCount;
            int archer = pendingAttackSelection.ArcherCount;
            int knight = pendingAttackSelection.KnightCount;
            switch (unitType)
            {
                case UnitType.Militia: militia = requested; break;
                case UnitType.Archer: archer = requested; break;
                case UnitType.Knight: knight = requested; break;
                default: return;
            }
            TrySetPendingAttackSelection(militia, archer, knight, out _);
        }

        public void SelectAllPendingAttackUnits()
        {
            if (!AwaitingAttackTarget) return;
            TrySetPendingAttackSelection(
                GetPendingAttackAvailableCount(UnitType.Militia),
                GetPendingAttackAvailableCount(UnitType.Archer),
                GetPendingAttackAvailableCount(UnitType.Knight), out _);
        }

        public KingdomAttackResult GetPendingAttackPreview(int targetIndex)
        {
            if (!AwaitingAttackTarget || pendingAttackSelection.TotalCount <= 0)
            {
                return new KingdomAttackResult
                {
                    FailureReason = "공격에 참가할 병력을 먼저 선택하세요.",
                };
            }
            return GuardianRules.PreviewKingdomAttack(state, 0, attackSourceTileIndex,
                targetIndex, pendingAttackSelection);
        }

        public bool ConfirmPendingAttack(int targetIndex)
        {
            if (!AwaitingAttackTarget) return false;
            return TryCompleteKingdomAttack(targetIndex);
        }

        public void CancelAttack()
        {
            if (!AwaitingAttackTarget) return;
            ClearPendingAttack();
            RaiseMessage("왕국 공격을 취소했습니다.");
            NotifyChanged();
        }

        public bool HireMercenariesOnSelectedTile()
        {
            if (!HasGame || isGameOver)
            {
                RaiseMessage("먼저 진행 중인 게임을 시작하세요.");
                return false;
            }
            if (AwaitingMoveDestination || AwaitingAttackTarget)
            {
                RaiseMessage("대기 중인 병력 명령을 완료하거나 취소한 뒤 용병을 고용하세요.");
                return false;
            }

            bool succeeded = TryHireMercenaries(state.FindPlayer(0), selectedTileIndex, true);
            if (succeeded)
            {
                SaveGame();
                NotifyChanged();
            }
            return succeeded;
        }

        public void ExecuteCommand(PrototypeCommand command)
        {
            if (!HasGame || isGameOver)
            {
                return;
            }

            if (AwaitingMoveDestination || AwaitingAttackTarget)
            {
                RaiseMessage("먼저 대기 중인 병력 이동 또는 공격 대상을 선택하거나 취소하세요.");
                return;
            }

            if (state.Phase != GamePhase.Action)
            {
                RaiseMessage("건설·병력·기술 행동은 행동 단계에서만 가능합니다.");
                return;
            }

            PlayerState player = state.Players[0];
            if (player.ActionsRemaining <= 0)
            {
                RaiseMessage("이번 라운드의 행동을 모두 사용했습니다.");
                return;
            }

            bool succeeded;
            switch (command)
            {
                case PrototypeCommand.BuildRoad:
                    succeeded = TryBuildRoad(player, selectedTileIndex, true);
                    break;
                case PrototypeCommand.BuildSettlement:
                    succeeded = TryBuildStructure(player, selectedTileIndex, StructureType.Settlement, true);
                    break;
                case PrototypeCommand.UpgradeCity:
                    succeeded = TryBuildStructure(player, selectedTileIndex, StructureType.City, true);
                    break;
                case PrototypeCommand.BuildFortress:
                    succeeded = TryBuildStructure(player, selectedTileIndex, StructureType.Fortress, true);
                    break;
                case PrototypeCommand.RecruitMilitia:
                    succeeded = TryRecruit(player, selectedTileIndex, UnitType.Militia, true);
                    break;
                case PrototypeCommand.RecruitArcher:
                    succeeded = TryRecruit(player, selectedTileIndex, UnitType.Archer, true);
                    break;
                case PrototypeCommand.RecruitKnight:
                    succeeded = TryRecruit(player, selectedTileIndex, UnitType.Knight, true);
                    break;
                case PrototypeCommand.MoveUnits:
                    succeeded = BeginMove(player);
                    break;
                case PrototypeCommand.ResearchTechnology:
                    succeeded = TryResearch(player, true);
                    break;
                case PrototypeCommand.HireMercenaries:
                    succeeded = TryHireMercenaries(player, selectedTileIndex, true);
                    break;
                case PrototypeCommand.AttackKingdom:
                    succeeded = BeginKingdomAttack(player);
                    break;
                default:
                    succeeded = false;
                    break;
            }

            if (succeeded && command != PrototypeCommand.MoveUnits &&
                command != PrototypeCommand.AttackKingdom)
            {
                SaveGame();
                NotifyChanged();
            }
        }

        public void CycleMarketGive()
        {
            marketGive = NextResource(marketGive);
            if (marketGive == marketWant) marketGive = NextResource(marketGive);
            NotifyChanged();
        }

        public void CycleMarketWant()
        {
            marketWant = NextResource(marketWant);
            if (marketWant == marketGive) marketWant = NextResource(marketWant);
            NotifyChanged();
        }

        public int GetMarketRate()
        {
            if (!HasGame) return 4;
            return GuardianRules.GetMarketRatio(state, 0);
        }

        public IReadOnlyList<TechnologyDefinition> GetTechnologyOptions(
            TechnologyBranch branch)
        {
            return GuardianRules.GetTechnologyDefinitions(branch);
        }

        public int GetTechnologyTier(int playerId, TechnologyBranch branch)
        {
            PlayerState player = HasGame ? state.FindPlayer(playerId) : null;
            if (player?.ResearchedTechnologies == null) return 0;
            return player.ResearchedTechnologies
                .Select(GuardianRules.GetTechnologyDefinition)
                .Where(definition => definition != null && definition.Branch == branch)
                .Select(definition => definition.Tier)
                .DefaultIfEmpty(0)
                .Max();
        }

        public TechnologyDefinition GetNextTechnology(int playerId, TechnologyBranch branch)
        {
            PlayerState player = HasGame ? state.FindPlayer(playerId) : null;
            if (player == null) return null;
            return GuardianRules.GetTechnologyDefinitions(branch)
                .Where(definition => !GuardianRules.HasResearchedTechnology(player,
                    definition.Id))
                .OrderBy(definition => definition.Tier)
                .FirstOrDefault();
        }

        public ResourceWallet GetResearchCost()
        {
            int academyIndex = GetSelectedAcademyTileIndex(0);
            return GuardianRules.GetTechnologyCost(HasGame ? state.FindPlayer(0) : null,
                academyIndex >= 0 ? state.Tiles[academyIndex] : null, state?.Config);
        }

        public bool CanResearchTechnology(TechnologyBranch branch, out string failureReason)
        {
            failureReason = string.Empty;
            if (!HasGame || isGameOver)
            {
                failureReason = "진행 중인 게임이 없습니다.";
                return false;
            }
            TechnologyDefinition next = GetNextTechnology(0, branch);
            if (next == null)
            {
                failureReason = "이 계열의 기술을 모두 연구했습니다.";
                return false;
            }
            return GuardianRules.CanResearchTechnology(state, 0, next.Id,
                GetSelectedAcademyTileIndex(0), out failureReason);
        }

        public bool ResearchTechnology(TechnologyBranch branch)
        {
            if (!HasGame || isGameOver) return false;
            PlayerState human = state.FindPlayer(0);
            TechnologyDefinition next = GetNextTechnology(0, branch);
            if (next == null)
            {
                RaiseMessage("이 계열의 기술을 모두 연구했습니다.");
                return false;
            }
            bool researched = TryResearch(human, next.Id, true);
            if (researched)
            {
                SaveGame();
                NotifyChanged();
            }
            return researched;
        }

        public bool CanSpecializeSelectedCity(CitySpecialization specialization,
            out string failureReason)
        {
            if (!HasGame || isGameOver)
            {
                failureReason = "진행 중인 게임이 없습니다.";
                return false;
            }
            return GuardianRules.CanSpecializeCity(state, 0, selectedTileIndex,
                specialization, out failureReason);
        }

        public bool SpecializeSelectedCity(CitySpecialization specialization)
        {
            if (!GuardianRules.SpecializeCity(state, 0, selectedTileIndex, specialization,
                    out string failureReason))
            {
                RaiseMessage(failureReason);
                return false;
            }
            AddLog(state.FindPlayer(0).DisplayName + "의 도시가 " +
                   GetCitySpecializationName(specialization) + "으로 전문화되었습니다.");
            SaveGame();
            NotifyChanged();
            return true;
        }

        public void ExchangeNeutralMarket()
        {
            if (!CanTrade()) return;
            PlayerState player = state.Players[0];
            int rate = GetMarketRate();
            if (player.Resources.Get(marketGive) < rate)
            {
                RaiseMessage(gameResourceName(marketGive) + "이(가) " + rate + "개 필요합니다.");
                return;
            }

            player.Resources.Add(marketGive, -rate);
            player.Resources.Add(marketWant, 1);
            player.SuccessfulTrades = GuardianRules.SaturatingAddCounter(
                player.SuccessfulTrades, 1);
            if (player.Trait == KingdomTrait.Commerce)
            {
                player.Influence = GuardianRules.SaturatingAddCounter(
                    player.Influence, state.Config.CommerceTradeInfluence);
            }
            AddLog(player.DisplayName + "이(가) 중립 시장에서 " + gameResourceName(marketWant) + " 1개를 얻었습니다.");
            SaveGame();
            NotifyChanged();
        }

        public void DirectTradeWithAI()
        {
            DirectTradeWithAI(-1);
        }

        public bool DirectTradeWithAI(int partnerPlayerId)
        {
            if (!CanTrade()) return false;
            PlayerState human = state.Players[0];
            if (human.Resources.Get(marketGive) < 1)
            {
                RaiseMessage("제공할 " + gameResourceName(marketGive) + "이(가) 없습니다.");
                return false;
            }

            PlayerState partner = partnerPlayerId >= 0
                ? state.FindPlayer(partnerPlayerId)
                : state.Players.Skip(1)
                    .Where(player => !tradedPartnerIdsThisTradePhase.Contains(player.PlayerId) &&
                                     player.Resources.Get(marketWant) > 0)
                    .OrderBy(player => player.Resources.Get(marketGive))
                    .FirstOrDefault();
            if (partner != null && (partner.PlayerId == 0 ||
                                    tradedPartnerIdsThisTradePhase.Contains(partner.PlayerId) ||
                                    partner.Resources.Get(marketWant) <= 0))
            {
                partner = null;
            }
            if (partner == null)
            {
                bool hasUnusedPartner = state.Players.Skip(1)
                    .Any(player => !tradedPartnerIdsThisTradePhase.Contains(player.PlayerId));
                RaiseMessage(partnerPlayerId >= 0
                    ? "선택한 AI 왕국은 이 거래를 수락할 수 없습니다."
                    : hasUnusedPartner
                    ? "현재 이 제안을 수락할 AI 왕국이 없습니다."
                    : "이번 교역 단계에는 각 AI 왕국과 한 번씩만 직접 거래할 수 있습니다.");
                return false;
            }

            human.Resources.Add(marketGive, -1);
            human.Resources.Add(marketWant, 1);
            partner.Resources.Add(marketGive, 1);
            partner.Resources.Add(marketWant, -1);
            human.SuccessfulTrades = GuardianRules.SaturatingAddCounter(
                human.SuccessfulTrades, 1);
            partner.SuccessfulTrades = GuardianRules.SaturatingAddCounter(
                partner.SuccessfulTrades, 1);
            tradedPartnerIdsThisTradePhase.Add(partner.PlayerId);
            if (human.Trait == KingdomTrait.Commerce)
                human.Influence = GuardianRules.SaturatingAddCounter(
                    human.Influence, state.Config.CommerceTradeInfluence);
            if (partner.Trait == KingdomTrait.Commerce)
                partner.Influence = GuardianRules.SaturatingAddCounter(
                    partner.Influence, state.Config.CommerceTradeInfluence);
            AddLog(human.DisplayName + " ↔ " + partner.DisplayName + " 1:1 거래가 성사되었습니다.");
            SaveGame();
            NotifyChanged();
            return true;
        }

        public int[] GetAvailableDirectTradePartnerIds()
        {
            if (!HasGame || isGameOver || state.Phase != GamePhase.Trade ||
                state.Players == null)
            {
                return Array.Empty<int>();
            }
            return state.Players.Skip(1)
                .Where(player => player != null &&
                                 !tradedPartnerIdsThisTradePhase.Contains(player.PlayerId) &&
                                 player.Resources != null &&
                                 player.Resources.Get(marketWant) > 0)
                .OrderBy(player => player.PlayerId)
                .Select(player => player.PlayerId)
                .ToArray();
        }

        public TileVisualData GetTileVisual(int tileIndex)
        {
            TileState tile = state.Tiles[tileIndex];
            int ownerId = GuardianRules.GetTerritoryOwnerId(state, tile);
            int productionOwnerId = tile.HasResource ? ownerId : -1;
            int currentProductionAmount = GuardianRules.GetTileProductionAmount(state, tile);
            string productionLabel = BuildTileProductionLabel(tile, productionOwnerId,
                currentProductionAmount);
            PlayerState unitOwner = state.Players
                .Where(player => player?.Units != null && player.Units.Any(stack =>
                    stack != null && stack.Count > 0 && stack.Coord == tile.Coord))
                .OrderBy(player => player.PlayerId)
                .FirstOrDefault();
            int unitOwnerId = unitOwner?.PlayerId ?? -1;
            int militiaCount = CountUnitsAt(tile.Coord, unitOwnerId, UnitType.Militia);
            int archerCount = CountUnitsAt(tile.Coord, unitOwnerId, UnitType.Archer);
            int knightCount = CountUnitsAt(tile.Coord, unitOwnerId, UnitType.Knight);
            UnitStats militiaStats = GuardianRules.GetUnitStats(UnitType.Militia, state.Config);
            UnitStats archerStats = GuardianRules.GetUnitStats(UnitType.Archer, state.Config);
            UnitStats knightStats = GuardianRules.GetUnitStats(UnitType.Knight, state.Config);
            int militiaAttackPower = SaturatingPowerProduct(militiaCount,
                militiaStats.Attack);
            int militiaDefensePower = SaturatingPowerProduct(militiaCount,
                militiaStats.Defense);
            int archerAttackPower = SaturatingPowerProduct(archerCount,
                archerStats.Attack);
            int archerDefensePower = SaturatingPowerProduct(archerCount,
                archerStats.Defense);
            int knightAttackPower = SaturatingPowerProduct(knightCount,
                knightStats.Attack);
            int knightDefensePower = SaturatingPowerProduct(knightCount,
                knightStats.Defense);
            int unitAttackPower = unitOwnerId >= 0
                ? GuardianRules.GetUnitAttackPowerAt(state, unitOwnerId, tile.Coord)
                : 0;
            int unitDefensePower = unitOwnerId >= 0
                ? GuardianRules.GetUnitDefensePowerAt(state, unitOwnerId, tile.Coord)
                : 0;
            int terrainDefensePower = GuardianRules.GetTerrainDefenseBonus(tile, state.Config);
            int structureDefensePower = ownerId >= 0
                ? GuardianRules.GetStructureDefenseBonus(tile)
                : 0;
            int totalDefensePower = ownerId >= 0 || unitOwnerId >= 0
                ? GuardianRules.SaturatingAddCounter(unitDefensePower,
                    (long)structureDefensePower + terrainDefensePower)
                : 0;
            bool isSetupCandidate = state.Phase == GamePhase.Setup &&
                                    IsStartingTerritoryCandidate(tileIndex);
            bool isMoveDestination = AwaitingMoveDestination &&
                                     IsValidMoveDestination(tileIndex);
            bool isAttackTarget = AwaitingAttackTarget && IsValidAttackTarget(tileIndex);
            bool isMercenaryTarget = IsMercenaryTarget(tileIndex);
            int structureLevel = 0;
            if (tile.Structure == StructureType.Settlement) structureLevel = 2;
            else if (tile.Structure == StructureType.City) structureLevel = 3;
            else if (tile.Structure == StructureType.Fortress) structureLevel = 4;
            else if (tile.RoadOwnerId >= 0) structureLevel = 1;

            return new TileVisualData
            {
                TileId = tileIndex,
                CoordQ = tile.Coord.Q,
                CoordR = tile.Coord.R,
                CoordinateLabel = tile.Coord.ToString(),
                RegionType = tile.Region,
                RegionName = GetRegionName(tile.Region),
                IsCapital = false,
                WorldPosition = HexToWorld(tile.Coord),
                BaseColor = GetTileColor(tile),
                Label = productionLabel,
                StructureLevel = structureLevel,
                UnitCount = CountUnitsAt(tile.Coord),
                ResourceType = tile.Resource,
                HasResource = tile.HasResource,
                CurrentProductionAmount = currentProductionAmount,
                ProductionOwnerId = productionOwnerId,
                ProductionBlocksRemaining = Mathf.Max(0,
                    tile.ProductionDisabledRoundsRemaining),
                ProductionLabel = productionLabel,
                TerritoryOwnerId = ownerId,
                UnitOwnerId = unitOwnerId,
                MilitiaCount = militiaCount,
                ArcherCount = archerCount,
                KnightCount = knightCount,
                UnitAttackPower = unitAttackPower,
                UnitDefensePower = unitDefensePower,
                StructureDefensePower = structureDefensePower,
                TerrainDefensePower = terrainDefensePower,
                TotalDefensePower = totalDefensePower,
                MilitiaAttackPower = militiaAttackPower,
                MilitiaDefensePower = militiaDefensePower,
                ArcherAttackPower = archerAttackPower,
                ArcherDefensePower = archerDefensePower,
                KnightAttackPower = knightAttackPower,
                KnightDefensePower = knightDefensePower,
                OwnerColor = GetPlayerColor(ownerId),
                HasOwner = ownerId >= 0,
                UnitOwnerColor = GetPlayerColor(unitOwnerId),
                HasUnitOwner = unitOwnerId >= 0,
                ResourceName = tile.HasResource
                    ? gameResourceName(tile.Resource)
                    : string.Empty,
                IsProductionBlocked = productionOwnerId >= 0 &&
                                      tile.ProductionDisabledRoundsRemaining > 0,
                TerritoryOwnerName = ownerId >= 0 ? GetPlayerName(ownerId) : "중립",
                RoadOwnerId = tile.RoadOwnerId,
                RoadOwnerName = tile.RoadOwnerId >= 0
                    ? GetPlayerName(tile.RoadOwnerId)
                    : string.Empty,
                HasRoad = tile.RoadOwnerId >= 0,
                StructureType = tile.Structure,
                StructureOwnerId = tile.StructureOwnerId,
                StructureOwnerName = tile.HasStructure && tile.StructureOwnerId >= 0
                    ? GetPlayerName(tile.StructureOwnerId)
                    : string.Empty,
                StructureName = tile.HasStructure
                    ? GetStructureName(tile.Structure)
                    : string.Empty,
                UnitOwnerName = unitOwnerId >= 0 ? GetPlayerName(unitOwnerId) : string.Empty,
                IsSelected = tileIndex == selectedTileIndex,
                IsPathHint = AwaitingMoveDestination ? isMoveDestination :
                    AwaitingAttackTarget ? isAttackTarget : isSetupCandidate,
                IsSetupCandidate = isSetupCandidate,
                CanMoveFrom = CanMoveFromTile(tileIndex),
                IsMoveDestination = isMoveDestination,
                CanAttackFrom = CanAttackFromTile(tileIndex),
                IsAttackTarget = isAttackTarget,
                IsMercenaryTarget = isMercenaryTarget,
            };
        }

        public string GetSelectedTileDescription()
        {
            if (!HasGame || selectedTileIndex < 0 || selectedTileIndex >= state.Tiles.Count)
            {
                return "지도에서 육각 타일을 선택하세요.";
            }

            TileState tile = state.Tiles[selectedTileIndex];
            string region = tile.Region == RegionType.Outer ? "외곽 지역" :
                tile.Region == RegionType.Central ? "중앙 지역" : "개척 지역";
            string resource = !tile.HasResource ? "자원 없음 · 생산 0" :
                gameResourceName(tile.Resource) + " · " + GetTileProductionSummary(tile);
            string road = tile.RoadOwnerId >= 0 ? GetPlayerName(tile.RoadOwnerId) + " 도로" : "도로 없음";
            string structure = tile.Structure == StructureType.None ? "건물 없음" :
                GetPlayerName(tile.StructureOwnerId) + " " + GetStructureName(tile.Structure);
            string blockade = tile.ProductionDisabledRoundsRemaining > 0
                ? "\n생산 봉쇄 남은 " + tile.ProductionDisabledRoundsRemaining + "회"
                : string.Empty;
            return region + "  " + tile.Coord + "\n" + resource + "\n\n" +
                   road + "\n" + structure + "\n" +
                   GetTileForcesDescription(tile) + blockade +
                   "\n\n모집\n" + BuildRecruitmentAvailabilityLine(UnitType.Militia) + "\n" +
                   BuildRecruitmentAvailabilityLine(UnitType.Archer) + "\n" +
                   BuildRecruitmentAvailabilityLine(UnitType.Knight);
        }

        private string BuildRecruitmentAvailabilityLine(UnitType unitType)
        {
            bool canRecruit = CanRecruit(unitType, out string failureReason);
            string availability = canRecruit ? "가능" : "불가 · " + failureReason;
            return GetUnitName(unitType) + ": " + availability +
                   " · 비용 " + FormatCost(GetRecruitmentCost(unitType));
        }

        public string GetPhaseLabel()
        {
            if (state == null) return "준비";
            switch (state.Phase)
            {
                case GamePhase.Production: return "생산";
                case GamePhase.Trade: return "교역";
                case GamePhase.Action: return "행동";
                case GamePhase.RoundEnd: return "정산";
                default: return "준비";
            }
        }

        public string GetPhaseHint()
        {
            if (state == null) return string.Empty;
            switch (state.Phase)
            {
                case GamePhase.Setup:
                    return "강조된 거리 " + state.Config.MapRadius +
                           "의 외곽 자원 타일을 선택해 시작 영지를 확정하세요.";
                case GamePhase.Production: return "소유한 자원 영지가 생산했습니다. 도로·정착지·요새 1, 도시는 2를 생산합니다.";
                case GamePhase.Trade: return "시장 또는 AI 왕국과 필요한 자원을 교환하세요.";
                case GamePhase.Action: return "도로망·병력·기술을 확장하거나 다른 왕국을 공격하세요.";
                case GamePhase.RoundEnd:
                    return "다음 라운드 시작 시 자원 생산: " + GetNextProductionSummary() + ".";
                default: return string.Empty;
            }
        }

        public string GetNextProductionSummary(int playerId = 0)
        {
            if (!HasGame || state.FindPlayer(playerId) == null)
            {
                return "생산 없음";
            }

            return FormatProductionForPlayer(GuardianRules.PreviewProduction(state), playerId);
        }

        public string GetPhaseLongDescription()
        {
            if (state == null) return string.Empty;
            switch (state.Phase)
            {
                case GamePhase.Setup:
                    return "지도 중심에서 거리 " + state.Config.MapRadius + "인 외곽 자원 타일 " +
                           GetStartingTerritoryCandidateIndices().Length + "곳이 시작 후보입니다. " +
                           "인간 왕국이 한 곳을 확정하면 AI 왕국은 서로 최대한 멀어지도록 남은 후보를 결정론적으로 선택합니다.";
                case GamePhase.Production:
                    return "도로·정착지·요새가 놓인 자원 영지는 1개, 도시는 2개를 생산합니다. " +
                           "같은 타일의 도로와 건물은 중복 생산하지 않습니다. " +
                           "광산 왕국은 철·석재, 농업 왕국은 식량을 1개 더 얻습니다.";
                case GamePhase.RoundEnd:
                    return "병력 유지비 없이 개인 목표와 명성을 확인하세요. " +
                           "다음 생산 예정: " + GetNextProductionSummary() + ". " +
                           "'다음 라운드 · 자원 생산'을 누르면 즉시 적립됩니다.";
                default:
                    return GetPhaseHint();
            }
        }

        public string GetResourceName(ResourceType type) => gameResourceName(type);

        public string GetTraitName(KingdomTrait trait)
        {
            switch (trait)
            {
                case KingdomTrait.Commerce: return "상업 왕국";
                case KingdomTrait.Mining: return "광산 왕국";
                case KingdomTrait.Agriculture: return "농업 왕국";
                case KingdomTrait.Military: return "군사 왕국";
                case KingdomTrait.Scholarship: return "학술 왕국";
                case KingdomTrait.Fortress: return "요새 왕국";
                default: return "왕국";
            }
        }

        public string GetScoreboardLine(PlayerState player)
        {
            return player.DisplayName + "\n명성 " + GetVictoryPrestige(player?.PlayerId ?? -1);
        }

        public int GetVictoryPrestige(int playerId)
        {
            return HasGame && state.FindPlayer(playerId) != null
                ? GuardianRules.CalculateVictoryPrestige(state, playerId)
                : 0;
        }

        public Color GetPlayerColor(int playerId)
        {
            return playerId >= 0 ? GuardianTheme.GetPlayerColor(playerId) : GuardianTheme.TextMuted;
        }

        private static int CreateMapSeed()
        {
            int seed;
            do
            {
                seed = BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0);
            }
            while (seed == 0);
            return seed;
        }

        private static NewGameOptions NormalizeNewGameOptions(NewGameOptions options)
        {
            NewGameOptions normalized = options?.Copy() ?? new NewGameOptions();
            normalized.PlayerCount = Mathf.Clamp(normalized.PlayerCount, 3, 4);
            if (!Enum.IsDefined(typeof(KingdomTrait), normalized.HumanTrait))
            {
                normalized.HumanTrait = KingdomTrait.Commerce;
            }
            if (!Enum.IsDefined(typeof(AiDifficulty), normalized.AiDifficulty))
            {
                normalized.AiDifficulty = AiDifficulty.Normal;
            }
            if (normalized.UseCustomMapSeed && normalized.MapSeed == 0)
            {
                normalized.MapSeed = 1;
            }
            if (normalized.AiTraits != null)
            {
                normalized.AiTraits = normalized.AiTraits
                    .Take(normalized.PlayerCount - 1)
                    .Select(trait => Enum.IsDefined(typeof(KingdomTrait), trait)
                        ? trait
                        : KingdomTrait.Military)
                    .ToArray();
            }
            normalized.HumanDisplayName = string.IsNullOrWhiteSpace(normalized.HumanDisplayName)
                ? "청록 왕국 (플레이어)"
                : normalized.HumanDisplayName.Trim();
            return normalized;
        }

        private static NewGameOptions BuildResumeNewGameOptions(GameState resumedState,
            AiDifficulty difficulty)
        {
            PlayerState human = resumedState?.FindPlayer(0);
            return new NewGameOptions
            {
                PlayerCount = Mathf.Clamp(resumedState?.Players?.Count ?? 3, 3, 4),
                HumanTrait = human?.Trait ?? KingdomTrait.Commerce,
                HumanDisplayName = human?.DisplayName ?? "청록 왕국 (플레이어)",
                AiDifficulty = difficulty,
                UseCustomMapSeed = resumedState != null && resumedState.MapSeed != 0,
                MapSeed = resumedState?.MapSeed ?? 1,
                AiTraits = resumedState?.Players?.Where(player => player != null &&
                        player.PlayerId != 0)
                    .OrderBy(player => player.PlayerId)
                    .Select(player => player.Trait).ToArray() ?? Array.Empty<KingdomTrait>(),
            };
        }

        private int GetAiActionsPerRound()
        {
            int configured = Mathf.Max(1, state?.Config?.ActionsPerRound ?? 2);
            switch (aiDifficulty)
            {
                case AiDifficulty.Easy: return 1;
                case AiDifficulty.Hard: return Math.Min(configured + 1, 4);
                default: return configured;
            }
        }

        private GameState CreateInitialState(int playerCount)
        {
            return CreateInitialState(new NewGameOptions
            {
                PlayerCount = playerCount,
            });
        }

        private GameState CreateInitialState(NewGameOptions options)
        {
            var config = new GameConfig();
            NewGameOptions normalized = NormalizeNewGameOptions(options);
            int playerCount = normalized.PlayerCount;
            int mapSeed = normalized.UseCustomMapSeed ? normalized.MapSeed : CreateMapSeed();
            var newState = new GameState
            {
                Config = config,
                RoundNumber = 1,
                Phase = GamePhase.Setup,
                ActivePlayerId = 0,
                Threat = 0,
                MapSeed = mapSeed,
                MapGenerationVersion = GuardianRules.CurrentMapGenerationVersion,
                TerrainGenerationVersion = GuardianRules.CurrentTerrainGenerationVersion,
                Players = new List<PlayerState>(),
                Tiles = GuardianRules.CreateRandomMap(config, mapSeed),
                Invaders = new List<InvaderState>(),
            };

            KingdomTrait[] defaultTraits =
            {
                KingdomTrait.Commerce, KingdomTrait.Mining,
                KingdomTrait.Agriculture, KingdomTrait.Military,
            };
            string[] names = { "청록 왕국 (플레이어)", "진홍 왕국 AI", "청람 왕국 AI", "황금 왕국 AI" };
            names[0] = string.IsNullOrWhiteSpace(normalized.HumanDisplayName)
                ? names[0]
                : normalized.HumanDisplayName.Trim();

            for (int i = 0; i < playerCount; i++)
            {
                KingdomTrait trait = i == 0
                    ? normalized.HumanTrait
                    : normalized.AiTraits != null && i - 1 < normalized.AiTraits.Length
                        ? normalized.AiTraits[i - 1]
                        : defaultTraits[i];
                var player = new PlayerState(i, names[i], trait)
                {
                    Resources = new ResourceWallet(5, 6, 5, 4, 3),
                    Influence = 1,
                    Prestige = 0,
                    ActionsRemaining = 0,
                    Units = new List<UnitStack>(),
                };
                newState.Players.Add(player);
            }

            return newState;
        }

        private bool IsStartingTerritoryCandidate(TileState tile)
        {
            return tile != null && tile.HasResource &&
                   tile.Region == RegionType.Outer && state?.Config != null &&
                   GuardianRules.Distance(new HexCoord(0, 0), tile.Coord) == state.Config.MapRadius &&
                   tile.RoadOwnerId < 0 &&
                   tile.Structure == StructureType.None && tile.StructureOwnerId < 0 &&
                   (state?.Players == null || state.Players.All(player => player?.Units == null ||
                       player.Units.All(stack => stack == null || stack.Count <= 0 ||
                           stack.Coord != tile.Coord)));
        }

        private bool IsSetupPlacementEmpty()
        {
            return state != null && state.Phase == GamePhase.Setup &&
                   state.Tiles != null && state.Tiles.All(tile => tile != null &&
                       tile.RoadOwnerId < 0 && tile.Structure == StructureType.None &&
                       tile.StructureOwnerId < 0) &&
                   state.Players != null && state.Players.All(player => player != null &&
                       (player.Units == null || player.Units.All(stack =>
                           stack == null || stack.Count <= 0)));
        }

        private int[] FindOptimalStartingTerritoryCombination(int humanTileIndex, int aiCount)
        {
            int[] candidates = GetStartingTerritoryCandidateIndices()
                .Where(index => index != humanTileIndex)
                .OrderBy(index => state.Tiles[index].Coord)
                .ToArray();
            if (aiCount <= 0) return Array.Empty<int>();
            if (candidates.Length < aiCount) return Array.Empty<int>();

            int[] current = new int[aiCount];
            int[] best = null;
            int bestMinimumDistance = -1;
            int bestTotalDistance = -1;
            SearchStartingTerritoryCombinations(candidates, humanTileIndex, 0, 0, current,
                ref best, ref bestMinimumDistance, ref bestTotalDistance);
            return best ?? Array.Empty<int>();
        }

        private void SearchStartingTerritoryCombinations(int[] candidates, int humanTileIndex,
            int start, int depth, int[] current, ref int[] best,
            ref int bestMinimumDistance, ref int bestTotalDistance)
        {
            if (depth == current.Length)
            {
                int minimumDistance = int.MaxValue;
                int totalDistance = 0;
                var selectedCoords = new List<HexCoord>(current.Length + 1)
                {
                    state.Tiles[humanTileIndex].Coord,
                };
                selectedCoords.AddRange(current.Select(index => state.Tiles[index].Coord));
                for (int left = 0; left < selectedCoords.Count; left++)
                {
                    for (int right = left + 1; right < selectedCoords.Count; right++)
                    {
                        int distance = GuardianRules.Distance(
                            selectedCoords[left], selectedCoords[right]);
                        minimumDistance = Mathf.Min(minimumDistance, distance);
                        totalDistance += distance;
                    }
                }

                bool better = best == null || minimumDistance > bestMinimumDistance ||
                              (minimumDistance == bestMinimumDistance &&
                               totalDistance > bestTotalDistance) ||
                              (minimumDistance == bestMinimumDistance &&
                               totalDistance == bestTotalDistance &&
                               IsStartingCombinationLexicographicallyEarlier(current, best));
                if (better)
                {
                    best = (int[])current.Clone();
                    bestMinimumDistance = minimumDistance;
                    bestTotalDistance = totalDistance;
                }
                return;
            }

            int remaining = current.Length - depth;
            for (int i = start; i <= candidates.Length - remaining; i++)
            {
                current[depth] = candidates[i];
                SearchStartingTerritoryCombinations(candidates, humanTileIndex, i + 1,
                    depth + 1, current, ref best, ref bestMinimumDistance,
                    ref bestTotalDistance);
            }
        }

        private bool IsStartingCombinationLexicographicallyEarlier(int[] candidate, int[] best)
        {
            for (int i = 0; i < candidate.Length; i++)
            {
                int comparison = state.Tiles[candidate[i]].Coord.CompareTo(
                    state.Tiles[best[i]].Coord);
                if (comparison != 0) return comparison < 0;
            }
            return false;
        }

        private void PlaceStartingTerritory(PlayerState player, TileState tile)
        {
            if (player == null || tile == null)
            {
                throw new InvalidOperationException("시작 영지 배치 대상이 없습니다.");
            }

            tile.RoadOwnerId = player.PlayerId;
            tile.Structure = StructureType.Settlement;
            tile.StructureOwnerId = player.PlayerId;
            player.ActionsRemaining = 0;
            player.Units = new List<UnitStack>
            {
                new UnitStack(player.PlayerId, tile.Coord, UnitType.Militia, 1),
            };
            AddLog(player.DisplayName + " 시작 영지: " + tile.Coord + " · " +
                   gameResourceName(tile.Resource));
        }

        private void EnterProductionPhase()
        {
            state.Phase = GamePhase.Production;
            state.ActionTimeRemainingSeconds = 0f;
            actionTimerCheckpointSecond = -1;
            state.ProductionNumber = 0;
            ProductionResult result = ResolveProduction();
            int total = result?.TotalProduced?.Total ?? 0;
            string playerSummary = string.Join("\n", state.Players.Select(player =>
                player.DisplayName + ": " + FormatProductionForPlayer(result, player.PlayerId)));
            AddLog("라운드 " + state.RoundNumber + " 영지 생산 · 총 " + total + "\n" + playerSummary);
        }

        private ProductionResult ResolveProduction()
        {
            lastProductionGains.Clear();
            ProductionResult result = GuardianRules.ResolveProduction(state);
            if (result?.Grants != null)
            {
                foreach (ProductionGrant grant in result.Grants.Where(grant =>
                             grant != null && grant.Amount > 0))
                {
                    lastProductionGains.Add(new ProductionGainEntry
                    {
                        PlayerId = grant.PlayerId,
                        TileIndex = FindTileIndex(grant.SourceTile),
                        Coord = grant.SourceTile,
                        Resource = grant.Resource,
                        Amount = grant.Amount,
                    });
                }
            }
            ProductionResolved?.Invoke(lastProductionGains
                .Select(entry => entry.Copy()).ToArray());
            return result;
        }

        private bool TryBuildRoad(PlayerState player, int tileIndex, bool consumeAction)
        {
            TileState tile = GetTileOrMessage(tileIndex);
            if (tile == null) return false;
            if (tile.RoadOwnerId >= 0 || tile.StructureOwnerId >= 0)
            {
                if (consumeAction) RaiseMessage("이 타일에는 새 도로를 놓을 수 없습니다.");
                return false;
            }
            if (HasOtherPlayerUnitsAt(player.PlayerId, tile.Coord))
            {
                if (consumeAction)
                {
                    RaiseMessage("상대 병력이 있는 타일은 먼저 왕국 공격으로 확보하세요.");
                }
                return false;
            }
            bool comebackSeed = CanSeedComebackRoad(player, tile);
            if (!HasAdjacentNetwork(player.PlayerId, tile.Coord) && !comebackSeed)
            {
                if (consumeAction) RaiseMessage(
                    "자신의 기존 도로망과 연결하거나 영토가 없을 때 내 병력이 있는 중립 타일을 선택하세요.");
                return false;
            }
            ResourceWallet cost = GetAdjustedCost(player, state.Config.RoadCost, false, false);
            if (!player.Resources.TrySpend(cost))
            {
                if (consumeAction) RaiseMessage("도로 비용이 부족합니다. " + FormatCost(cost));
                return false;
            }

            tile.RoadOwnerId = player.PlayerId;
            if (consumeAction) player.ActionsRemaining--;
            int roads = CountRoads(player.PlayerId);
            highestRoadCountByPlayer.TryGetValue(player.PlayerId, out int previousHighestRoadCount);
            if (roads > previousHighestRoadCount)
            {
                int previousMilestones = previousHighestRoadCount / 4;
                int currentMilestones = roads / 4;
                if (currentMilestones > previousMilestones)
                {
                    player.Prestige = GuardianRules.SaturatingAddCounter(player.Prestige,
                        (long)(currentMilestones - previousMilestones) *
                        Math.Max(0, state.Config.MajorRoadPrestige));
                }
                highestRoadCountByPlayer[player.PlayerId] = roads;
            }
            int nextProductionAmount = GuardianRules.GetTileProductionAmount(state, tile);
            string nextProductionNotice;
            if (!tile.HasResource)
            {
                nextProductionNotice = "자원 생산 없음";
            }
            else if (tile.ProductionDisabledRoundsRemaining > 0)
            {
                nextProductionNotice = gameResourceName(tile.Resource) + " 생산 봉쇄 " +
                                       tile.ProductionDisabledRoundsRemaining + "회";
            }
            else
            {
                nextProductionNotice = gameResourceName(tile.Resource) + " +" + nextProductionAmount;
            }

            AddLog(player.DisplayName + "이(가) " + tile.Coord +
                   "에 도로를 연결했습니다. 다음 생산 예정: " + nextProductionNotice + ".");
            QueueAiAction(player, AiActionKind.BuildRoad, -1, tileIndex,
                "도로 건설 · " + tile.Coord);
            if (consumeAction)
            {
                RaiseMessage("도로 연결 완료 · 다음 생산: " + nextProductionNotice);
            }
            return true;
        }

        private bool TryBuildStructure(PlayerState player, int tileIndex, StructureType target, bool consumeAction)
        {
            TileState tile = GetTileOrMessage(tileIndex);
            if (tile == null) return false;
            ResourceWallet baseCost;
            int prestige;

            if (target == StructureType.City)
            {
                if (tile.Structure != StructureType.Settlement || tile.StructureOwnerId != player.PlayerId)
                {
                    if (consumeAction) RaiseMessage("자신의 정착지만 도시로 승급할 수 있습니다.");
                    return false;
                }
                baseCost = state.Config.CityCost;
                prestige = state.Config.CityUpgradePrestige;
            }
            else
            {
                if (tile.Structure != StructureType.None || tile.RoadOwnerId != player.PlayerId)
                {
                    if (consumeAction) RaiseMessage("자신의 도로가 있는 빈 타일을 선택하세요.");
                    return false;
                }
                baseCost = target == StructureType.Fortress ? state.Config.FortressCost : state.Config.SettlementCost;
                prestige = target == StructureType.Fortress ? state.Config.FortressPrestige : state.Config.SettlementPrestige;
            }

            ResourceWallet cost = GetAdjustedCost(player, baseCost, false, false);
            if (!player.Resources.TrySpend(cost))
            {
                if (consumeAction) RaiseMessage(GetStructureName(target) + " 비용이 부족합니다. " + FormatCost(cost));
                return false;
            }

            tile.Structure = target;
            tile.StructureOwnerId = player.PlayerId;
            player.Prestige = GuardianRules.SaturatingAddCounter(player.Prestige, prestige);
            if (target == StructureType.City && player.Influence <
                GuardianRules.KnightRecruitmentInfluenceRequirement)
            {
                player.Influence = GuardianRules.SaturatingAddCounter(player.Influence, 1);
                AddLog(player.DisplayName + "의 도시 의회가 성장해 영향력 +1");
            }
            if (consumeAction) player.ActionsRemaining--;
            AddLog(player.DisplayName + "이(가) " + GetStructureName(target) + "을(를) 완성했습니다. 명성 +" + prestige);
            QueueAiAction(player, target == StructureType.City
                    ? AiActionKind.UpgradeCity
                    : AiActionKind.BuildStructure,
                -1, tileIndex, GetStructureName(target) + " 완성 · " + tile.Coord);
            return true;
        }

        private bool TryRecruit(PlayerState player, int tileIndex, UnitType unitType, bool showFailure)
        {
            string failureReason = "모집할 왕국을 찾을 수 없습니다.";
            bool recruited = player != null && GuardianRules.RecruitUnit(state, player.PlayerId,
                tileIndex, unitType, out failureReason);
            if (!recruited)
            {
                if (showFailure) RaiseMessage(failureReason);
                return false;
            }

            AddLog(player.DisplayName + "이(가) " + GetUnitName(unitType) + " 1개 부대를 배치했습니다.");
            QueueAiAction(player, AiActionKind.Recruit, -1, tileIndex,
                GetUnitName(unitType) + " 모집 · " + state.Tiles[tileIndex].Coord);
            return true;
        }

        private bool TryResearch(PlayerState player, bool consumeAction)
        {
            TechnologyBranch preferredBranch = GetPreferredTechnologyBranch(player);
            TechnologyDefinition next = GetNextTechnology(player?.PlayerId ?? -1,
                preferredBranch);
            if (next == null)
            {
                next = GuardianRules.GetTechnologyDefinitions()
                    .Where(definition => player != null &&
                        !GuardianRules.HasResearchedTechnology(player, definition.Id))
                    .OrderBy(definition => definition.Tier)
                    .ThenBy(definition => definition.Branch)
                    .FirstOrDefault();
            }
            if (next == null)
            {
                if (consumeAction) RaiseMessage("9개 기술을 모두 연구했습니다.");
                return false;
            }
            return TryResearch(player, next.Id, consumeAction);
        }

        private bool TryResearch(PlayerState player, TechnologyId technologyId,
            bool showFailure)
        {
            if (player == null) return false;
            int academyTileIndex = GetSelectedAcademyTileIndex(player.PlayerId);
            bool researched = GuardianRules.ResearchTechnology(state, player.PlayerId,
                technologyId, academyTileIndex, out string failureReason);
            if (!researched)
            {
                if (showFailure)
                {
                    ResourceWallet cost = GuardianRules.GetTechnologyCost(player,
                        academyTileIndex >= 0 ? state.Tiles[academyTileIndex] : null,
                        state.Config);
                    RaiseMessage(failureReason + (failureReason.Contains("비용")
                        ? " " + FormatCost(cost)
                        : string.Empty));
                }
                return false;
            }

            TechnologyDefinition definition = GuardianRules.GetTechnologyDefinition(technologyId);
            string technologyName = definition?.DisplayName ?? technologyId.ToString();
            AddLog(player.DisplayName + "의 " + technologyName + " 연구 완료. 명성 +" +
                   state.Config.TechnologyPrestige);
            QueueAiAction(player, AiActionKind.Research, -1, academyTileIndex,
                technologyName + " 연구 완료");
            return true;
        }

        private int GetSelectedAcademyTileIndex(int playerId)
        {
            if (state?.Tiles == null) return -1;
            if (selectedTileIndex >= 0 && selectedTileIndex < state.Tiles.Count)
            {
                TileState selected = state.Tiles[selectedTileIndex];
                if (selected != null && selected.StructureOwnerId == playerId &&
                    selected.Structure == StructureType.City &&
                    selected.CitySpecialization == CitySpecialization.Academy)
                {
                    return selectedTileIndex;
                }
            }
            return state.Tiles.FindIndex(tile => tile != null &&
                tile.StructureOwnerId == playerId && tile.Structure == StructureType.City &&
                tile.CitySpecialization == CitySpecialization.Academy);
        }

        private static TechnologyBranch GetPreferredTechnologyBranch(PlayerState player)
        {
            switch (player?.Trait ?? KingdomTrait.Commerce)
            {
                case KingdomTrait.Military: return TechnologyBranch.Military;
                case KingdomTrait.Fortress: return TechnologyBranch.Defense;
                case KingdomTrait.Mining: return TechnologyBranch.Defense;
                case KingdomTrait.Scholarship: return TechnologyBranch.Economy;
                case KingdomTrait.Agriculture: return TechnologyBranch.Economy;
                default: return TechnologyBranch.Economy;
            }
        }

        private bool TryHireMercenaries(PlayerState attacker, int tileIndex, bool showFailure)
        {
            if (AwaitingMoveDestination || AwaitingAttackTarget)
            {
                if (showFailure)
                {
                    RaiseMessage("대기 중인 병력 명령을 완료하거나 취소한 뒤 용병을 고용하세요.");
                }
                return false;
            }

            int attackerPlayerId = attacker?.PlayerId ?? -1;
            MercenaryRaidResult result = GuardianRules.HireMercenaries(
                state, attackerPlayerId, tileIndex);
            if (!result.Success)
            {
                if (showFailure) RaiseMessage(result.FailureReason);
                return false;
            }

            PlayerState victim = state.FindPlayer(result.VictimPlayerId);
            string raidOutcome = result.ResourceStolen
                ? gameResourceName(result.StolenResource) + " 1 약탈"
                : "약탈 없음";
            string successSummary = "철 " + result.IronSpent + " 사용 · " + raidOutcome +
                                    " · 생산 " +
                                    result.ProductionDisabledRoundsRemaining + "회 봉쇄";
            AddLog(attacker.DisplayName + "이(가) " + (victim?.DisplayName ?? "상대 왕국") +
                   "의 " + result.TargetTile + "에 용병을 고용했습니다. " + successSummary);
            QueueAiAction(attacker, AiActionKind.MercenaryRaid, -1, tileIndex,
                "용병 약탈 · " + result.TargetTile);
            if (showFailure) RaiseMessage("용병 고용 성공: " + successSummary);
            return true;
        }

        private bool BeginMove(PlayerState player)
        {
            TileState tile = GetTileOrMessage(selectedTileIndex);
            if (tile == null) return false;
            if (!player.Units.Any(stack => stack.Count > 0 && stack.Coord == tile.Coord))
            {
                RaiseMessage("이 타일에 이동할 내 병력이 없습니다.");
                return false;
            }
            bool hasDestination = Enumerable.Range(0, state.Tiles.Count).Any(index =>
                GetMovableStacksForDestination(player.PlayerId, selectedTileIndex, index).Count > 0);
            if (!hasDestination)
            {
                RaiseMessage("이동 가능한 안전한 타일이 없습니다. 상대 타일에는 왕국 공격을 사용하세요.");
                return false;
            }
            ClearPendingAttack();
            moveSourceTileIndex = selectedTileIndex;
            pendingMoveMilitiaCount = 0;
            pendingMoveArcherCount = 0;
            pendingMoveKnightCount = 0;
            RaiseMessage("하단에서 이동할 병종과 수량을 선택한 뒤 목적지를 선택하세요.");
            NotifyChanged();
            return true;
        }

        private int[] GetValidMoveDestinationIndices()
        {
            if (!AwaitingMoveDestination || !HasGame || isGameOver ||
                state.Phase != GamePhase.Action)
            {
                return Array.Empty<int>();
            }

            return Enumerable.Range(0, state.Tiles.Count)
                .Where(IsValidMoveDestination)
                .ToArray();
        }

        private List<UnitStack> GetMovableStacksForDestination(int playerId, int sourceIndex,
            int destinationIndex)
        {
            PlayerState player = state?.FindPlayer(playerId);
            if (!HasGame || isGameOver || state.Phase != GamePhase.Action ||
                sourceIndex < 0 || sourceIndex >= state.Tiles.Count || destinationIndex < 0 ||
                destinationIndex >= state.Tiles.Count || destinationIndex == sourceIndex ||
                player == null || player.ActionsRemaining <= 0 || player.Units == null)
            {
                return new List<UnitStack>();
            }

            HexCoord source = state.Tiles[sourceIndex].Coord;
            return player.Units
                .Where(stack => stack != null && stack.Count > 0 && stack.Coord == source &&
                                GuardianRules.CanMoveStackTo(state, playerId, stack.Type,
                                    sourceIndex, destinationIndex))
                .ToList();
        }

        private bool CanMovePendingSelectionTo(int destinationIndex)
        {
            if (!AwaitingMoveDestination || !HasGame || isGameOver ||
                state.Phase != GamePhase.Action || state.Players == null ||
                state.Players.Count == 0 || destinationIndex < 0 ||
                destinationIndex >= state.Tiles.Count || destinationIndex == moveSourceTileIndex ||
                PendingMoveUnitCount <= 0)
            {
                return false;
            }

            PlayerState player = state.Players[0];
            if (player == null || player.ActionsRemaining <= 0 || player.Units == null)
            {
                return false;
            }

            HexCoord source = state.Tiles[moveSourceTileIndex].Coord;
            HexCoord destination = state.Tiles[destinationIndex].Coord;
            return CanMoveSelectedUnitType(player, UnitType.Militia, pendingMoveMilitiaCount,
                       source, destination, destinationIndex) &&
                   CanMoveSelectedUnitType(player, UnitType.Archer, pendingMoveArcherCount,
                       source, destination, destinationIndex) &&
                   CanMoveSelectedUnitType(player, UnitType.Knight, pendingMoveKnightCount,
                       source, destination, destinationIndex);
        }

        private bool CanMoveSelectedUnitType(PlayerState player, UnitType unitType,
            int selectedCount, HexCoord source, HexCoord destination, int destinationIndex)
        {
            if (selectedCount <= 0) return true;
            if (GetUnitCountAt(player, source, unitType) < selectedCount ||
                !GuardianRules.CanMoveStackTo(state, player.PlayerId, unitType,
                    moveSourceTileIndex, destinationIndex))
            {
                return false;
            }

            int destinationCount = GetUnitCountAt(player, destination, unitType);
            return destinationCount <= MaximumSafeUnitCount - selectedCount;
        }

        private static int GetUnitCountAt(PlayerState player, HexCoord coord, UnitType unitType)
        {
            if (player?.Units == null) return 0;
            long total = 0;
            foreach (UnitStack stack in player.Units)
            {
                if (stack == null || stack.Count <= 0 || stack.Coord != coord ||
                    stack.Type != unitType)
                {
                    continue;
                }
                total += stack.Count;
                if (total >= int.MaxValue) return int.MaxValue;
            }
            return (int)total;
        }

        private void ClearPendingMove()
        {
            moveSourceTileIndex = -1;
            pendingMoveMilitiaCount = 0;
            pendingMoveArcherCount = 0;
            pendingMoveKnightCount = 0;
        }

        private void ClearPendingAttack()
        {
            attackSourceTileIndex = -1;
            pendingAttackSelection.MilitiaCount = 0;
            pendingAttackSelection.ArcherCount = 0;
            pendingAttackSelection.KnightCount = 0;
        }

        private void TryCompleteMove(int destinationIndex)
        {
            int sourceIndex = moveSourceTileIndex;
            if (destinationIndex == sourceIndex)
            {
                CancelMove();
                return;
            }

            PlayerState player = state.Players[0];
            TileState destination = state.Tiles[destinationIndex];
            if (!CanMovePendingSelectionTo(destinationIndex))
            {
                string failure = PendingMoveUnitCount <= 0
                    ? "하단에서 이동할 병력을 1명 이상 선택하세요."
                    : GuardianRules.IsHostileTile(state, player.PlayerId, destinationIndex)
                        ? "상대 영지나 상대 병력 타일에는 일반 이동할 수 없습니다. 왕국 공격을 사용하세요."
                        : "선택한 병력을 모두 보낼 수 없는 목적지입니다. 수량이나 병종을 조정하세요.";
                RaiseMessage(failure);
                NotifyChanged();
                return;
            }

            int militiaMoved = pendingMoveMilitiaCount;
            int archerMoved = pendingMoveArcherCount;
            int knightMoved = pendingMoveKnightCount;
            MoveSelectedUnits(player, state.Tiles[sourceIndex].Coord, destination.Coord,
                UnitType.Militia, militiaMoved);
            MoveSelectedUnits(player, state.Tiles[sourceIndex].Coord, destination.Coord,
                UnitType.Archer, archerMoved);
            MoveSelectedUnits(player, state.Tiles[sourceIndex].Coord, destination.Coord,
                UnitType.Knight, knightMoved);
            GuardianRules.CanonicalizePlayerUnitStacks(player);
            player.ActionsRemaining--;
            selectedTileIndex = destinationIndex;
            ClearPendingMove();
            int moved = militiaMoved + archerMoved + knightMoved;
            var composition = new List<string>(3);
            if (militiaMoved > 0) composition.Add("민병 " + militiaMoved);
            if (archerMoved > 0) composition.Add("궁병 " + archerMoved);
            if (knightMoved > 0) composition.Add("기사 " + knightMoved);
            AddLog(player.DisplayName + " 병력 " + moved + "명(" +
                   string.Join(" · ", composition) + ")이 " + destination.Coord + "로 이동했습니다.");
            SaveGame();
            NotifyChanged();
        }

        private static void MoveSelectedUnits(PlayerState player, HexCoord source,
            HexCoord destination, UnitType unitType, int count)
        {
            if (player?.Units == null || count <= 0) return;
            int remaining = count;
            foreach (UnitStack stack in player.Units)
            {
                if (remaining <= 0) break;
                if (stack == null || stack.Count <= 0 || stack.Coord != source ||
                    stack.Type != unitType)
                {
                    continue;
                }
                int moved = Math.Min(stack.Count, remaining);
                stack.Count -= moved;
                remaining -= moved;
            }
            player.Units.Add(new UnitStack(player.PlayerId, destination, unitType,
                count - remaining));
        }

        private bool BeginKingdomAttack(PlayerState player)
        {
            if (player == null ||
                player.ActionsRemaining < GuardianRules.KingdomAttackActionCost)
            {
                RaiseMessage("왕국 공격에는 행동 2회가 필요합니다.");
                return false;
            }

            TileState source = GetTileOrMessage(selectedTileIndex);
            if (source == null) return false;
            if (!GuardianRules.IsKingdomAttackSource(state, player.PlayerId,
                    selectedTileIndex))
            {
                RaiseMessage("내 병력만 있는 안전한 출발 타일을 선택하세요.");
                return false;
            }
            if (!HasKingdomAttackTarget(player.PlayerId, selectedTileIndex))
            {
                RaiseMessage("현재 병력이 닿을 수 있는 상대 영지나 상대 병력이 없습니다.");
                return false;
            }

            ClearPendingMove();
            attackSourceTileIndex = selectedTileIndex;
            pendingAttackSelection.MilitiaCount = GetUnitCountAt(player, source.Coord,
                UnitType.Militia);
            pendingAttackSelection.ArcherCount = GetUnitCountAt(player, source.Coord,
                UnitType.Archer);
            pendingAttackSelection.KnightCount = GetUnitCountAt(player, source.Coord,
                UnitType.Knight);
            lastAttackResult = null;
            RaiseMessage("참가 병력 수를 정하고 공격할 상대 영지 또는 병력 타일을 선택하세요.");
            NotifyChanged();
            return true;
        }

        private bool HasKingdomAttackTarget(int playerId, int sourceIndex)
        {
            return state?.Tiles != null && Enumerable.Range(0, state.Tiles.Count)
                .Any(index => GuardianRules.IsKingdomAttackTarget(state, playerId,
                    sourceIndex, index));
        }

        private int[] GetValidAttackTargetIndices()
        {
            if (!AwaitingAttackTarget || !HasGame || isGameOver ||
                state.Phase != GamePhase.Action)
            {
                return Array.Empty<int>();
            }

            return Enumerable.Range(0, state.Tiles.Count)
                .Where(IsValidAttackTarget)
                .ToArray();
        }

        private bool TryCompleteKingdomAttack(int targetIndex)
        {
            int sourceIndex = attackSourceTileIndex;
            if (targetIndex == sourceIndex)
            {
                CancelAttack();
                return false;
            }

            if (!GuardianRules.CanAttackKingdom(state, 0, sourceIndex, targetIndex,
                    pendingAttackSelection, out string failureReason))
            {
                RaiseMessage(failureReason);
                NotifyChanged();
                return false;
            }

            KingdomAttackResult result = GuardianRules.AttackKingdom(state, 0, sourceIndex,
                targetIndex, pendingAttackSelection);
            if (!result.Success)
            {
                RaiseMessage(result.FailureReason);
                NotifyChanged();
                return false;
            }

            ClearPendingAttack();
            selectedTileIndex = targetIndex;
            lastAttackResult = result;
            if (result.TerritoryCaptured)
            {
                SyncRoadMilestoneAfterCapture(result.AttackerPlayerId);
            }
            string summary = FormatKingdomAttackResult(result);
            AddLog(state.FindPlayer(result.AttackerPlayerId).DisplayName + "의 왕국 공격: " +
                   summary);
            RaiseMessage(summary);
            SaveGame();
            NotifyChanged();
            return true;
        }

        private void RunAiTurns()
        {
            state.Config = state.Config ?? new GameConfig();
            NormalizeConfig(state.Config);
            if (state.Players == null) return;
            for (int playerIndex = 1; playerIndex < state.Players.Count; playerIndex++)
            {
                PlayerState ai = state.Players[playerIndex];
                if (ai == null)
                {
                    AddLog("손상된 AI 왕국 항목을 건너뛰었습니다.");
                    continue;
                }

                try
                {
                    ai.Resources = ai.Resources ?? new ResourceWallet();
                    ai.Units = ai.Units ?? new List<UnitStack>();
                    int safety = 0;
                    while (ai.ActionsRemaining > 0 && safety++ < 6)
                    {
                        if (!TryAiAction(ai))
                        {
                            ai.ActionsRemaining = 0;
                        }
                    }
                }
                catch (Exception exception)
                {
                    ai.ActionsRemaining = 0;
                    AddLog(ai.DisplayName + "의 자동 행동을 안전하게 종료했습니다.");
                    Debug.LogException(exception);
                }
            }
        }

        private bool TryAiAction(PlayerState ai)
        {
            if (ai == null) return false;
            ai.Resources = ai.Resources ?? new ResourceWallet();
            ai.Units = ai.Units ?? new List<UnitStack>();
            bool aggressive = ai.Trait == KingdomTrait.Military ||
                              aiDifficulty == AiDifficulty.Hard;
            if (aggressive && TryAiKingdomAttack(ai)) return true;

            bool completedOpeningExpansion = HasCompletedAiOpeningExpansion(ai);
            if (!completedOpeningExpansion && TryAiOpeningExpansion(ai)) return true;

            if (!aggressive && TryAiKingdomAttack(ai)) return true;
            if (aggressive && TryAiMoveTowardHostile(ai)) return true;
            int cityCandidate = FindTileIndex(tile => tile.StructureOwnerId == ai.PlayerId && tile.Structure == StructureType.Settlement);
            bool prefersCityThisAction = ((state.RoundNumber + ai.PlayerId +
                                           ai.ActionsRemaining) & 1) == 0;
            if (completedOpeningExpansion && cityCandidate >= 0 && prefersCityThisAction &&
                ai.Resources.CanAfford(GetAdjustedCost(ai, state.Config.CityCost, false, false)))
            {
                return TryBuildStructure(ai, cityCandidate, StructureType.City, false) && ConsumeAiAction(ai);
            }

            int unitCount = ai.Units.Sum(stack => Mathf.Max(0, stack.Count));
            int usefulUnitTarget = Mathf.Min(12, state.RoundNumber >= 9
                ? 12
                : 3 + state.RoundNumber);
            if (unitCount < usefulUnitTarget)
            {
                UnitType[] recruitmentOrder =
                {
                    UnitType.Knight, UnitType.Archer, UnitType.Militia,
                };
                foreach (UnitType unitType in recruitmentOrder)
                {
                    int recruitmentTile = Enumerable.Range(0, state.Tiles.Count)
                        .Where(index => GuardianRules.CanRecruit(state, ai.PlayerId, index,
                            unitType, out _))
                        .DefaultIfEmpty(-1)
                        .First();
                    if (recruitmentTile >= 0)
                    {
                        // Recruitment is one atomic action for both human and AI players.
                        return TryRecruit(ai, recruitmentTile, unitType, false);
                    }
                }
            }

            if (TryAiSpecializeCity(ai)) return true;

            int settlementCandidate = FindAiSettlementCandidate(ai);
            int roadCandidate = FindAiRoadCandidate(ai);
            if (ai.Trait == KingdomTrait.Agriculture && settlementCandidate >= 0 &&
                ai.Resources.CanAfford(GetAdjustedCost(ai, state.Config.SettlementCost,
                    false, false)))
            {
                return TryBuildStructure(ai, settlementCandidate, StructureType.Settlement,
                           false) && ConsumeAiAction(ai);
            }
            if (ai.Trait == KingdomTrait.Mining && roadCandidate >= 0 &&
                ai.Resources.CanAfford(GetAdjustedCost(ai, state.Config.RoadCost, false, false)))
            {
                return TryBuildRoad(ai, roadCandidate, false) && ConsumeAiAction(ai);
            }
            if (ai.Trait == KingdomTrait.Fortress && TryAiBuildFortress(ai)) return true;
            if ((ai.Trait == KingdomTrait.Commerce ||
                 ai.Trait == KingdomTrait.Scholarship) && TryAiResearch(ai)) return true;
            if (settlementCandidate >= 0 && ai.Resources.CanAfford(GetAdjustedCost(ai, state.Config.SettlementCost, false, false)))
            {
                return TryBuildStructure(ai, settlementCandidate, StructureType.Settlement, false) && ConsumeAiAction(ai);
            }

            int mercenaryTarget = FindAiMercenaryTarget(ai);
            if (mercenaryTarget >= 0 &&
                ai.Resources.Iron >= GuardianRules.MercenaryHireIronCost &&
                (aiDifficulty != AiDifficulty.Easy || ai.Trait == KingdomTrait.Military))
            {
                // The core rule spends exactly one action and the unmodified iron cost.
                return TryHireMercenaries(ai, mercenaryTarget, false);
            }

            if (roadCandidate >= 0 && ai.Resources.CanAfford(GetAdjustedCost(ai, state.Config.RoadCost, false, false)))
            {
                return TryBuildRoad(ai, roadCandidate, false) && ConsumeAiAction(ai);
            }

            if (TryAiResearch(ai)) return true;
            if (!aggressive && TryAiMoveTowardHostile(ai)) return true;
            return false;
        }

        private bool HasCompletedAiOpeningExpansion(PlayerState ai)
        {
            if (ai == null || state?.Tiles == null) return false;
            int developedNetworkTiles = state.Tiles.Count(tile => tile != null &&
                tile.RoadOwnerId == ai.PlayerId && tile.StructureOwnerId == ai.PlayerId &&
                (tile.Structure == StructureType.Settlement ||
                 tile.Structure == StructureType.City));
            return developedNetworkTiles >= 2;
        }

        private bool TryAiOpeningExpansion(PlayerState ai)
        {
            int settlementCandidate = FindAiSettlementCandidate(ai);
            ResourceWallet settlementCost = GetAdjustedCost(ai, state.Config.SettlementCost,
                false, false);
            if (settlementCandidate >= 0 && ai.Resources.CanAfford(settlementCost))
            {
                return TryBuildStructure(ai, settlementCandidate, StructureType.Settlement,
                           false) && ConsumeAiAction(ai);
            }

            int roadCandidate = FindAiRoadCandidate(ai);
            ResourceWallet roadCost = GetAdjustedCost(ai, state.Config.RoadCost, false, false);
            if (roadCandidate >= 0 && ai.Resources.CanAfford(roadCost))
            {
                return TryBuildRoad(ai, roadCandidate, false) && ConsumeAiAction(ai);
            }

            return false;
        }

        private int FindAiSettlementCandidate(PlayerState ai)
        {
            if (ai == null) return -1;
            return FindTileIndex(tile => tile.Structure == StructureType.None &&
                tile.StructureOwnerId < 0 && tile.RoadOwnerId == ai.PlayerId &&
                !HasOtherPlayerUnitsAt(ai.PlayerId, tile.Coord));
        }

        private int FindAiRoadCandidate(PlayerState ai)
        {
            if (ai == null) return -1;
            return FindTileIndex(tile => tile.RoadOwnerId < 0 &&
                tile.Structure == StructureType.None && tile.StructureOwnerId < 0 &&
                !HasOtherPlayerUnitsAt(ai.PlayerId, tile.Coord) &&
                (HasAdjacentNetwork(ai.PlayerId, tile.Coord) ||
                 CanSeedComebackRoad(ai, tile)));
        }

        private bool TryAiBuildFortress(PlayerState ai)
        {
            int candidate = FindTileIndex(tile => tile != null &&
                tile.Structure == StructureType.None && tile.StructureOwnerId < 0 &&
                tile.RoadOwnerId == ai.PlayerId &&
                !HasOtherPlayerUnitsAt(ai.PlayerId, tile.Coord));
            ResourceWallet cost = GetAdjustedCost(ai, state.Config.FortressCost, false, false);
            return candidate >= 0 && ai.Resources.CanAfford(cost) &&
                   TryBuildStructure(ai, candidate, StructureType.Fortress, false) &&
                   ConsumeAiAction(ai);
        }

        private bool TryAiSpecializeCity(PlayerState ai)
        {
            if (ai == null || state?.Tiles == null || ai.ActionsRemaining <= 0) return false;
            CitySpecialization specialization = ai.Trait == KingdomTrait.Military
                ? CitySpecialization.Barracks
                : ai.Trait == KingdomTrait.Scholarship
                    ? CitySpecialization.Academy
                    : CitySpecialization.Market;
            int candidate = state.Tiles.FindIndex(tile => tile != null &&
                tile.StructureOwnerId == ai.PlayerId && tile.Structure == StructureType.City &&
                tile.CitySpecialization == CitySpecialization.None);
            if (candidate < 0 || !GuardianRules.SpecializeCity(state, ai.PlayerId, candidate,
                    specialization, out _))
            {
                return false;
            }
            string summary = GetCitySpecializationName(specialization) + " 전문화 · " +
                             state.Tiles[candidate].Coord;
            AddLog(ai.DisplayName + "의 도시가 " + summary);
            QueueAiAction(ai, AiActionKind.SpecializeCity, -1, candidate, summary);
            return true;
        }

        private bool TryAiResearch(PlayerState ai)
        {
            TechnologyBranch preferred = GetPreferredTechnologyBranch(ai);
            TechnologyDefinition next = GetNextTechnology(ai?.PlayerId ?? -1, preferred) ??
                                        GuardianRules.GetTechnologyDefinitions()
                                            .Where(definition => ai != null &&
                                                !GuardianRules.HasResearchedTechnology(ai,
                                                    definition.Id))
                                            .OrderBy(definition => definition.Tier)
                                            .ThenBy(definition => definition.Branch)
                                            .FirstOrDefault();
            if (next == null || !GuardianRules.CanResearchTechnology(state, ai.PlayerId,
                    next.Id, GetSelectedAcademyTileIndex(ai.PlayerId), out _))
            {
                return false;
            }
            return TryResearch(ai, next.Id, false);
        }

        private bool TryAiKingdomAttack(PlayerState ai)
        {
            if (ai?.Units == null ||
                ai.ActionsRemaining < GuardianRules.KingdomAttackActionCost ||
                state?.Tiles == null)
            {
                return false;
            }

            var plans = new List<AiAttackPlan>();
            for (int sourceIndex = 0; sourceIndex < state.Tiles.Count; sourceIndex++)
            {
                if (!GuardianRules.IsKingdomAttackSource(state, ai.PlayerId, sourceIndex))
                {
                    continue;
                }
                for (int targetIndex = 0; targetIndex < state.Tiles.Count; targetIndex++)
                {
                    KingdomAttackResult preview = GuardianRules.PreviewKingdomAttack(state,
                        ai.PlayerId, sourceIndex, targetIndex);
                    int projectedDefenderLosses = preview.DefenderCasualties?.Sum(loss =>
                        Mathf.Max(0, loss?.Count ?? 0)) ?? 0;
                    bool acceptableRisk = aiDifficulty == AiDifficulty.Easy
                        ? preview.TerritoryCaptured && preview.AttackPower > preview.DefensePower
                        : preview.AttackersWon || projectedDefenderLosses > 0;
                    if (preview.Success && acceptableRisk)
                    {
                        plans.Add(new AiAttackPlan(sourceIndex, targetIndex, preview));
                    }
                }
            }
            if (plans.Count == 0) return false;

            AiAttackPlan plan = plans
                .OrderByDescending(item => item.Result.AttackersWon)
                .ThenByDescending(item => item.Result.TerritoryCaptured)
                .ThenByDescending(item => (long)item.Result.AttackPower -
                                              item.Result.DefensePower)
                .ThenBy(item => state.Tiles[item.TargetIndex].Coord)
                .ThenBy(item => state.Tiles[item.SourceIndex].Coord)
                .First();
            KingdomAttackResult result = GuardianRules.AttackKingdom(state, ai.PlayerId,
                plan.SourceIndex, plan.TargetIndex);
            if (!result.Success) return false;
            if (result.TerritoryCaptured) SyncRoadMilestoneAfterCapture(ai.PlayerId);
            lastAttackResult = result;
            AddLog(ai.DisplayName + "의 왕국 공격: " + FormatKingdomAttackResult(result));
            QueueAiAction(ai, AiActionKind.Attack, plan.SourceIndex, plan.TargetIndex,
                FormatKingdomAttackResult(result));
            return true;
        }

        private bool TryAiMoveTowardHostile(PlayerState ai)
        {
            if (ai?.Units == null || ai.ActionsRemaining <= 0 || state?.Tiles == null)
            {
                return false;
            }
            int[] hostileIndices = Enumerable.Range(0, state.Tiles.Count)
                .Where(index => GuardianRules.IsHostileTile(state, ai.PlayerId, index))
                .ToArray();
            if (hostileIndices.Length == 0) return false;

            AiMovePlan best = null;
            for (int sourceIndex = 0; sourceIndex < state.Tiles.Count; sourceIndex++)
            {
                HexCoord source = state.Tiles[sourceIndex].Coord;
                if (!ai.Units.Any(stack => stack != null && stack.Count > 0 &&
                                           stack.Coord == source))
                {
                    continue;
                }
                int currentDistance = hostileIndices.Min(index =>
                    GuardianRules.Distance(source, state.Tiles[index].Coord));
                for (int destinationIndex = 0; destinationIndex < state.Tiles.Count;
                     destinationIndex++)
                {
                    HexCoord destination = state.Tiles[destinationIndex].Coord;
                    if (GuardianRules.Distance(source, destination) != 1 ||
                        GetMovableStacksForDestination(ai.PlayerId, sourceIndex,
                            destinationIndex).Count == 0)
                    {
                        continue;
                    }
                    int nextDistance = hostileIndices.Min(index =>
                        GuardianRules.Distance(destination, state.Tiles[index].Coord));
                    if (nextDistance >= currentDistance) continue;
                    var candidate = new AiMovePlan(sourceIndex, destinationIndex, nextDistance);
                    if (best == null || candidate.DistanceToHostile < best.DistanceToHostile ||
                        (candidate.DistanceToHostile == best.DistanceToHostile &&
                         destination.CompareTo(state.Tiles[best.DestinationIndex].Coord) < 0) ||
                        (candidate.DistanceToHostile == best.DistanceToHostile &&
                         destination == state.Tiles[best.DestinationIndex].Coord &&
                         source.CompareTo(state.Tiles[best.SourceIndex].Coord) < 0))
                    {
                        best = candidate;
                    }
                }
            }
            if (best == null) return false;

            List<UnitStack> movable = GetMovableStacksForDestination(ai.PlayerId,
                best.SourceIndex, best.DestinationIndex);
            HexCoord target = state.Tiles[best.DestinationIndex].Coord;
            int moved = 0;
            for (int i = 0; i < movable.Count; i++)
            {
                movable[i].Coord = target;
                moved += Mathf.Max(0, movable[i].Count);
            }
            GuardianRules.CanonicalizePlayerUnitStacks(ai);
            ai.ActionsRemaining--;
            AddLog(ai.DisplayName + " 병력 " + moved + "개 부대가 상대 왕국을 향해 " +
                   target + "로 이동했습니다.");
            QueueAiAction(ai, AiActionKind.Move, best.SourceIndex, best.DestinationIndex,
                "병력 " + moved + "개 이동 · " + target);
            return true;
        }

        private int FindAiMercenaryTarget(PlayerState ai)
        {
            if (ai == null || state?.Tiles == null) return -1;
            return state.Tiles
                .Select((tile, index) => new
                {
                    Tile = tile,
                    Index = index,
                    OwnerId = GuardianRules.GetTerritoryOwnerId(state, tile),
                })
                .Where(item => GuardianRules.IsMercenaryRaidTarget(
                                   state, ai.PlayerId, item.Index) &&
                               item.Tile.ProductionDisabledRoundsRemaining == 0)
                .Select(item => new
                {
                    item.Tile,
                    item.Index,
                    Victim = state.FindPlayer(item.OwnerId),
                })
                .Where(item => item.Victim != null &&
                               (item.Tile.Structure == StructureType.City ||
                                item.Victim.Resources?.Total >= 8))
                .OrderByDescending(item => item.Tile.Structure == StructureType.City)
                .ThenByDescending(item => item.Victim.Resources?.Total ?? 0)
                .ThenBy(item => item.Tile.Coord)
                .Select(item => item.Index)
                .DefaultIfEmpty(-1)
                .First();
        }

        private static bool ConsumeAiAction(PlayerState ai)
        {
            ai.ActionsRemaining--;
            return true;
        }

        private void ResolveRoundEnd()
        {
            foreach (PlayerState player in state.Players)
            {
                GrantCivicInfluence(player);
                CheckPersonalGoal(player);
                player.ActionsRemaining = 0;
            }
            int leadingPrestige = state.Players.Max(player =>
                GuardianRules.CalculateVictoryPrestige(state, player.PlayerId));
            string[] leadingNames = state.Players
                .Where(player => GuardianRules.CalculateVictoryPrestige(
                    state, player.PlayerId) == leadingPrestige)
                .OrderBy(player => player.PlayerId)
                .Select(player => player.DisplayName)
                .ToArray();
            AddLog("라운드 " + state.RoundNumber + " 정산 완료. " +
                   (leadingNames.Length > 1 ? "공동 선두: " : "선두: ") +
                   string.Join(", ", leadingNames));
            TryFinishPrestigeVictory();
        }

        private void GrantCivicInfluence(PlayerState player)
        {
            if (player == null || player.Influence >=
                GuardianRules.KnightRecruitmentInfluenceRequirement || state?.Tiles == null)
            {
                return;
            }
            bool hasCivicCenter = state.Tiles.Any(tile => tile != null &&
                tile.StructureOwnerId == player.PlayerId &&
                (tile.Structure == StructureType.City ||
                 tile.Structure == StructureType.Fortress));
            if (!hasCivicCenter) return;

            player.Influence = GuardianRules.SaturatingAddCounter(player.Influence, 1);
            AddLog(player.DisplayName + "의 도시 행정이 성장해 영향력 +1");
            QueueAiAction(player, AiActionKind.GainInfluence, -1, -1,
                "도시 행정 성장 · 영향력 " + player.Influence);
        }

        private bool TryFinishPrestigeVictory()
        {
            VictoryResult victory = GuardianRules.EvaluateVictory(state);
            if (!victory.IsGameOver) return false;
            ApplyPrestigeVictory(victory, true);
            return true;
        }

        private void ApplyPrestigeVictory(VictoryResult victory, bool addLog)
        {
            if (victory == null || !victory.IsGameOver) return;

            isGameOver = true;
            state.Phase = GamePhase.Finished;
            state.ActionTimeRemainingSeconds = 0f;
            ClearPendingMove();
            ClearPendingAttack();
            actionTimerCheckpointSecond = -1;
            isActionTimerFaultPaused = false;
            isActionTimeoutTransitioning = false;

            string[] winnerNames = victory.WinnerPlayerIds
                .Select(playerId => state.FindPlayer(playerId)?.DisplayName ?? ("왕국 " + (playerId + 1)))
                .ToArray();
            bool sharedVictory = victory.Status == VictoryStatus.Tie || winnerNames.Length > 1;
            bool humanWon = victory.WinnerPlayerIds.Contains(0);
            resultTitle = humanWon
                ? (sharedVictory ? "공동 승리" : "개인 승리")
                : "패배";
            string winnerSummary = string.Join(" / ", victory.WinnerPlayerIds.Select(playerId =>
            {
                PlayerState winner = state.FindPlayer(playerId);
                PlayerRanking winnerRanking = victory.Rankings.FirstOrDefault(
                    ranking => ranking.PlayerId == playerId);
                return (winner?.DisplayName ?? ("왕국 " + (playerId + 1))) +
                       " · 명성 " + (winnerRanking?.Prestige ?? 0);
            }));
            resultBody = (sharedVictory
                    ? "승리 왕국: " + winnerSummary + "\n명성 공동 1위로 승리했습니다."
                    : winnerNames.FirstOrDefault() + " · 명성 1위로 승리했습니다.") +
                "\n명성 " + GuardianRules.PrestigeVictoryTarget + "점 이상 · 라운드 " +
                state.RoundNumber + " 정산 완료\n\n" +
                "최종 명성\n" + string.Join("\n", victory.Rankings.Select(ranking =>
                    ranking.DisplayName + " · " + ranking.Prestige + "점"));

            if (addLog)
            {
                AddLog(resultTitle + ": " + string.Join(", ", winnerNames) +
                       " · 최고 명성 " + victory.Rankings.Max(ranking => ranking.Prestige));
            }
        }

        private void CheckPersonalGoal(PlayerState player)
        {
            if (player.CompletedPersonalGoals > 0) return;
            int cities = state.Tiles.Count(tile => tile.StructureOwnerId == player.PlayerId && tile.Structure == StructureType.City);
            int units = player.Units.Sum(stack => stack.Count);
            bool achieved = cities >= 2 || units >= 5 || player.SuccessfulTrades >= 3 || player.TechnologiesResearched >= 3;
            if (!achieved) return;
            player.CompletedPersonalGoals = 1;
            player.Prestige = GuardianRules.SaturatingAddCounter(
                player.Prestige, state.Config.PersonalGoalPrestige);
            AddLog(player.DisplayName + "이(가) 비밀 목표를 달성했습니다. 명성 +" + state.Config.PersonalGoalPrestige);
        }

        private bool CanTrade()
        {
            if (!HasGame || isGameOver || state.Phase != GamePhase.Trade)
            {
                RaiseMessage("거래는 교역 단계에서만 가능합니다.");
                return false;
            }
            if (marketGive == marketWant)
            {
                RaiseMessage("서로 다른 자원을 선택하세요.");
                return false;
            }
            return true;
        }

        private ResourceWallet GetAdjustedCost(PlayerState player, ResourceWallet baseCost, bool military, bool research)
        {
            ResourceWallet cost = baseCost.Copy();
            if (military && player.Trait == KingdomTrait.Military)
            {
                cost.Iron = Mathf.Max(0, cost.Iron - state.Config.MilitaryIronDiscount);
            }
            if (research && player.Trait == KingdomTrait.Scholarship)
            {
                cost.Knowledge = Mathf.Max(0, cost.Knowledge - state.Config.ScholarshipKnowledgeDiscount);
            }
            return cost;
        }

        private UnitStats GetUnitStats(UnitType type)
        {
            return type == UnitType.Militia ? state.Config.MilitiaStats :
                type == UnitType.Archer ? state.Config.ArcherStats : state.Config.KnightStats;
        }

        private bool HasAdjacentNetwork(int playerId, HexCoord coord)
        {
            foreach (HexCoord neighbor in GetNeighbors(coord))
            {
                TileState tile = state.FindTile(neighbor);
                if (tile != null && (tile.RoadOwnerId == playerId || tile.StructureOwnerId == playerId)) return true;
            }
            return false;
        }

        private bool CanSeedComebackRoad(PlayerState player, TileState tile)
        {
            return player != null && tile != null && player.Units != null &&
                   state.Tiles.All(candidate =>
                       GuardianRules.GetTerritoryOwnerId(state, candidate) != player.PlayerId) &&
                   player.Units.Any(stack => stack != null && stack.Count > 0 &&
                                             stack.Coord == tile.Coord);
        }

        private int CountUnitsAt(HexCoord coord)
        {
            return state.Players.Sum(player => player?.Units?.Where(stack => stack != null &&
                stack.Coord == coord).Sum(stack => Mathf.Max(0, stack.Count)) ?? 0);
        }

        private int CountUnitsAt(HexCoord coord, int playerId, UnitType type)
        {
            PlayerState player = state?.FindPlayer(playerId);
            return player?.Units?.Where(stack => stack != null && stack.Coord == coord &&
                    stack.Type == type)
                .Sum(stack => Mathf.Max(0, stack.Count)) ?? 0;
        }

        private static int SaturatingPowerProduct(int count, int stat)
        {
            long product = (long)Mathf.Max(0, count) * Mathf.Max(0, stat);
            return product >= int.MaxValue ? int.MaxValue : (int)product;
        }

        private string GetTileForcesDescription(TileState tile)
        {
            int territoryOwnerId = GuardianRules.GetTerritoryOwnerId(state, tile);
            int structureDefense = territoryOwnerId >= 0
                ? GuardianRules.GetStructureDefenseBonus(tile)
                : 0;
            int terrainDefense = GuardianRules.GetTerrainDefenseBonus(tile, state.Config);
            var lines = new List<string>();
            foreach (PlayerState player in state.Players.OrderBy(item => item.PlayerId))
            {
                int militia = CountUnitsAt(tile.Coord, player.PlayerId, UnitType.Militia);
                int archers = CountUnitsAt(tile.Coord, player.PlayerId, UnitType.Archer);
                int knights = CountUnitsAt(tile.Coord, player.PlayerId, UnitType.Knight);
                int totalUnits = militia + archers + knights;
                bool ownsTerritory = territoryOwnerId == player.PlayerId;
                if (totalUnits <= 0 && !ownsTerritory) continue;
                int attackPower = GuardianRules.GetUnitAttackPowerAt(state, player.PlayerId,
                    tile.Coord);
                int defensePower = GuardianRules.GetUnitDefensePowerAt(state, player.PlayerId,
                    tile.Coord) + terrainDefense + (ownsTerritory ? structureDefense : 0);
                lines.Add(player.DisplayName + ": 민병 " + militia + " · 궁병 " + archers +
                          " · 기사 " + knights + " | 공격 " + attackPower +
                          " · 방어 " + defensePower);
            }

            if (lines.Count == 0)
            {
                lines.Add("주둔 병력 없음");
            }
            lines.Add("수비 보너스: 구조물 +" + structureDefense + " · 지형 +" +
                      terrainDefense);
            return string.Join("\n", lines);
        }

        private int CountRoads(int playerId)
        {
            return state?.Tiles?.Count(tile => tile != null && tile.RoadOwnerId == playerId) ?? 0;
        }

        private void SyncRoadMilestoneAfterCapture(int playerId)
        {
            int currentRoadCount = CountRoads(playerId);
            highestRoadCountByPlayer.TryGetValue(playerId, out int previousHigh);
            highestRoadCountByPlayer[playerId] = Mathf.Max(previousHigh, currentRoadCount);
        }

        private static string FormatKingdomAttackResult(KingdomAttackResult result)
        {
            int attackerLosses = result.AttackerCasualties?.Sum(loss =>
                Mathf.Max(0, loss?.Count ?? 0)) ?? 0;
            int defenderLosses = result.DefenderCasualties?.Sum(loss =>
                Mathf.Max(0, loss?.Count ?? 0)) ?? 0;
            string outcome = result.AttackersWon && result.SurvivingAttackerCount <= 0
                ? "상호 전멸 · 점령 실패"
                : result.TerritoryCaptured
                    ? "공격 승리 · 영지 점령"
                    : result.AttackersAdvanced
                        ? "공격 승리 · 공격군 진격"
                        : "방어 성공";
            return outcome + " · 공격 " + result.AttackPower + " vs 방어 " +
                   result.DefensePower + " (구조물 +" + result.StructureDefenseBonus +
                   " · 지형 +" + result.TerrainDefenseBonus + ") · 공격 손실 " +
                   attackerLosses + " · 수비 손실 " + defenderLosses +
                   (result.PrestigeTransferred > 0
                       ? " · 정복 명성 " + result.PrestigeTransferred + " 이전"
                       : string.Empty);
        }

        private PlayerState GetLeadingPlayer()
        {
            PlayerRanking leader = GuardianRules.GetRankings(state).FirstOrDefault();
            return leader == null ? state.Players.First() : state.FindPlayer(leader.PlayerId);
        }

        private void ValidateMapLayout(IEnumerable<TileState> canonicalTiles,
            string failureMessage)
        {
            Dictionary<HexCoord, TileState> canonicalMap = canonicalTiles
                .ToDictionary(tile => tile.Coord);
            foreach (TileState tile in state.Tiles)
            {
                if (!canonicalMap.TryGetValue(tile.Coord, out TileState canonicalTile) ||
                    tile.Region != canonicalTile.Region ||
                    tile.IsCapital != canonicalTile.IsCapital ||
                    tile.HasResource != canonicalTile.HasResource ||
                    tile.Resource != canonicalTile.Resource)
                {
                    throw new InvalidDataException(failureMessage);
                }
            }
        }

        private void NormalizeLoadedState()
        {
            NormalizeLoadedStateCore(CurrentSaveVersion);
        }

        private void NormalizeLoadedStateFromSave(int saveVersion)
        {
            NormalizeLoadedStateCore(saveVersion);
        }

        private void NormalizeLoadedStateCore(int saveVersion)
        {
            GamePhase loadedPhase = state.Phase;
            state.Config = state.Config ?? new GameConfig();
            NormalizeConfig(state.Config);
            state.Config.MapRadius = state.Config.MapRadius == 4 ? 4 : 3;
            if (state.MapGenerationVersion == 0)
            {
                state.MapGenerationVersion = GuardianRules.LegacyBalancedMapGenerationVersion;
            }
            if (state.MapGenerationVersion < GuardianRules.LegacyBalancedMapGenerationVersion ||
                state.MapGenerationVersion > GuardianRules.CurrentMapGenerationVersion)
            {
                throw new InvalidDataException("저장된 지도 생성 버전이 유효하지 않습니다.");
            }
            bool unfinishedLegacyLoss = loadedPhase == GamePhase.Finished &&
                                        (state.CapitalFallen ||
                                         state.Threat >= state.Config.MaximumThreat);
            bool needsLegacyRoundSettlement = saveVersion < InvaderRemovalSaveVersion &&
                                              (loadedPhase == GamePhase.Combat ||
                                               loadedPhase == GamePhase.Invader ||
                                               unfinishedLegacyLoss);

            if (state.Players == null || state.Players.Count < state.Config.MinimumPlayers ||
                state.Players.Count > state.Config.MaximumPlayers ||
                state.Players.Any(player => player == null) ||
                state.Players.Any(player => player.PlayerId < 0) ||
                state.Players.Select(player => player.PlayerId).Distinct().Count() != state.Players.Count ||
                state.FindPlayer(0) == null)
            {
                throw new InvalidDataException("저장된 플레이어 구성이 유효하지 않습니다.");
            }
            // Human-facing and legacy UI/automation paths treat the first entry as player 0.
            // Canonical ordering prevents a valid but reordered JSON list from routing human
            // commands to an AI kingdom or running the human through the AI loop.
            state.Players = state.Players.OrderBy(player => player.PlayerId).ToList();

            int expectedTileCount = 1 + 3 * state.Config.MapRadius * (state.Config.MapRadius + 1);
            if (state.Tiles == null || state.Tiles.Count != expectedTileCount ||
                state.Tiles.Any(tile => tile == null) ||
                state.Tiles.Select(tile => tile.Coord).Distinct().Count() != state.Tiles.Count)
            {
                throw new InvalidDataException("저장된 지도 구성이 유효하지 않습니다.");
            }

            bool hasLegacyCapitalLayout = saveVersion < CapitalRemovalSaveVersion &&
                                          state.Tiles.Count(tile => tile.IsCapital) == 1;
            if (hasLegacyCapitalLayout)
            {
                ValidateMapLayout(GuardianRules.CreateLegacyCapitalMap(state.Config),
                    "저장된 구형 수도 지도의 좌표 또는 지형/자원 구성이 유효하지 않습니다.");
                Dictionary<HexCoord, TileState> migratedMap =
                    GuardianRules.CreateLegacyCompatibleMap(state.Config)
                        .ToDictionary(tile => tile.Coord);
                foreach (TileState tile in state.Tiles)
                {
                    TileState migratedTile = migratedMap[tile.Coord];
                    tile.Region = migratedTile.Region;
                    tile.IsCapital = false;
                    tile.HasResource = true;
                    tile.Resource = migratedTile.Resource;
                }
                state.MapSeed = 0;
                state.MapGenerationVersion =
                    GuardianRules.LegacyBalancedMapGenerationVersion;
            }

            if (state.Tiles.Any(tile => tile.IsCapital || !tile.HasResource))
            {
                throw new InvalidDataException(
                    "저장된 지도에는 수도나 자원 없는 타일이 포함될 수 없습니다.");
            }

            List<TileState> canonicalMap;
            if (state.MapSeed == 0)
            {
                canonicalMap = GuardianRules.CreateLegacyCompatibleMap(state.Config);
            }
            else if (state.MapGenerationVersion ==
                     GuardianRules.LegacyBalancedMapGenerationVersion)
            {
                canonicalMap = GuardianRules.CreateLegacyBalancedRandomMap(
                    state.Config, state.MapSeed);
            }
            else
            {
                canonicalMap = GuardianRules.CreateRandomMap(state.Config, state.MapSeed);
            }
            ValidateMapLayout(canonicalMap,
                "저장된 지도의 좌표 또는 시드 기반 지형/자원 구성이 유효하지 않습니다.");
            GuardianRules.NormalizeTerrainData(state);

            foreach (PlayerState player in state.Players)
            {
                player.DisplayName = player.DisplayName ?? ("왕국 " + (player.PlayerId + 1));
                player.Resources = player.Resources ?? new ResourceWallet();
                player.DefenseContribution = 0;
                GuardianRules.NormalizeTechnologyProgress(player);
                player.Units = player.Units ?? new List<UnitStack>();
                player.Units.RemoveAll(stack => stack == null || stack.Count <= 0 ||
                                                     state.FindTile(stack.Coord) == null);
                foreach (UnitStack stack in player.Units)
                {
                    stack.PlayerId = player.PlayerId;
                }
            }

            state.Invaders = new List<InvaderState>();
            state.Threat = 0;
            state.CapitalFallen = false;
            state.CommanderDefeated = false;

            foreach (TileState tile in state.Tiles)
            {
                tile.ProductionNumber = 0;
                tile.IsInvaderOccupied = false;
                tile.FortressDelayRemaining = 0;
                tile.ProductionDisabledRoundsRemaining = Mathf.Clamp(
                    tile.ProductionDisabledRoundsRemaining, 0,
                    state.Config.MercenaryProductionBlockadeCount);
                if (tile.Structure == StructureType.Road)
                {
                    int legacyRoadOwner = tile.StructureOwnerId >= 0 &&
                                          state.FindPlayer(tile.StructureOwnerId) != null
                        ? tile.StructureOwnerId
                        : tile.RoadOwnerId;
                    tile.RoadOwnerId = legacyRoadOwner >= 0 &&
                                       state.FindPlayer(legacyRoadOwner) != null
                        ? legacyRoadOwner
                        : -1;
                    tile.Structure = StructureType.None;
                    tile.StructureOwnerId = -1;
                }
                else
                {
                    if (tile.RoadOwnerId >= 0 && state.FindPlayer(tile.RoadOwnerId) == null)
                    {
                        tile.RoadOwnerId = -1;
                    }
                    if (tile.Structure == StructureType.None || tile.StructureOwnerId < 0 ||
                        state.FindPlayer(tile.StructureOwnerId) == null)
                    {
                        tile.Structure = StructureType.None;
                        tile.StructureOwnerId = -1;
                    }
                    else if (tile.RoadOwnerId >= 0 && tile.RoadOwnerId != tile.StructureOwnerId)
                    {
                        tile.RoadOwnerId = tile.StructureOwnerId;
                    }
                }
            }

            NormalizePvPUnitLocations(saveVersion);

            state.ProductionNumber = 0;
            state.MercenaryRaidOrdinal = Mathf.Max(0, state.MercenaryRaidOrdinal);

            if (!Enum.IsDefined(typeof(GamePhase), state.Phase))
            {
                throw new InvalidDataException("저장된 게임 단계가 유효하지 않습니다.");
            }
            if (state.Phase == GamePhase.Combat || state.Phase == GamePhase.Invader)
            {
                state.Phase = GamePhase.RoundEnd;
            }
            else if (state.Phase == GamePhase.Finished &&
                     (saveVersion < PrestigeVictorySaveVersion ||
                      !GuardianRules.EvaluateVictory(state).IsGameOver))
            {
                state.Phase = GamePhase.RoundEnd;
            }
            if (state.Phase == GamePhase.Setup && !IsSetupPlacementEmpty())
            {
                throw new InvalidDataException(
                    "부분 배치된 준비 단계 저장은 안전하게 복구할 수 없습니다. 새 게임을 시작하세요.");
            }
            state.RoundNumber = Mathf.Max(1, state.RoundNumber);
            if (state.Phase == GamePhase.Action)
            {
                bool legacyTimerMissing = saveVersion < ActionTimerSaveVersion &&
                                          state.ActionTimeRemainingSeconds <= 0f;
                if (legacyTimerMissing)
                {
                    state.ActionTimeRemainingSeconds = state.Config.ActionPhaseTimeLimitSeconds;
                }
                else if (float.IsNaN(state.ActionTimeRemainingSeconds) ||
                         float.IsInfinity(state.ActionTimeRemainingSeconds))
                {
                    throw new InvalidDataException("저장된 행동 제한 시간이 유효하지 않습니다.");
                }
                else
                {
                    state.ActionTimeRemainingSeconds = Mathf.Clamp(
                        state.ActionTimeRemainingSeconds, 0f,
                        state.Config.ActionPhaseTimeLimitSeconds);
                }
            }
            else
            {
                state.ActionTimeRemainingSeconds = 0f;
            }
            if (state.FindPlayer(state.ActivePlayerId) == null) state.ActivePlayerId = 0;
            if (needsLegacyRoundSettlement)
            {
                ResolveRoundEnd();
            }
        }

        private static void NormalizeConfig(GameConfig config)
        {
            var defaults = new GameConfig();
            // Positive values came from the former fixed-round rules. All games now
            // use the zero sentinel and continue as an unlimited sandbox.
            config.RoundLimit = 0;
            config.ActionsPerRound = defaults.ActionsPerRound;
            config.MinimumPlayers = defaults.MinimumPlayers;
            config.MaximumPlayers = defaults.MaximumPlayers;
            config.PrestigeVictoryTarget = GuardianRules.PrestigeVictoryTarget;
            config.MercenaryIronCost = GuardianRules.MercenaryHireIronCost;
            config.MercenaryProductionBlockadeCount =
                GuardianRules.MercenaryBlockadeProductionCount;
            GuardianRules.NormalizeRecruitmentConfig(config);
            if (float.IsNaN(config.ActionPhaseTimeLimitSeconds) ||
                float.IsInfinity(config.ActionPhaseTimeLimitSeconds) ||
                config.ActionPhaseTimeLimitSeconds <= 0f)
            {
                config.ActionPhaseTimeLimitSeconds = defaults.ActionPhaseTimeLimitSeconds;
            }
            config.RoadCost = config.RoadCost ?? defaults.RoadCost;
            config.SettlementCost = config.SettlementCost ?? defaults.SettlementCost;
            config.CityCost = config.CityCost ?? defaults.CityCost;
            config.FortressCost = config.FortressCost ?? defaults.FortressCost;
            config.TechnologyCost = config.TechnologyCost ?? defaults.TechnologyCost;
            config.MilitiaStats = config.MilitiaStats ?? defaults.MilitiaStats;
            config.ArcherStats = config.ArcherStats ?? defaults.ArcherStats;
            config.KnightStats = config.KnightStats ?? defaults.KnightStats;
            config.MilitiaStats.FoodUpkeep = 0;
            config.ArcherStats.FoodUpkeep = 0;
            config.KnightStats.FoodUpkeep = 0;
            config.ScoutStats = config.ScoutStats ?? defaults.ScoutStats;
            config.InfantryStats = config.InfantryStats ?? defaults.InfantryStats;
            config.SiegeStats = config.SiegeStats ?? defaults.SiegeStats;
            config.CommanderStats = config.CommanderStats ?? defaults.CommanderStats;
            GuardianRules.NormalizeStrategicConfig(config);
        }

        private void NormalizePvPUnitLocations(int saveVersion)
        {
            if (state?.Players == null || state.Tiles == null) return;
            if (saveVersion < PvPUnitOwnershipSaveVersion)
            {
                var relocationSet = new HashSet<UnitStack>();
                foreach (PlayerState player in state.Players.OrderBy(item => item.PlayerId))
                {
                    foreach (UnitStack stack in player.Units)
                    {
                        TileState tile = state.FindTile(stack.Coord);
                        int ownerId = GuardianRules.GetTerritoryOwnerId(state, tile);
                        if (ownerId >= 0 && ownerId != player.PlayerId)
                        {
                            relocationSet.Add(stack);
                        }
                    }
                }

                foreach (TileState tile in state.Tiles)
                {
                    if (GuardianRules.GetTerritoryOwnerId(state, tile) >= 0) continue;
                    int[] unitOwners = state.Players
                        .Where(player => player.Units.Any(stack => stack.Count > 0 &&
                                                                  stack.Coord == tile.Coord))
                        .Select(player => player.PlayerId)
                        .Distinct()
                        .ToArray();
                    if (unitOwners.Length <= 1) continue;
                    foreach (PlayerState player in state.Players.Where(player =>
                                 unitOwners.Contains(player.PlayerId)))
                    {
                        foreach (UnitStack stack in player.Units.Where(stack =>
                                     stack.Count > 0 && stack.Coord == tile.Coord))
                        {
                            relocationSet.Add(stack);
                        }
                    }
                }

                foreach (UnitStack stack in relocationSet
                             .OrderBy(item => item.PlayerId)
                             .ThenBy(item => item.Coord)
                             .ThenBy(item => item.Type))
                {
                    PlayerState player = state.FindPlayer(stack.PlayerId);
                    TileState destination = FindPvPRelocationTile(player, stack.Coord, true) ??
                                            FindPvPRelocationTile(player, stack.Coord, false);
                    if (destination == null)
                    {
                        throw new InvalidDataException(
                            "충돌한 병력을 재배치할 안전한 타일이 없습니다.");
                    }
                    stack.Coord = destination.Coord;
                }

            }

            foreach (PlayerState player in state.Players)
            {
                GuardianRules.CanonicalizePlayerUnitStacks(player);
            }

            foreach (TileState tile in state.Tiles)
            {
                int[] unitOwners = state.Players
                    .Where(player => player.Units.Any(stack => stack.Count > 0 &&
                                                              stack.Coord == tile.Coord))
                    .Select(player => player.PlayerId)
                    .Distinct()
                    .ToArray();
                int territoryOwnerId = GuardianRules.GetTerritoryOwnerId(state, tile);
                if (unitOwners.Length > 1 ||
                    (unitOwners.Length == 1 && territoryOwnerId >= 0 &&
                     unitOwners[0] != territoryOwnerId))
                {
                    throw new InvalidDataException(
                        "한 타일에 서로 다른 왕국의 병력이 공존하는 저장은 유효하지 않습니다.");
                }
            }
        }

        private TileState FindPvPRelocationTile(PlayerState player, HexCoord origin,
            bool requireOwnedTerritory)
        {
            if (player == null) return null;
            return state.Tiles
                .Where(tile => tile != null &&
                               (requireOwnedTerritory
                                   ? GuardianRules.GetTerritoryOwnerId(state, tile) ==
                                     player.PlayerId
                                   : GuardianRules.GetTerritoryOwnerId(state, tile) < 0 &&
                                     CountUnitsAt(tile.Coord) == 0) &&
                               !HasOtherPlayerUnitsAt(player.PlayerId, tile.Coord))
                .OrderBy(tile => GuardianRules.Distance(origin, tile.Coord))
                .ThenBy(tile => tile.Coord)
                .FirstOrDefault();
        }

        private bool HasOtherPlayerUnitsAt(int playerId, HexCoord coord)
        {
            return state?.Players != null && state.Players.Any(player =>
                player != null && player.PlayerId != playerId && player.Units != null &&
                player.Units.Any(stack => stack != null && stack.Count > 0 &&
                                          stack.Coord == coord));
        }

        private void RebuildOccupancyFlags()
        {
            foreach (TileState tile in state.Tiles) tile.IsInvaderOccupied = false;
        }

        private void CleanupEmptyUnitStacks()
        {
            foreach (PlayerState player in state.Players)
            {
                player.Units.RemoveAll(stack => stack == null || stack.Count <= 0);
            }
        }

        private TileState GetTileOrMessage(int tileIndex)
        {
            if (tileIndex < 0 || tileIndex >= state.Tiles.Count)
            {
                RaiseMessage("먼저 지도 타일을 선택하세요.");
                return null;
            }
            return state.Tiles[tileIndex];
        }

        private int FindTileIndex(HexCoord coord)
        {
            return state == null ? -1 : FindTileIndex(tile => tile.Coord == coord);
        }

        private int FindTileIndex(Func<TileState, bool> predicate)
        {
            for (int i = 0; i < state.Tiles.Count; i++)
            {
                if (predicate(state.Tiles[i])) return i;
            }
            return -1;
        }

        private static TileState FindTile(List<TileState> tiles, HexCoord coord)
        {
            return tiles.First(tile => tile.Coord == coord);
        }

        private static IEnumerable<HexCoord> GetNeighbors(HexCoord coord)
        {
            for (int i = 0; i < NeighborDirections.Length; i++) yield return coord + NeighborDirections[i];
        }

        private static int HexDistance(HexCoord a, HexCoord b)
        {
            return (Mathf.Abs(a.Q - b.Q) + Mathf.Abs(a.R - b.R) + Mathf.Abs(a.S - b.S)) / 2;
        }

        private static Vector2 HexToWorld(HexCoord coord)
        {
            const float size = 0.76f;
            float x = Mathf.Sqrt(3f) * size * (coord.Q + coord.R * 0.5f);
            float y = 1.5f * size * coord.R;
            return new Vector2(x, y);
        }

        private Color GetTileColor(TileState tile)
        {
            Color color;
            switch (tile.Resource)
            {
                case ResourceType.Wood: color = GuardianTheme.RegionForest; break;
                case ResourceType.Food: color = GuardianTheme.RegionPlains; break;
                case ResourceType.Stone: color = GuardianTheme.RegionMountain; break;
                case ResourceType.Iron: color = GuardianTheme.ResourceMetal; break;
                default: color = GuardianTheme.ResourceMana; break;
            }
            if (tile.Region == RegionType.Outer) color = GuardianTheme.Darken(color, 0.28f);
            return color;
        }

        private static string GetRegionName(RegionType region)
        {
            switch (region)
            {
                case RegionType.Outer: return "외곽 지역";
                case RegionType.Central: return "중앙 지역";
                default: return "개척 지역";
            }
        }

        private static ResourceType NextResource(ResourceType current)
        {
            int next = ((int)current + 1) % ResourceCycle.Length;
            return ResourceCycle[next];
        }

        private string GetPlayerName(int playerId)
        {
            PlayerState player = state.FindPlayer(playerId);
            return player != null ? player.DisplayName : "중립";
        }

        private static string gameResourceName(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Wood: return "목재";
                case ResourceType.Food: return "식량";
                case ResourceType.Stone: return "석재";
                case ResourceType.Iron: return "철";
                case ResourceType.Knowledge: return "지식";
                default: return "자원";
            }
        }

        private static string GetResourceShortName(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Wood: return "숲";
                case ResourceType.Food: return "평야";
                case ResourceType.Stone: return "산지";
                case ResourceType.Iron: return "광산";
                case ResourceType.Knowledge: return "유적";
                default: return string.Empty;
            }
        }

        private static string GetStructureName(StructureType type)
        {
            switch (type)
            {
                case StructureType.Road: return "도로";
                case StructureType.Settlement: return "정착지";
                case StructureType.City: return "도시";
                case StructureType.Fortress: return "요새";
                default: return "시설";
            }
        }

        private static string GetUnitName(UnitType type)
        {
            return type == UnitType.Militia ? "민병대" : type == UnitType.Archer ? "궁병대" : "기사단";
        }

        private static string GetCitySpecializationName(CitySpecialization specialization)
        {
            switch (specialization)
            {
                case CitySpecialization.Market: return "시장";
                case CitySpecialization.Barracks: return "병영";
                case CitySpecialization.Academy: return "학술원";
                default: return "미전문화";
            }
        }

        private static string GetAiDifficultyName(AiDifficulty difficulty)
        {
            switch (difficulty)
            {
                case AiDifficulty.Easy: return "쉬움";
                case AiDifficulty.Hard: return "어려움";
                default: return "보통";
            }
        }

        private static string GetTechnologyName(int count)
        {
            string[] names =
            {
                "효율적인 벌목", "전문 시장", "교역망 확대",
                "철제 무기", "기병 훈련", "연합 공격",
                "강화 성벽", "원거리 지원", "긴급 동원",
            };
            return names[Mathf.Clamp(count - 1, 0, names.Length - 1)];
        }

        private static string FormatCost(ResourceWallet cost)
        {
            var parts = new List<string>();
            if (cost.Wood > 0) parts.Add("목재 " + cost.Wood);
            if (cost.Food > 0) parts.Add("식량 " + cost.Food);
            if (cost.Stone > 0) parts.Add("석재 " + cost.Stone);
            if (cost.Iron > 0) parts.Add("철 " + cost.Iron);
            if (cost.Knowledge > 0) parts.Add("지식 " + cost.Knowledge);
            return string.Join(" · ", parts);
        }

        private string GetTileProductionSummary(TileState tile)
        {
            if (tile == null || !tile.HasResource) return "생산 0";

            int ownerId = GuardianRules.GetTerritoryOwnerId(state, tile);

            if (ownerId < 0) return "미소유 · 생산 0";
            int currentAmount = GuardianRules.GetTileProductionAmount(state, tile);
            return GetPlayerName(ownerId) + " 소유 · 다음 생산 예정 " + currentAmount;
        }

        private static string BuildTileProductionLabel(TileState tile, int ownerId,
            int currentAmount)
        {
            if (tile == null) return "-";
            if (!tile.HasResource) return "-";

            string resourceName = gameResourceName(tile.Resource);
            if (ownerId >= 0 && tile.ProductionDisabledRoundsRemaining > 0)
            {
                return resourceName + "\n봉쇄";
            }

            return currentAmount > 0
                ? resourceName + "\n+" + currentAmount
                : resourceName;
        }

        private string FormatProductionForPlayer(ProductionResult result, int playerId)
        {
            if (result?.Grants == null) return "생산 없음";
            var parts = new List<string>();
            foreach (ResourceType resource in ResourceCycle)
            {
                int amount = result.Grants
                    .Where(grant => grant != null && grant.PlayerId == playerId &&
                                    grant.Resource == resource)
                    .Sum(grant => grant.Amount);
                if (amount > 0) parts.Add(gameResourceName(resource) + " +" + amount);
            }
            return parts.Count == 0 ? "생산 없음" : string.Join(", ", parts);
        }

        private void AddLog(string message)
        {
            logs.Insert(0, message);
            if (logs.Count > 20) logs.RemoveAt(logs.Count - 1);
        }

        private void QueueAiAction(PlayerState player, AiActionKind kind, int sourceTileIndex,
            int targetTileIndex, string summary)
        {
            if (player == null || player.PlayerId == 0) return;
            var actionEvent = new AiActionEvent
            {
                Sequence = nextAiActionEventSequence++,
                PlayerId = player.PlayerId,
                Kind = kind,
                SourceTileIndex = sourceTileIndex,
                TargetTileIndex = targetTileIndex,
                RoundNumber = state?.RoundNumber ?? 0,
                Summary = summary ?? string.Empty,
            };
            pendingAiActionEvents.Add(actionEvent);
            if (pendingAiActionEvents.Count > MaximumAiActionEvents)
            {
                pendingAiActionEvents.RemoveAt(0);
            }
            AiActionQueued?.Invoke(actionEvent.Copy());
        }

        public bool TryDequeueAiActionEvent(out AiActionEvent actionEvent)
        {
            if (pendingAiActionEvents.Count == 0)
            {
                actionEvent = null;
                return false;
            }
            actionEvent = pendingAiActionEvents[0].Copy();
            pendingAiActionEvents.RemoveAt(0);
            return true;
        }

        public void ClearAiActionEvents()
        {
            pendingAiActionEvents.Clear();
        }

        private void RaiseMessage(string message)
        {
            MessageRaised?.Invoke(message);
        }

        private void NotifyChanged()
        {
            StateChanged?.Invoke();
        }

        private void SaveGame()
        {
            TrySaveGameToPath(savePath, activeSaveSlot, out _);
        }

        public bool TrySaveCurrentGame(out PersistenceOperationResult result)
        {
            return TrySaveGameToPath(savePath, activeSaveSlot, out result);
        }

        public bool TrySaveToSlot(int slotIndex, out PersistenceOperationResult result)
        {
            if (!IsValidSaveSlot(slotIndex))
            {
                result = CompletePersistence(PersistenceOperation.Save, false, slotIndex,
                    string.Empty, "저장 슬롯은 0~3만 사용할 수 있습니다.");
                return false;
            }
            string targetPath = slotIndex == activeSaveSlot &&
                                !string.IsNullOrEmpty(savePath)
                ? savePath
                : GetSaveSlotPath(slotIndex);
            return TrySaveGameToPath(targetPath, slotIndex, out result);
        }

        private bool TrySaveGameToPath(string targetPath, int slotIndex,
            out PersistenceOperationResult result)
        {
            if (state == null || string.IsNullOrEmpty(targetPath))
            {
                result = CompletePersistence(PersistenceOperation.Save, false, slotIndex,
                    targetPath, "저장할 진행 상태나 경로가 없습니다.");
                return false;
            }
            if (!CanPersistToDisk())
            {
                result = CompletePersistence(PersistenceOperation.Save, false, slotIndex,
                    targetPath, "현재 실행 환경에서는 플레이어 저장을 변경하지 않습니다.", false);
                return false;
            }
            try
            {
                var envelope = new SaveEnvelope
                {
                    SaveVersion = CurrentSaveVersion,
                    State = state,
                    SelectedTileIndex = selectedTileIndex,
                    NextInvaderId = nextInvaderId,
                    LastPlayerCount = lastPlayerCount,
                    Logs = new List<string>(logs),
                    TradedPartnerIdsThisTradePhase = tradedPartnerIdsThisTradePhase.ToList(),
                    HighestRoadCounts = highestRoadCountByPlayer
                        .OrderBy(pair => pair.Key)
                        .Select(pair => new RoadCountRecord
                        {
                            PlayerId = pair.Key,
                            HighestRoadCount = pair.Value,
                        })
                        .ToList(),
                    SaveSlot = IsValidSaveSlot(slotIndex) ? slotIndex : AutoSaveSlot,
                    SavedAtUtcTicks = DateTime.UtcNow.Ticks,
                    AiDifficulty = aiDifficulty,
                    NextAiActionEventSequence = nextAiActionEventSequence,
                };
                WriteAtomicTextFile(targetPath, JsonUtility.ToJson(envelope, true));
                result = CompletePersistence(PersistenceOperation.Save, true, slotIndex,
                    targetPath, "저장했습니다.");
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Continent Guardian] Save failed: " + exception.Message);
                result = CompletePersistence(PersistenceOperation.Save, false, slotIndex,
                    targetPath, "저장하지 못했습니다: " + exception.Message);
                return false;
            }
        }

        private bool CanPersistToDisk()
        {
            bool persistenceIsSuppressed = !Application.isPlaying || Application.isBatchMode ||
                                           SuppressPersistenceForVisualCapture ||
                                           (gameObject.hideFlags & HideFlags.DontSave) != 0;
            return !persistenceIsSuppressed || CanUseTemporaryTestPersistence();
        }

        private PersistenceOperationResult CompletePersistence(PersistenceOperation operation,
            bool success, int slotIndex, string path, string message, bool notify = true)
        {
            lastPersistenceResult = new PersistenceOperationResult
            {
                Operation = operation,
                Success = success,
                SlotIndex = slotIndex,
                Path = path ?? string.Empty,
                Message = message ?? string.Empty,
                CompletedAtUtcTicks = DateTime.UtcNow.Ticks,
            };
            if (notify) PersistenceCompleted?.Invoke(lastPersistenceResult.Copy());
            return lastPersistenceResult.Copy();
        }

        private bool CanUseTemporaryTestPersistence()
        {
            return allowTemporaryTestPersistence && IsPathUnderTemporaryRoot(savePath);
        }

        private static bool IsPathUnderTemporaryRoot(string candidate)
        {
            if (string.IsNullOrEmpty(candidate)) return false;
            try
            {
                string tempRoot = Path.GetFullPath(Path.GetTempPath())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                string candidatePath = Path.GetFullPath(candidate);
                return candidatePath.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static string GetDefaultSavePath()
        {
            return Path.Combine(Application.persistentDataPath, "continent_guardian_save.json");
        }

        private static string GetSaveSlotPath(int slotIndex)
        {
            return slotIndex == AutoSaveSlot
                ? GetDefaultSavePath()
                : Path.Combine(Application.persistentDataPath,
                    "continent_guardian_slot_" + slotIndex + ".json");
        }

        private static string GetPreviousAutoSavePath()
        {
            return Path.Combine(Application.persistentDataPath,
                "continent_guardian_previous_autosave.json");
        }

        private static bool IsValidSaveSlot(int slotIndex)
        {
            return slotIndex >= AutoSaveSlot && slotIndex <= LastManualSaveSlot;
        }

        private static int ResolveSaveSlotFromPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return AutoSaveSlot;
            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(path);
            }
            catch
            {
                return AutoSaveSlot;
            }
            for (int slot = AutoSaveSlot; slot <= LastManualSaveSlot; slot++)
            {
                if (string.Equals(fullPath, Path.GetFullPath(GetSaveSlotPath(slot)),
                        StringComparison.OrdinalIgnoreCase))
                {
                    return slot;
                }
            }
            return AutoSaveSlot;
        }

        private void PreservePreviousAutoSave()
        {
            if (!Application.isPlaying || Application.isBatchMode ||
                SuppressPersistenceForVisualCapture || IsUsingTemporaryAutomationPersistence)
            {
                return;
            }
            string autoSavePath = GetSaveSlotPath(AutoSaveSlot);
            if (!File.Exists(autoSavePath)) return;
            try
            {
                WriteAtomicTextFile(GetPreviousAutoSavePath(),
                    File.ReadAllText(autoSavePath, Encoding.UTF8));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Continent Guardian] Previous autosave archive failed: " +
                                 exception.Message);
            }
        }

        public IReadOnlyList<SaveSlotMetadata> GetSaveSlots()
        {
            var slots = new List<SaveSlotMetadata>(LastManualSaveSlot + 1);
            for (int slot = AutoSaveSlot; slot <= LastManualSaveSlot; slot++)
            {
                slots.Add(ReadSaveSlotMetadata(slot, GetSaveSlotPath(slot), false));
            }
            return slots;
        }

        public SaveSlotMetadata GetPreviousAutoSaveMetadata()
        {
            return ReadSaveSlotMetadata(-1, GetPreviousAutoSavePath(), true);
        }

        public bool TryResumePreviousAutoSave(out PersistenceOperationResult result)
        {
            string previousPath = savePath;
            int previousSlot = activeSaveSlot;
            savePath = GetPreviousAutoSavePath();
            activeSaveSlot = AutoSaveSlot;
            ResumeGame();
            result = lastPersistenceResult.Copy();
            if (result.Operation == PersistenceOperation.Load && result.Success)
            {
                if (!IsUsingTemporaryAutomationPersistence)
                {
                    savePath = GetSaveSlotPath(AutoSaveSlot);
                    activeSaveSlot = AutoSaveSlot;
                }
                return true;
            }
            savePath = previousPath;
            activeSaveSlot = previousSlot;
            return false;
        }

        private static SaveSlotMetadata ReadSaveSlotMetadata(int slotIndex, string path,
            bool isRecovery)
        {
            var metadata = new SaveSlotMetadata
            {
                SlotIndex = slotIndex,
                Path = path ?? string.Empty,
                IsRecovery = isRecovery,
            };
            string backupPath = GetBackupSavePath(path);
            string[] candidates = { path, backupPath };
            Exception lastFailure = null;
            bool foundCandidate = false;
            for (int candidateIndex = 0; candidateIndex < candidates.Length; candidateIndex++)
            {
                string sourcePath = candidates[candidateIndex];
                if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath)) continue;
                foundCandidate = true;
                try
                {
                    SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(
                        File.ReadAllText(sourcePath, Encoding.UTF8));
                    if (envelope?.State == null || envelope.SaveVersion < 0 ||
                        envelope.SaveVersion > CurrentSaveVersion ||
                        envelope.State.Players == null ||
                        envelope.State.Players.Count < 3 || envelope.State.Players.Count > 4 ||
                        envelope.State.Tiles == null || envelope.State.Tiles.Count == 0)
                    {
                        throw new InvalidDataException(
                            "저장 데이터의 버전 또는 게임 구성이 유효하지 않습니다.");
                    }

                    metadata.Exists = true;
                    metadata.IsCorrupt = false;
                    metadata.UsesBackup = candidateIndex > 0;
                    metadata.SaveVersion = envelope.SaveVersion;
                    metadata.SavedAtUtcTicks = envelope.SavedAtUtcTicks > 0
                        ? envelope.SavedAtUtcTicks
                        : File.GetLastWriteTimeUtc(sourcePath).Ticks;
                    metadata.RoundNumber = Math.Max(1, envelope.State.RoundNumber);
                    metadata.Phase = envelope.State.Phase;
                    metadata.PlayerCount = envelope.State.Players.Count;
                    metadata.HumanPrestige = GuardianRules.CalculateVictoryPrestige(
                        envelope.State, 0);
                    metadata.MapSeed = envelope.State.MapSeed;
                    metadata.Error = candidateIndex > 0 && lastFailure != null
                        ? "주 저장이 손상되어 백업을 사용합니다: " + lastFailure.Message
                        : string.Empty;
                    return metadata;
                }
                catch (Exception exception)
                {
                    lastFailure = exception;
                }
            }

            metadata.Exists = foundCandidate;
            metadata.IsCorrupt = foundCandidate;
            metadata.Error = lastFailure?.Message ?? string.Empty;
            return metadata;
        }

        private SaveEnvelope ReadAndNormalizeSaveEnvelope(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                throw new FileNotFoundException("저장 파일을 찾을 수 없습니다.", path);
            }

            string json = File.ReadAllText(path, Encoding.UTF8);
            SaveEnvelope envelope = JsonUtility.FromJson<SaveEnvelope>(json);
            if (envelope == null || envelope.State == null)
            {
                throw new InvalidDataException("저장 데이터가 비어 있거나 유효한 3~4인 게임 상태가 아닙니다.");
            }
            if (envelope.SaveVersion < 0 || envelope.SaveVersion > CurrentSaveVersion)
            {
                throw new InvalidDataException("이 게임 버전에서 지원하지 않는 저장 버전입니다: " +
                                               envelope.SaveVersion);
            }

            ValidateSerializedEnumValues(envelope.State);
            ValidateSerializedEconomicValues(envelope.State);
            ValidateSerializedRoadHighWaterMarks(envelope);

            envelope.PrestigeTargetWasNormalized = envelope.State.Config == null ||
                                                    envelope.State.Config.PrestigeVictoryTarget !=
                                                    GuardianRules.PrestigeVictoryTarget;
            envelope.RecruitmentConfigWasNormalized =
                !GuardianRules.IsRecruitmentConfigCanonical(envelope.State.Config);
            envelope.MapGenerationWasNormalized = envelope.State.MapGenerationVersion == 0;
            envelope.TerrainWasNormalized = envelope.State.TerrainGenerationVersion == 0 ||
                (envelope.State.Tiles != null && envelope.State.Tiles.Any(tile =>
                    tile != null && !tile.HasExplicitTerrain));
            envelope.TechnologyChoicesWereMigrated = envelope.State.Players != null &&
                envelope.State.Players.Any(player => player != null &&
                    player.TechnologiesResearched > 0 &&
                    (player.ResearchedTechnologies == null ||
                     player.ResearchedTechnologies.Count == 0));
            GamePhase serializedPhase = envelope.State.Phase;
            GameState previousState = state;
            List<string> previousLogs = new List<string>(logs);
            bool previousGameOver = isGameOver;
            int previousMoveSource = moveSourceTileIndex;
            int previousMoveMilitia = pendingMoveMilitiaCount;
            int previousMoveArcher = pendingMoveArcherCount;
            int previousMoveKnight = pendingMoveKnightCount;
            int previousAttackSource = attackSourceTileIndex;
            int previousTimerCheckpoint = actionTimerCheckpointSecond;
            bool previousTimerFaultPaused = isActionTimerFaultPaused;
            bool previousTimeoutTransitioning = isActionTimeoutTransitioning;
            string previousResultTitle = resultTitle;
            string previousResultBody = resultBody;
            try
            {
                state = envelope.State;
                NormalizeLoadedStateFromSave(envelope.SaveVersion);
                envelope.State = state;
                envelope.TerminalPhaseWasNormalized = serializedPhase == GamePhase.Finished &&
                                                      state.Phase != GamePhase.Finished;
            }
            finally
            {
                state = previousState;
                logs.Clear();
                logs.AddRange(previousLogs);
                isGameOver = previousGameOver;
                moveSourceTileIndex = previousMoveSource;
                pendingMoveMilitiaCount = previousMoveMilitia;
                pendingMoveArcherCount = previousMoveArcher;
                pendingMoveKnightCount = previousMoveKnight;
                attackSourceTileIndex = previousAttackSource;
                actionTimerCheckpointSecond = previousTimerCheckpoint;
                isActionTimerFaultPaused = previousTimerFaultPaused;
                isActionTimeoutTransitioning = previousTimeoutTransitioning;
                resultTitle = previousResultTitle;
                resultBody = previousResultBody;
            }
            return envelope;
        }

        private static void ValidateSerializedEnumValues(GameState candidate)
        {
            if (candidate == null)
            {
                throw new InvalidDataException("저장된 게임 상태가 없습니다.");
            }
            if (!Enum.IsDefined(typeof(GamePhase), candidate.Phase))
            {
                throw new InvalidDataException("저장된 게임 단계가 유효하지 않습니다.");
            }
            if (candidate.Players != null)
            {
                foreach (PlayerState player in candidate.Players.Where(player => player != null))
                {
                    if (!Enum.IsDefined(typeof(KingdomTrait), player.Trait))
                    {
                        throw new InvalidDataException("저장된 왕국 특성이 유효하지 않습니다.");
                    }
                    if (player.ResearchedTechnologies != null &&
                        (player.ResearchedTechnologies.Any(technology =>
                             !Enum.IsDefined(typeof(TechnologyId), technology)) ||
                         player.ResearchedTechnologies.Distinct().Count() !=
                         player.ResearchedTechnologies.Count))
                    {
                        throw new InvalidDataException("저장된 기술 선택이 유효하지 않습니다.");
                    }
                    if (player.Units == null) continue;
                    foreach (UnitStack stack in player.Units.Where(stack => stack != null))
                    {
                        if (!Enum.IsDefined(typeof(UnitType), stack.Type))
                        {
                            throw new InvalidDataException("저장된 병종이 유효하지 않습니다.");
                        }
                    }
                }
            }
            if (candidate.Tiles != null)
            {
                foreach (TileState tile in candidate.Tiles.Where(tile => tile != null))
                {
                    if (!Enum.IsDefined(typeof(RegionType), tile.Region) ||
                        !Enum.IsDefined(typeof(ResourceType), tile.Resource) ||
                        !Enum.IsDefined(typeof(StructureType), tile.Structure) ||
                        !Enum.IsDefined(typeof(TerrainType), tile.Terrain) ||
                        !Enum.IsDefined(typeof(CitySpecialization), tile.CitySpecialization))
                    {
                        throw new InvalidDataException("저장된 타일 유형이 유효하지 않습니다.");
                    }
                }
            }
            if (candidate.Invaders == null) return;
            foreach (InvaderState invader in candidate.Invaders.Where(invader => invader != null))
            {
                if (!Enum.IsDefined(typeof(InvaderType), invader.Type))
                {
                    throw new InvalidDataException("저장된 기존 침략자 유형이 유효하지 않습니다.");
                }
            }
        }

        private static void ValidateSerializedEconomicValues(GameState candidate)
        {
            if (candidate == null)
            {
                throw new InvalidDataException("저장된 게임 상태가 없습니다.");
            }

            GameConfig config = candidate.Config;
            if (config != null)
            {
                if (config.NeutralMarketRatio <= 0 || config.MarketBuildingRatio <= 0 ||
                    config.SpecializedMarketRatio <= 0)
                {
                    throw new InvalidDataException("저장된 교역 비율은 1 이상이어야 합니다.");
                }
                if (config.ActionsPerRound <= 0)
                {
                    throw new InvalidDataException("저장된 라운드 행동 수는 1 이상이어야 합니다.");
                }

                foreach (FieldInfo field in typeof(GameConfig).GetFields(
                             BindingFlags.Instance | BindingFlags.Public))
                {
                    if (field.FieldType != typeof(int)) continue;
                    int value = (int)field.GetValue(config);
                    if (value < 0 || value > MaximumSafeSerializedCounter)
                    {
                        throw new InvalidDataException("저장된 게임 설정 수치가 안전 범위를 벗어났습니다: " +
                                                       field.Name);
                    }
                }

                ValidateNonNegativeWallet(config.RoadCost, "도로 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.SettlementCost, "정착지 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.CityCost, "도시 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.FortressCost, "요새 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.MilitiaCost, "민병대 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.ArcherCost, "궁병 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.KnightCost, "기사단 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeWallet(config.TechnologyCost, "기술 비용",
                    MaximumSafeSerializedCounter);
                ValidateNonNegativeUnitStats(config.MilitiaStats, "민병대 능력치");
                ValidateNonNegativeUnitStats(config.ArcherStats, "궁병 능력치");
                ValidateNonNegativeUnitStats(config.KnightStats, "기사단 능력치");
                ValidateNonNegativeInvaderStats(config.ScoutStats, "기존 척후병 능력치");
                ValidateNonNegativeInvaderStats(config.InfantryStats, "기존 보병 능력치");
                ValidateNonNegativeInvaderStats(config.SiegeStats, "기존 공성병 능력치");
                ValidateNonNegativeInvaderStats(config.CommanderStats, "기존 지휘관 능력치");
            }

            if (candidate.MercenaryRaidOrdinal < 0)
            {
                throw new InvalidDataException("저장된 용병 행동 순번이 음수입니다.");
            }
            if (candidate.RoundNumber < 0 || candidate.ProductionNumber < 0 ||
                candidate.ProductionNumber > MaximumSafeSerializedCounter ||
                candidate.Threat < 0 || candidate.Threat > MaximumSafeSerializedCounter)
            {
                throw new InvalidDataException("저장된 게임 진행 수치가 안전 범위를 벗어났습니다.");
            }

            if (candidate.Players != null)
            {
                foreach (PlayerState player in candidate.Players.Where(player => player != null))
                {
                    ValidateNonNegativeWallet(player.Resources, "왕국 자원");
                    if (player.Influence < 0 || player.Influence > MaximumSafeSerializedCounter ||
                        player.Prestige < 0 || player.Prestige > MaximumSafeSerializedCounter ||
                        player.DefenseContribution < 0 ||
                        player.DefenseContribution > MaximumSafeSerializedCounter ||
                        player.CompletedPersonalGoals < 0 ||
                        player.CompletedPersonalGoals > MaximumSafeSerializedCounter ||
                        player.SuccessfulTrades < 0 ||
                        player.SuccessfulTrades > MaximumSafeSerializedCounter ||
                        player.TechnologiesResearched < 0 ||
                        player.TechnologiesResearched > MaximumSafeSerializedCounter ||
                        player.ActionsRemaining < 0 ||
                        player.ActionsRemaining > MaximumSafeSerializedCounter)
                    {
                        throw new InvalidDataException("저장된 왕국 진행 수치에 음수 값이 있습니다.");
                    }

                    if (player.Units != null && player.Units.Any(stack =>
                            stack != null && (stack.Count < 0 ||
                                              stack.Count > MaximumSafeUnitCount)))
                    {
                        throw new InvalidDataException("저장된 병력 수가 음수입니다.");
                    }
                }
            }

            if (candidate.Tiles != null && candidate.Tiles.Any(tile =>
                    tile != null && (tile.ProductionDisabledRoundsRemaining < 0 ||
                                     tile.ProductionDisabledRoundsRemaining >
                                     (config?.MercenaryProductionBlockadeCount ?? 2))))
            {
                throw new InvalidDataException("저장된 생산 봉쇄 횟수가 음수입니다.");
            }
        }

        private static void ValidateNonNegativeWallet(ResourceWallet wallet, string description,
            int maximum = int.MaxValue)
        {
            if (wallet == null) return;
            if (wallet.Wood < 0 || wallet.Wood > maximum ||
                wallet.Food < 0 || wallet.Food > maximum ||
                wallet.Stone < 0 || wallet.Stone > maximum ||
                wallet.Iron < 0 || wallet.Iron > maximum ||
                wallet.Knowledge < 0 || wallet.Knowledge > maximum)
            {
                throw new InvalidDataException(description + "이(가) 안전 범위를 벗어났습니다.");
            }
        }

        private static void ValidateNonNegativeUnitStats(UnitStats stats, string description)
        {
            if (stats == null) return;
            if (stats.Attack < 0 || stats.Attack > MaximumSafeStatValue ||
                stats.Defense < 0 || stats.Defense > MaximumSafeStatValue ||
                stats.Movement < 0 || stats.Movement > MaximumSafeStatValue ||
                stats.Range < 0 || stats.Range > MaximumSafeStatValue ||
                stats.FoodUpkeep < 0 || stats.FoodUpkeep > MaximumSafeStatValue)
            {
                throw new InvalidDataException(description + "에 음수 값이 있습니다.");
            }
        }

        private static void ValidateNonNegativeInvaderStats(InvaderStats stats, string description)
        {
            if (stats == null) return;
            if (stats.Attack < 0 || stats.Attack > MaximumSafeStatValue ||
                stats.Defense < 0 || stats.Defense > MaximumSafeStatValue ||
                stats.MaxHealth < 0 || stats.MaxHealth > MaximumSafeStatValue ||
                stats.Movement < 0 || stats.Movement > MaximumSafeStatValue ||
                stats.ThreatOnSpawn < 0 || stats.ThreatOnSpawn > MaximumSafeStatValue ||
                stats.ThreatReductionOnDefeat < 0 ||
                stats.ThreatReductionOnDefeat > MaximumSafeStatValue)
            {
                throw new InvalidDataException(description + "에 음수 값이 있습니다.");
            }
        }

        private static void ValidateSerializedRoadHighWaterMarks(SaveEnvelope envelope)
        {
            if (envelope?.HighestRoadCounts == null) return;
            GameState candidate = envelope.State;
            if (candidate?.Players == null || candidate.Tiles == null)
            {
                throw new InvalidDataException("저장된 도로 최고 기록의 게임 상태가 없습니다.");
            }

            var playerIds = new HashSet<int>(candidate.Players
                .Where(player => player != null).Select(player => player.PlayerId));
            var seenPlayerIds = new HashSet<int>();
            foreach (RoadCountRecord record in envelope.HighestRoadCounts)
            {
                if (record == null || !playerIds.Contains(record.PlayerId) ||
                    !seenPlayerIds.Add(record.PlayerId) || record.HighestRoadCount < 0 ||
                    record.HighestRoadCount > candidate.Tiles.Count)
                {
                    throw new InvalidDataException(
                        "저장된 도로 최고 기록의 플레이어, 중복 또는 범위가 유효하지 않습니다.");
                }
            }
        }

        private static void WriteAtomicTextFile(string destinationPath, string contents)
        {
            string tempPath = destinationPath + ".tmp";
            string backupPath = GetBackupSavePath(destinationPath);
            string directory = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(contents ?? string.Empty);
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write,
                           FileShare.None, 4096, FileOptions.WriteThrough))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(destinationPath))
                {
                    File.Replace(tempPath, destinationPath, backupPath);
                }
                else
                {
                    File.Move(tempPath, destinationPath);
                }
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        private static string GetBackupSavePath(string path)
        {
            return path + ".bak";
        }

        public enum AiDifficulty
        {
            Normal = 0,
            Easy = 1,
            Hard = 2,
        }

        public enum AiActionKind
        {
            None = 0,
            BuildRoad = 1,
            BuildStructure = 2,
            UpgradeCity = 3,
            Recruit = 4,
            Research = 5,
            Move = 6,
            Attack = 7,
            MercenaryRaid = 8,
            GainInfluence = 9,
            SpecializeCity = 10,
        }

        public enum PersistenceOperation
        {
            None = 0,
            Save = 1,
            Load = 2,
        }

        [Serializable]
        public sealed class NewGameOptions
        {
            public int PlayerCount = 3;
            public string HumanDisplayName = "청록 왕국 (플레이어)";
            public KingdomTrait HumanTrait = KingdomTrait.Commerce;
            public AiDifficulty AiDifficulty = AiDifficulty.Normal;
            public bool UseCustomMapSeed;
            public int MapSeed = 1;
            public KingdomTrait[] AiTraits = Array.Empty<KingdomTrait>();

            public NewGameOptions Copy()
            {
                return new NewGameOptions
                {
                    PlayerCount = PlayerCount,
                    HumanDisplayName = HumanDisplayName,
                    HumanTrait = HumanTrait,
                    AiDifficulty = AiDifficulty,
                    UseCustomMapSeed = UseCustomMapSeed,
                    MapSeed = MapSeed,
                    AiTraits = AiTraits == null
                        ? Array.Empty<KingdomTrait>()
                        : (KingdomTrait[])AiTraits.Clone(),
                };
            }
        }

        [Serializable]
        public sealed class AiActionEvent
        {
            public long Sequence;
            public int PlayerId = -1;
            public AiActionKind Kind;
            public int SourceTileIndex = -1;
            public int TargetTileIndex = -1;
            public int RoundNumber;
            public string Summary = string.Empty;

            public AiActionEvent Copy()
            {
                return (AiActionEvent)MemberwiseClone();
            }
        }

        [Serializable]
        public sealed class ProductionGainEntry
        {
            public int PlayerId = -1;
            public int TileIndex = -1;
            public HexCoord Coord;
            public ResourceType Resource;
            public int Amount;

            public ProductionGainEntry Copy()
            {
                return (ProductionGainEntry)MemberwiseClone();
            }
        }

        [Serializable]
        public sealed class PersistenceOperationResult
        {
            public PersistenceOperation Operation;
            public bool Success;
            public int SlotIndex = -1;
            public string Path = string.Empty;
            public string Message = string.Empty;
            public long CompletedAtUtcTicks;

            public PersistenceOperationResult Copy()
            {
                return (PersistenceOperationResult)MemberwiseClone();
            }

            public static PersistenceOperationResult NotAttempted()
            {
                return new PersistenceOperationResult
                {
                    Message = "아직 저장 작업을 실행하지 않았습니다.",
                };
            }
        }

        [Serializable]
        public sealed class SaveSlotMetadata
        {
            public int SlotIndex = -1;
            public string Path = string.Empty;
            public bool Exists;
            public bool UsesBackup;
            public bool IsRecovery;
            public bool IsCorrupt;
            public string Error = string.Empty;
            public int SaveVersion;
            public long SavedAtUtcTicks;
            public int RoundNumber;
            public GamePhase Phase;
            public int PlayerCount;
            public int HumanPrestige;
            public int MapSeed;
        }

        [Serializable]
        private sealed class SaveEnvelope
        {
            public int SaveVersion;
            public GameState State;
            public int SelectedTileIndex;
            public int NextInvaderId;
            public int LastPlayerCount;
            public List<string> Logs = new List<string>();
            public List<int> TradedPartnerIdsThisTradePhase = new List<int>();
            public List<RoadCountRecord> HighestRoadCounts = new List<RoadCountRecord>();
            public int SaveSlot;
            public long SavedAtUtcTicks;
            public AiDifficulty AiDifficulty;
            public long NextAiActionEventSequence = 1L;
            [NonSerialized] public bool PrestigeTargetWasNormalized;
            [NonSerialized] public bool TerminalPhaseWasNormalized;
            [NonSerialized] public bool RecruitmentConfigWasNormalized;
            [NonSerialized] public bool MapGenerationWasNormalized;
            [NonSerialized] public bool TechnologyChoicesWereMigrated;
            [NonSerialized] public bool TerrainWasNormalized;
        }

        [Serializable]
        private sealed class RoadCountRecord
        {
            public int PlayerId;
            public int HighestRoadCount;
        }

        private sealed class AiAttackPlan
        {
            public readonly int SourceIndex;
            public readonly int TargetIndex;
            public readonly KingdomAttackResult Result;

            public AiAttackPlan(int sourceIndex, int targetIndex,
                KingdomAttackResult result)
            {
                SourceIndex = sourceIndex;
                TargetIndex = targetIndex;
                Result = result;
            }
        }

        private sealed class AiMovePlan
        {
            public readonly int SourceIndex;
            public readonly int DestinationIndex;
            public readonly int DistanceToHostile;

            public AiMovePlan(int sourceIndex, int destinationIndex,
                int distanceToHostile)
            {
                SourceIndex = sourceIndex;
                DestinationIndex = destinationIndex;
                DistanceToHostile = distanceToHostile;
            }
        }
    }
}
