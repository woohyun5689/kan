using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Pipeline.Commands;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ContinentGuardian.Editor
{
    /// <summary>
    /// Project-specific commands exposed through the experimental Unity CLI Pipeline package.
    /// </summary>
    [InitializeOnLoad]
    public static class GuardianCliCommands
    {
        private const string WindowsBuildPath = "Build/ContinentGuardian.exe";
        private const string BuildStatusIdle = "idle";
        private const string BuildStatusQueued = "queued";
        private const string BuildStatusBuilding = "building";
        private const string BuildStatusCompleted = "completed";
        private const string BuildStatusFailed = "failed";
        private const string BuildSessionKey = "ContinentGuardian.CliBuildSessionId";
        private const string BuildStatusRelativePath = "Temp/guardian_cli_build_status.json";
        private const string AutomationSandboxPrefix = "ContinentGuardianCli-";
        private const string AutomationSaveFileName = "save.json";

        private static readonly object BuildStatusLock = new object();
        private static readonly string BuildSessionId;
        private static readonly string BuildStatusFilePath;
        private static GuardianCliBuildStatus windowsBuildStatus;

        static GuardianCliCommands()
        {
            string sessionId = SessionState.GetString(BuildSessionKey, string.Empty);
            if (string.IsNullOrEmpty(sessionId))
            {
                sessionId = Guid.NewGuid().ToString("N");
                SessionState.SetString(BuildSessionKey, sessionId);
            }

            BuildSessionId = sessionId;
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            BuildStatusFilePath = Path.GetFullPath(Path.Combine(projectRoot, BuildStatusRelativePath));
            windowsBuildStatus = LoadBuildStatus();
            if (windowsBuildStatus != null && windowsBuildStatus.Status == BuildStatusBuilding)
            {
                windowsBuildStatus.Status = BuildStatusFailed;
                windowsBuildStatus.Success = false;
                windowsBuildStatus.HasResult = true;
                windowsBuildStatus.Message =
                    "The Windows build was interrupted by a script domain reload.";
                windowsBuildStatus.CompletedAtUtc = DateTime.UtcNow.ToString("O");
                PersistBuildStatusLocked();
            }

            EnsureBuildStatus();
            EditorApplication.update -= RunQueuedWindowsBuild;
            EditorApplication.update += RunQueuedWindowsBuild;
        }

        [CliCommand(
            "guardian_status",
            "Get Continent Guardian project and running-game status",
            Tags = new[] { "guardian", "guardian/status" })]
        public static GuardianCliStatus GetStatus()
        {
            GuardianGameController controller = UnityEngine.Object.FindFirstObjectByType<GuardianGameController>();
            GameState state = controller != null && controller.HasGame ? controller.State : null;
            VictoryResult victory = state == null ? null : GuardianRules.EvaluateVictory(state);
            Scene activeScene = SceneManager.GetActiveScene();

            return new GuardianCliStatus
            {
                Status = EditorApplication.isCompiling
                    ? "compiling"
                    : EditorApplication.isPlaying ? "playing" : "ready",
                UnityVersion = Application.unityVersion,
                ProjectPath = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath,
                ActiveScene = string.IsNullOrEmpty(activeScene.path) ? activeScene.name : activeScene.path,
                IsPlaying = EditorApplication.isPlaying,
                IsCompiling = EditorApplication.isCompiling,
                HasRunningGame = state != null,
                IsGameOver = controller != null && controller.IsGameOver,
                InvaderSystemEnabled = false,
                UnlimitedRounds = true,
                MaxRounds = controller?.MaxRounds ?? 0,
                PrestigeVictoryTarget = GuardianRules.PrestigeVictoryTarget,
                KnightRecruitmentInfluenceRequirement =
                    GuardianRules.KnightRecruitmentInfluenceRequirement,
                KingdomAttackActionCost = GuardianRules.KingdomAttackActionCost,
                VictoryStatus = victory?.Status.ToString() ?? VictoryStatus.InProgress.ToString(),
                WinnerPlayerIds = victory?.WinnerPlayerIds?.ToArray() ?? Array.Empty<int>(),
                ResultTitle = controller?.ResultTitle ?? string.Empty,
                ResultBody = controller?.ResultBody ?? string.Empty,
                Round = state?.RoundNumber ?? 0,
                Phase = state?.Phase.ToString() ?? "None",
                PlayerCount = state?.Players?.Count ?? 0,
                TileCount = state?.Tiles?.Count ?? 0,
                SelectedTileIndex = controller?.SelectedTileIndex ?? -1,
                IsTemporaryPersistence = controller != null &&
                                         controller.IsUsingTemporaryAutomationPersistence,
                TemporarySavePath = controller?.TemporaryAutomationSavePath ?? string.Empty
            };
        }

        [CliCommand(
            "guardian_ui_status",
            "Get the active Continent Guardian UI screen and interaction state",
            Tags = new[] { "guardian", "guardian/status", "guardian/ui" })]
        public static GuardianCliUiStatus GetUiStatus()
        {
            GuardianUI ui = UnityEngine.Object.FindFirstObjectByType<GuardianUI>();
            GuardianGameController controller =
                UnityEngine.Object.FindFirstObjectByType<GuardianGameController>();
            return SnapshotUi(ui, controller, ui != null,
                ui != null ? "UI status captured." : "GuardianUI is not active. Enter Play Mode first.");
        }

        [CliCommand(
            "guardian_ui_open",
            "Open a UI screen: title | new-game | gameplay | pause | help",
            Tags = new[] { "guardian", "guardian/ui", "guardian/play" })]
        public static GuardianCliUiStatus OpenUiScreen(
            [CliArg("screen", "Screen name: title | new-game | gameplay | pause | help", Required = true)]
            string screen,
            [CliArg("player-count", "Optional 3 or 4 selection for the new-game screen")]
            int playerCount = 0)
        {
            GuardianUI ui = UnityEngine.Object.FindFirstObjectByType<GuardianUI>();
            GuardianGameController controller =
                UnityEngine.Object.FindFirstObjectByType<GuardianGameController>();
            if (ui == null)
            {
                return SnapshotUi(null, controller, false,
                    "GuardianUI is not active. Enter Play Mode first.");
            }

            string normalized = (screen ?? string.Empty).Trim().ToLowerInvariant();
            bool success;
            switch (normalized)
            {
                case "title":
                    success = ui.ReturnToTitleScreen();
                    break;
                case "new-game":
                case "newgame":
                case "setup":
                    success = playerCount == 0 || ui.SetMenuPlayerCount(playerCount);
                    success = success && ui.OpenNewGameSetupScreen();
                    break;
                case "gameplay":
                case "resume":
                    success = ui.ResumeGameplayScreen();
                    break;
                case "pause":
                    success = ui.OpenPauseScreen();
                    break;
                case "help":
                    success = ui.OpenHelpScreen();
                    break;
                default:
                    return SnapshotUi(ui, controller, false,
                        "Unknown screen. Use title, new-game, gameplay, pause, or help.");
            }

            return SnapshotUi(ui, controller, success,
                success ? "Opened " + ui.CurrentScreenName + "." :
                "The requested UI screen is not available from the current game state.");
        }

        private static GuardianCliUiStatus SnapshotUi(
            GuardianUI ui,
            GuardianGameController controller,
            bool success,
            string message)
        {
            return new GuardianCliUiStatus
            {
                Success = success,
                Message = message,
                Screen = ui?.CurrentScreenName ?? "Unavailable",
                MenuPlayerCount = ui?.MenuPlayerCount ?? 0,
                IsModalOpen = ui != null && ui.IsModalOpen,
                IsBoardInputEnabled = ui != null && ui.IsBoardInputEnabled,
                IsPlaying = EditorApplication.isPlaying,
                HasRunningGame = controller != null && controller.HasGame,
                IsActionTimerPaused = controller != null && controller.IsActionTimerPaused,
                ActionTimeRemainingSeconds = controller?.ActionTimeRemainingSeconds ?? 0f,
            };
        }

        [CliCommand(
            "guardian_validate",
            "Validate Continent Guardian scenes, 2D URP assets, input and build settings",
            Tags = new[] { "guardian", "guardian/validation" })]
        public static GuardianCliValidationResult Validate()
        {
            string[] errors = GuardianProjectSetup.GetValidationErrors().ToArray();
            bool success = errors.Length == 0;
            string message = success
                ? "Continent Guardian prototype validation passed."
                : $"Continent Guardian prototype validation failed with {errors.Length} error(s).";

            if (success)
            {
                Debug.Log($"[Continent Guardian CLI] {message}");
            }
            else
            {
                Debug.LogError($"[Continent Guardian CLI] {message}\n- {string.Join("\n- ", errors)}");
            }

            return new GuardianCliValidationResult
            {
                Success = success,
                Message = message,
                Errors = errors
            };
        }

        [CliCommand(
            "guardian_smoke_test",
            "Run the Continent Guardian rules and phase-transition smoke test",
            Tags = new[] { "guardian", "guardian/tests" })]
        public static GuardianCliOperationResult RunSmokeTest()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return GuardianCliOperationResult.Failed("Stop Play Mode before running the smoke test.");
            }

            try
            {
                GuardianSmokeTest.Run();
                return GuardianCliOperationResult.Passed("Runtime smoke test passed.");
            }
            catch (Exception exception)
            {
                return GuardianCliOperationResult.Failed(exception.Message);
            }
        }

        [CliCommand(
            "guardian_build_windows",
            "Queue a Continent Guardian Windows build (requires confirm=true)",
            Tags = new[] { "guardian", "guardian/build" })]
        public static GuardianCliBuildStatus BuildWindows(
            [CliArg("confirm", "Set true to start a Windows build")] bool confirm = false)
        {
            if (!confirm)
            {
                return RejectedBuildRequest("Build was not queued. Pass --confirm true.");
            }

            lock (BuildStatusLock)
            {
                GuardianCliBuildStatus current = EnsureBuildStatus();
                if (current.Status == BuildStatusQueued || current.Status == BuildStatusBuilding)
                {
                    return RejectedBuildRequest($"A Windows build is already {current.Status}.");
                }
            }

            if (BuildPipeline.isBuildingPlayer)
            {
                return RejectedBuildRequest("Unity is already building another player.");
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return RejectedBuildRequest("Stop Play Mode before queuing a Windows build.");
            }

            if (EditorApplication.isCompiling)
            {
                return RejectedBuildRequest("Wait for Unity script compilation to finish before queuing a build.");
            }

            if (EditorUtility.scriptCompilationFailed)
            {
                return RejectedBuildRequest("Fix the current script compilation errors before queuing a build.");
            }

            string[] validationErrors = GuardianProjectSetup.GetValidationErrors().ToArray();
            if (validationErrors.Length > 0)
            {
                return RejectedBuildRequest(
                    "Project validation failed; build was not queued: " + string.Join(" | ", validationErrors));
            }

            if (!BuildPipeline.IsBuildTargetSupported(
                    BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
            {
                return RejectedBuildRequest(
                    "Windows Build Support is not installed for this Unity Editor.");
            }

            lock (BuildStatusLock)
            {
                windowsBuildStatus = new GuardianCliBuildStatus
                {
                    QueueAccepted = true,
                    Status = BuildStatusQueued,
                    Success = false,
                    HasResult = false,
                    Message = "Windows build queued. Poll guardian_build_status for completion.",
                    OutputPath = GetWindowsBuildOutputPath(),
                    RequestedAtUtc = DateTime.UtcNow.ToString("O"),
                    StartedAtUtc = string.Empty,
                    CompletedAtUtc = string.Empty
                };

                PersistBuildStatusLocked();
                return CopyBuildStatus(windowsBuildStatus);
            }
        }

        [CliCommand(
            "guardian_build_status",
            "Get the queued Continent Guardian Windows build status",
            MainThreadRequired = false,
            Tags = new[] { "guardian", "guardian/build", "guardian/status" })]
        public static GuardianCliBuildStatus GetBuildStatus()
        {
            lock (BuildStatusLock)
            {
                GuardianCliBuildStatus status = CopyBuildStatus(EnsureBuildStatus());
                status.QueueAccepted = false;
                return status;
            }
        }

        [CliCommand(
            "guardian_start_game",
            "Start a new 3- or 4-player game in Setup and wait for starting-territory selection",
            Tags = new[] { "guardian", "guardian/play" })]
        public static GuardianCliGameOperationResult StartGame(
            [CliArg("player-count", "Number of players (3 or 4)")] int playerCount = 3,
            [CliArg("temporary", "Use an isolated OS Temp save sandbox (default true)")]
            bool temporary = true,
            [CliArg("confirm-persistent",
                "Required with --temporary false to allow writes to the player save")]
            bool confirmPersistent = false)
        {
            if (!TryGetPlayingController("start_game", out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                failure.RequestedPlayerCount = playerCount;
                return failure;
            }

            if (playerCount < 3 || playerCount > 4)
            {
                return Snapshot(controller, "start_game", false,
                    $"Player count must be 3 or 4; received {playerCount}.", requestedPlayerCount: playerCount);
            }

            if (!temporary && !confirmPersistent)
            {
                return Snapshot(controller, "start_game", false,
                    "Persistent save access was refused. Keep --temporary true, or pass " +
                    "--temporary false --confirm-persistent true explicitly.",
                    requestedPlayerCount: playerCount);
            }

            string sandboxPath = string.Empty;
            if (temporary)
            {
                if (!TryPrepareAutomationSandbox(controller, out sandboxPath,
                        out string sandboxError))
                {
                    return Snapshot(controller, "start_game", false, sandboxError,
                        requestedPlayerCount: playerCount);
                }
            }
            else
            {
                if (!CleanupCurrentAutomationSandbox(controller, out string cleanupError))
                {
                    return Snapshot(controller, "start_game", false, cleanupError,
                        requestedPlayerCount: playerCount);
                }
                controller.RestoreDefaultPersistencePath();
            }

            try
            {
                controller.StartNewGame(playerCount);
                bool started = controller.HasGame && controller.State != null &&
                               controller.State.Players != null && controller.State.Players.Count == playerCount;
                return Snapshot(controller, "start_game", started,
                    started
                        ? $"Started a new {playerCount}-player game in Setup. Use guardian_confirm_start."
                        : "The controller did not create the requested game.",
                    requestedPlayerCount: playerCount);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                if (temporary)
                {
                    controller.ReturnToMenu();
                    controller.RestoreDefaultPersistencePath();
                    TryDeleteAutomationSandbox(sandboxPath, out _);
                }
                return Snapshot(controller, "start_game", false, exception.Message,
                    requestedPlayerCount: playerCount);
            }
        }

        [CliCommand(
            "guardian_stop_game",
            "Stop the running game and remove its temporary CLI save sandbox",
            Tags = new[] { "guardian", "guardian/play", "guardian/cleanup" })]
        public static GuardianCliGameOperationResult StopGame()
        {
            if (!TryGetPlayingController("stop_game", out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                return failure;
            }

            bool usedTemporaryPersistence = controller.IsUsingTemporaryAutomationPersistence;
            string temporaryPath = controller.TemporaryAutomationSavePath;
            if (controller.HasGame) controller.ReturnToMenu();
            controller.RestoreDefaultPersistencePath();
            string cleanupError = string.Empty;
            bool cleaned = string.IsNullOrEmpty(temporaryPath) ||
                           TryDeleteAutomationSandbox(temporaryPath, out cleanupError);
            string message = usedTemporaryPersistence
                ? cleaned
                    ? "Stopped the game, deleted the temporary save main/.bak/.tmp files, and restored the default path."
                    : "Stopped the game and restored the default path, but temporary cleanup failed: " +
                      cleanupError
                : "Stopped the game. No temporary CLI save sandbox was active.";
            return Snapshot(controller, "stop_game", cleaned, message);
        }

        [CliCommand(
            "guardian_confirm_start",
            "Select and confirm the human starting territory, then place AI kingdoms",
            Tags = new[] { "guardian", "guardian/play", "guardian/setup" })]
        public static GuardianCliGameOperationResult ConfirmStartingTerritory(
            [CliArg("tile-index", "Zero-based outer-ring tile index (distance equals map radius)", Required = true)]
            int tileIndex)
        {
            if (!TryGetPlayingController("confirm_start", out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                failure.RequestedTileIndex = tileIndex;
                return failure;
            }

            if (!TryValidateRunningGame(controller, "confirm_start", out failure))
            {
                failure.RequestedTileIndex = tileIndex;
                return failure;
            }

            if (controller.State.Phase != GamePhase.Setup)
            {
                return Snapshot(controller, "confirm_start", false,
                    $"Starting territory requires Setup; current phase is {controller.State.Phase}.",
                    requestedTileIndex: tileIndex);
            }

            int tileCount = controller.State.Tiles?.Count ?? 0;
            if (tileIndex < 0 || tileIndex >= tileCount)
            {
                return Snapshot(controller, "confirm_start", false,
                    $"Tile index must be between 0 and {Math.Max(0, tileCount - 1)}; received {tileIndex}.",
                    requestedTileIndex: tileIndex);
            }

            string raisedMessage = null;
            Action<string> messageHandler = message => raisedMessage = message;
            controller.MessageRaised += messageHandler;
            try
            {
                controller.SelectTile(tileIndex);
                controller.ConfirmStartingTerritory();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Snapshot(controller, "confirm_start", false, exception.Message,
                    requestedTileIndex: tileIndex);
            }
            finally
            {
                controller.MessageRaised -= messageHandler;
            }

            bool confirmed = controller.State.Phase == GamePhase.Production &&
                             controller.State.Tiles[tileIndex].RoadOwnerId == 0 &&
                             controller.State.Tiles[tileIndex].StructureOwnerId == 0;
            return Snapshot(controller, "confirm_start", confirmed,
                confirmed
                    ? $"Confirmed tile {tileIndex}; all starting territories placed."
                    : raisedMessage ?? $"Tile {tileIndex} was not a valid starting territory.",
                requestedTileIndex: tileIndex);
        }

        [CliCommand(
            "guardian_prepare_ui_qa",
            "Prepare representative city, fortress, mixed-army, and blockade tiles in the active temporary game",
            Tags = new[] { "guardian", "guardian/play", "guardian/qa" })]
        public static GuardianCliGameOperationResult PrepareUiQa(
            [CliArg("pending-attack",
                "Enter kingdom-attack target mode after preparing the representative tiles")]
            bool pendingAttack = true)
        {
            if (!TryGetPlayingController("prepare_ui_qa",
                    out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                return failure;
            }
            if (!TryValidateRunningGame(controller, "prepare_ui_qa", out failure))
            {
                return failure;
            }
            if (!controller.IsUsingTemporaryAutomationPersistence)
            {
                return Snapshot(controller, "prepare_ui_qa", false,
                    "UI QA preparation is restricted to guardian_start_game's temporary save sandbox.");
            }

            try
            {
                if (controller.AwaitingMoveDestination) controller.CancelMove();
                if (controller.AwaitingAttackTarget) controller.CancelAttack();
                GameState state = controller.State;
                PlayerState human = state.FindPlayer(0);
                PlayerState opponent = state.Players?.Where(player => player != null &&
                        player.PlayerId != 0)
                    .OrderBy(player => player.PlayerId).FirstOrDefault();
                if (human == null || opponent == null || state.Tiles == null)
                {
                    return Snapshot(controller, "prepare_ui_qa", false,
                        "UI QA requires a valid 3- or 4-player map.");
                }

                var pair = state.Tiles.Select((tile, index) => new { Tile = tile, Index = index })
                    .Where(item => item.Tile != null && item.Tile.HasResource &&
                                   (item.Tile.Resource == ResourceType.Food ||
                                    item.Tile.Resource == ResourceType.Iron ||
                                    item.Tile.Resource == ResourceType.Stone))
                    .OrderBy(item => item.Tile.Resource == ResourceType.Food ? 0 :
                        item.Tile.Resource == ResourceType.Iron ? 1 : 2)
                    .ThenBy(item => item.Tile.Coord)
                    .Select(item => new
                    {
                        Source = item,
                        Target = state.Tiles.Select((tile, index) =>
                                new { Tile = tile, Index = index })
                            .Where(target => target.Index != item.Index &&
                                             target.Tile != null &&
                                             target.Tile.HasResource &&
                                             GuardianRules.Distance(item.Tile.Coord,
                                                 target.Tile.Coord) == 1)
                            .OrderBy(target => target.Tile.Coord)
                            .FirstOrDefault(),
                    })
                    .FirstOrDefault(item => item.Target != null);
                if (pair == null)
                {
                    return Snapshot(controller, "prepare_ui_qa", false,
                        "Could not find adjacent representative resource tiles.");
                }

                foreach (TileState tile in state.Tiles.Where(tile => tile != null))
                {
                    tile.RoadOwnerId = -1;
                    tile.Structure = StructureType.None;
                    tile.StructureOwnerId = -1;
                    tile.ProductionDisabledRoundsRemaining = 0;
                    tile.IsInvaderOccupied = false;
                    tile.FortressDelayRemaining = 0;
                }
                foreach (PlayerState player in state.Players.Where(player => player != null))
                {
                    player.Units = new List<UnitStack>();
                    player.ActionsRemaining = Math.Max(GuardianRules.KingdomAttackActionCost,
                        state.Config?.ActionsPerRound ?? 2);
                    player.Resources = new ResourceWallet(10, 10, 10, 10, 10);
                }
                state.Invaders = new List<InvaderState>();
                state.Threat = 0;
                state.CapitalFallen = false;
                state.CommanderDefeated = false;
                state.Phase = GamePhase.Action;
                state.ActivePlayerId = human.PlayerId;
                state.ActionTimeRemainingSeconds = Math.Max(1,
                    state.Config?.ActionPhaseTimeLimitSeconds ?? 60);

                TileState source = pair.Source.Tile;
                TileState target = pair.Target.Tile;
                human.Trait = source.Resource == ResourceType.Food
                    ? KingdomTrait.Agriculture
                    : KingdomTrait.Mining;
                source.RoadOwnerId = human.PlayerId;
                source.Structure = StructureType.City;
                source.StructureOwnerId = human.PlayerId;
                human.Units.Add(new UnitStack(human.PlayerId, source.Coord,
                    UnitType.Militia, 2));
                human.Units.Add(new UnitStack(human.PlayerId, source.Coord,
                    UnitType.Archer, 1));
                human.Units.Add(new UnitStack(human.PlayerId, source.Coord,
                    UnitType.Knight, 1));

                target.RoadOwnerId = opponent.PlayerId;
                target.Structure = StructureType.Fortress;
                target.StructureOwnerId = opponent.PlayerId;
                target.ProductionDisabledRoundsRemaining =
                    GuardianRules.MercenaryBlockadeProductionCount;
                opponent.Units.Add(new UnitStack(opponent.PlayerId, target.Coord,
                    UnitType.Militia, 1));
                opponent.Units.Add(new UnitStack(opponent.PlayerId, target.Coord,
                    UnitType.Archer, 2));
                opponent.Units.Add(new UnitStack(opponent.PlayerId, target.Coord,
                    UnitType.Knight, 1));

                controller.SelectTile(pair.Source.Index);
                if (pendingAttack)
                {
                    controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
                }
                TileVisualData sourceVisual = controller.GetTileVisual(pair.Source.Index);
                TileVisualData targetVisual = controller.GetTileVisual(pair.Target.Index);
                bool prepared = sourceVisual.StructureType == StructureType.City &&
                                sourceVisual.CurrentProductionAmount == 3 &&
                                sourceVisual.MilitiaCount == 2 &&
                                sourceVisual.ArcherCount == 1 &&
                                sourceVisual.KnightCount == 1 &&
                                targetVisual.StructureType == StructureType.Fortress &&
                                targetVisual.ProductionBlocksRemaining == 2 &&
                                targetVisual.MilitiaCount == 1 &&
                                targetVisual.ArcherCount == 2 &&
                                targetVisual.KnightCount == 1 &&
                                controller.AwaitingAttackTarget == pendingAttack;
                if (!prepared || !controller.CommitTemporaryAutomationStateChange())
                {
                    return Snapshot(controller, "prepare_ui_qa", false,
                        "Representative UI QA state could not be committed to the temporary sandbox.");
                }

                return Snapshot(controller, "prepare_ui_qa", true,
                    $"Prepared city tile {pair.Source.Index} (+3, militia 2/archer 1/knight 1) " +
                    $"and blocked fortress tile {pair.Target.Index} (militia 1/archer 2/knight 1). " +
                    $"Pending attack: {pendingAttack}.",
                    requestedTileIndex: pair.Source.Index);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Snapshot(controller, "prepare_ui_qa", false, exception.Message);
            }
        }

        [CliCommand(
            "guardian_prepare_result_qa",
            "Prepare a temporary four-player prestige-victory result screen for visual QA",
            Tags = new[] { "guardian", "guardian/ui", "guardian/qa" })]
        public static GuardianCliGameOperationResult PrepareResultQa()
        {
            if (!TryGetPlayingController("prepare_result_qa",
                    out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                return failure;
            }
            if (!TryValidateRunningGame(controller, "prepare_result_qa", out failure))
            {
                return failure;
            }
            if (!controller.IsUsingTemporaryAutomationPersistence)
            {
                return Snapshot(controller, "prepare_result_qa", false,
                    "Result QA is limited to the temporary CLI save sandbox.");
            }
            if (controller.State.Players == null || controller.State.Players.Count < 3)
            {
                return Snapshot(controller, "prepare_result_qa", false,
                    "At least three kingdoms are required for result QA.");
            }

            try
            {
                int[] prestigeByRank = { 24, 16, 11, 7 };
                foreach (TileState tile in controller.State.Tiles)
                {
                    tile.RoadOwnerId = -1;
                    tile.Structure = StructureType.None;
                    tile.StructureOwnerId = -1;
                }

                var reservedIndices = new HashSet<int>();
                foreach (PlayerState player in controller.State.Players)
                {
                    foreach (HexCoord coord in (player.Units ?? new List<UnitStack>())
                                 .Where(stack => stack != null && stack.Count > 0)
                                 .Select(stack => stack.Coord).Distinct())
                    {
                        int index = controller.State.Tiles.FindIndex(tile =>
                            tile != null && tile.Coord == coord);
                        if (index >= 0) reservedIndices.Add(index);
                    }
                }

                int nextFreeTile = 0;
                for (int i = 0; i < controller.State.Players.Count; i++)
                {
                    PlayerState player = controller.State.Players[i];
                    int requestedPrestige = prestigeByRank[
                        Mathf.Min(i, prestigeByRank.Length - 1)];
                    player.Prestige = requestedPrestige;
                    player.TechnologiesResearched = 0;
                    player.ResearchedTechnologies = new List<TechnologyId>();
                    player.CompletedPersonalGoals = 0;
                    player.ActionsRemaining = 0;

                    int remaining = requestedPrestige;
                    foreach (HexCoord coord in (player.Units ?? new List<UnitStack>())
                                 .Where(stack => stack != null && stack.Count > 0)
                                 .Select(stack => stack.Coord).Distinct())
                    {
                        if (remaining <= 0) break;
                        TileState occupied = controller.State.FindTile(coord);
                        if (occupied == null) continue;
                        occupied.Structure = StructureType.Settlement;
                        occupied.StructureOwnerId = player.PlayerId;
                        remaining--;
                    }

                    while (remaining > 0)
                    {
                        while (nextFreeTile < controller.State.Tiles.Count &&
                               reservedIndices.Contains(nextFreeTile)) nextFreeTile++;
                        if (nextFreeTile >= controller.State.Tiles.Count)
                        {
                            throw new InvalidOperationException(
                                "Result QA could not allocate the requested current-board prestige.");
                        }
                        TileState tile = controller.State.Tiles[nextFreeTile++];
                        tile.Structure = StructureType.Settlement;
                        tile.StructureOwnerId = player.PlayerId;
                        remaining--;
                    }
                }

                controller.State.Phase = GamePhase.Action;
                controller.State.ActionTimeRemainingSeconds = 0f;
                controller.NextPhase();
                bool prepared = controller.IsGameOver &&
                                controller.State.Phase == GamePhase.Finished &&
                                !string.IsNullOrEmpty(controller.ResultTitle);
                return Snapshot(controller, "prepare_result_qa", prepared,
                    prepared
                        ? "Prepared a prestige-victory result screen in the temporary sandbox."
                        : "The temporary game did not enter the result state.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Snapshot(controller, "prepare_result_qa", false, exception.Message);
            }
        }

        [CliCommand(
            "guardian_next_phase",
            "Advance the current game to its next phase",
            Tags = new[] { "guardian", "guardian/play" })]
        public static GuardianCliGameOperationResult NextPhase()
        {
            if (!TryGetPlayingController("next_phase", out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                return failure;
            }

            if (!TryValidateRunningGame(controller, "next_phase", out failure))
            {
                return failure;
            }

            if (!controller.CanAdvancePhase)
            {
                string reason = controller.State.Phase == GamePhase.Setup
                    ? "Setup cannot advance directly. Select a StartingCandidateIndices tile and use guardian_confirm_start."
                    : controller.AwaitingMoveDestination
                        ? "Complete or cancel the pending unit move before advancing."
                        : controller.AwaitingAttackTarget
                            ? "Complete or cancel the pending kingdom attack before advancing."
                        : "The current game cannot advance to another phase.";
                return Snapshot(controller, "next_phase", false, reason);
            }

            int previousRound = controller.State.RoundNumber;
            GamePhase previousPhase = controller.State.Phase;

            try
            {
                controller.NextPhase();
                bool advanced = controller.State != null &&
                                (controller.State.RoundNumber != previousRound ||
                                 controller.State.Phase != previousPhase || controller.IsGameOver);
                return Snapshot(controller, "next_phase", advanced,
                    advanced
                        ? $"Advanced from round {previousRound} {previousPhase}."
                        : $"Round {previousRound} {previousPhase} did not advance.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Snapshot(controller, "next_phase", false, exception.Message);
            }
        }

        [CliCommand(
            "guardian_select_tile",
            "Select a map tile by zero-based tile index (also completes a pending move or attack)",
            Tags = new[] { "guardian", "guardian/play" })]
        public static GuardianCliGameOperationResult SelectTile(
            [CliArg("tile-index", "Zero-based tile index", Required = true)] int tileIndex)
        {
            if (!TryGetPlayingController("select_tile", out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                failure.RequestedTileIndex = tileIndex;
                return failure;
            }

            if (!TryValidateRunningGame(controller, "select_tile", out failure))
            {
                failure.RequestedTileIndex = tileIndex;
                return failure;
            }

            int tileCount = controller.State.Tiles?.Count ?? 0;
            if (tileIndex < 0 || tileIndex >= tileCount)
            {
                return Snapshot(controller, "select_tile", false,
                    $"Tile index must be between 0 and {Math.Max(0, tileCount - 1)}; received {tileIndex}.",
                    requestedTileIndex: tileIndex);
            }

            bool wasAwaitingDestination = controller.AwaitingMoveDestination;
            bool wasAwaitingAttack = controller.AwaitingAttackTarget;
            string raisedMessage = null;
            Action<string> messageHandler = message => raisedMessage = message;
            controller.MessageRaised += messageHandler;
            try
            {
                controller.SelectTile(tileIndex);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Snapshot(controller, "select_tile", false, exception.Message,
                    requestedTileIndex: tileIndex);
            }
            finally
            {
                controller.MessageRaised -= messageHandler;
            }

            bool selected = controller.SelectedTileIndex == tileIndex;
            string successMessage = wasAwaitingDestination
                ? "Processed the selected tile as the pending move destination."
                : wasAwaitingAttack
                    ? "Processed the selected tile as the pending kingdom attack target."
                : $"Selected tile {tileIndex}.";
            return Snapshot(controller, "select_tile", selected,
                selected ? raisedMessage ?? successMessage : raisedMessage ?? $"Tile {tileIndex} was not selected.",
                requestedTileIndex: tileIndex);
        }

        [CliCommand(
            "guardian_set_move_selection",
            "Set the exact militia, archer, and knight counts for a pending normal move",
            Tags = new[] { "guardian", "guardian/play", "guardian/qa" })]
        public static GuardianCliGameOperationResult SetMoveSelection(
            [CliArg("militia-count", "Militia selected to move", Required = true)]
            int militiaCount,
            [CliArg("archer-count", "Archers selected to move", Required = true)]
            int archerCount,
            [CliArg("knight-count", "Knights selected to move", Required = true)]
            int knightCount)
        {
            if (!TryGetPlayingController("set_move_selection",
                    out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                return failure;
            }
            if (!TryValidateRunningGame(controller, "set_move_selection", out failure))
            {
                return failure;
            }

            bool accepted = controller.TrySetPendingMoveSelection(
                militiaCount, archerCount, knightCount, out string failureReason);
            return Snapshot(controller, "set_move_selection", accepted,
                accepted
                    ? $"Selected militia {militiaCount}, archer {archerCount}, knight {knightCount} for movement."
                    : failureReason);
        }

        [CliCommand(
            "guardian_execute_command",
            "Execute a PrototypeCommand by enum name during the action phase",
            Tags = new[] { "guardian", "guardian/play" })]
        public static GuardianCliGameOperationResult ExecuteCommand(
            [CliArg("command", "PrototypeCommand enum name", Required = true)] string command)
        {
            if (!TryGetPlayingController("execute_command", out GuardianGameController controller,
                    out GuardianCliGameOperationResult failure))
            {
                failure.RequestedCommand = command;
                failure.AvailableCommands = Enum.GetNames(typeof(PrototypeCommand));
                return failure;
            }

            if (!TryValidateRunningGame(controller, "execute_command", out failure))
            {
                failure.RequestedCommand = command;
                failure.AvailableCommands = Enum.GetNames(typeof(PrototypeCommand));
                return failure;
            }

            string normalizedCommand = command?.Trim();
            bool isNamedValue = Enum.GetNames(typeof(PrototypeCommand))
                .Any(name => string.Equals(name, normalizedCommand, StringComparison.OrdinalIgnoreCase));
            if (!isNamedValue || !Enum.TryParse(normalizedCommand, true, out PrototypeCommand parsedCommand))
            {
                GuardianCliGameOperationResult invalid = Snapshot(controller, "execute_command", false,
                    $"Unknown PrototypeCommand '{command ?? string.Empty}'. Pass one of AvailableCommands.",
                    requestedCommand: command);
                invalid.AvailableCommands = Enum.GetNames(typeof(PrototypeCommand));
                return invalid;
            }

            if (controller.State.Phase != GamePhase.Action)
            {
                return Snapshot(controller, "execute_command", false,
                    $"PrototypeCommand actions require the Action phase; current phase is {controller.State.Phase}.",
                    requestedCommand: parsedCommand.ToString());
            }

            if (controller.State.Players == null || controller.State.Players.Count == 0)
            {
                return Snapshot(controller, "execute_command", false,
                    "The game has no active player state.", requestedCommand: parsedCommand.ToString());
            }

            PlayerState player = controller.State.Players[0];
            if (player.ActionsRemaining <= 0)
            {
                return Snapshot(controller, "execute_command", false,
                    "The human player has no actions remaining this round.",
                    requestedCommand: parsedCommand.ToString());
            }
            if (parsedCommand == PrototypeCommand.AttackKingdom &&
                player.ActionsRemaining < GuardianRules.KingdomAttackActionCost)
            {
                return Snapshot(controller, "execute_command", false,
                    "Kingdom attack requires 2 actions remaining.",
                    requestedCommand: parsedCommand.ToString());
            }

            bool requiresTile = parsedCommand != PrototypeCommand.ResearchTechnology;
            int selectedTileIndex = controller.SelectedTileIndex;
            int tileCount = controller.State.Tiles?.Count ?? 0;
            if (requiresTile && (selectedTileIndex < 0 || selectedTileIndex >= tileCount))
            {
                return Snapshot(controller, "execute_command", false,
                    "Select a valid tile before executing this command.",
                    requestedCommand: parsedCommand.ToString());
            }

            int actionsBefore = player.ActionsRemaining;
            bool awaitingBefore = controller.AwaitingMoveDestination;
            bool awaitingAttackBefore = controller.AwaitingAttackTarget;
            string raisedMessage = null;
            Action<string> messageHandler = message => raisedMessage = message;
            controller.MessageRaised += messageHandler;
            try
            {
                controller.ExecuteCommand(parsedCommand);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                return Snapshot(controller, "execute_command", false, exception.Message,
                    requestedCommand: parsedCommand.ToString());
            }
            finally
            {
                controller.MessageRaised -= messageHandler;
            }

            bool succeeded = parsedCommand == PrototypeCommand.MoveUnits
                ? !awaitingBefore && controller.AwaitingMoveDestination
                : parsedCommand == PrototypeCommand.AttackKingdom
                    ? !awaitingAttackBefore && controller.AwaitingAttackTarget
                : player.ActionsRemaining < actionsBefore;
            return Snapshot(controller, "execute_command", succeeded,
                succeeded
                    ? raisedMessage ?? $"Executed {parsedCommand}."
                    : raisedMessage ?? $"{parsedCommand} did not change the game state.",
                requestedCommand: parsedCommand.ToString());
        }

        private static void RunQueuedWindowsBuild()
        {
            lock (BuildStatusLock)
            {
                GuardianCliBuildStatus queuedStatus = EnsureBuildStatus();
                if (queuedStatus.Status != BuildStatusQueued)
                {
                    return;
                }

                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    FailQueuedBuild("Windows build was cancelled because Unity entered Play Mode.");
                    return;
                }

                if (EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed)
                {
                    FailQueuedBuild(EditorApplication.isCompiling
                        ? "Windows build was cancelled because script compilation started."
                        : "Windows build was cancelled because script compilation failed.");
                    return;
                }

                if (BuildPipeline.isBuildingPlayer)
                {
                    FailQueuedBuild("Windows build was cancelled because another player build started first.");
                    return;
                }
            }

            DateTime startedAt = DateTime.UtcNow;
            string outputPath;
            lock (BuildStatusLock)
            {
                GuardianCliBuildStatus status = EnsureBuildStatus();
                status.Status = BuildStatusBuilding;
                status.Success = false;
                status.HasResult = false;
                status.Message = "Windows build is running.";
                status.StartedAtUtc = startedAt.ToString("O");
                status.CompletedAtUtc = string.Empty;
                outputPath = status.OutputPath;
                PersistBuildStatusLocked();
            }

            try
            {
                bool buildReportedSuccess = false;
                string buildReportedFailure = null;
                Application.LogCallback buildLogHandler = (condition, stackTrace, type) =>
                {
                    if (condition.StartsWith("[Continent Guardian] Windows 빌드 완료:",
                            StringComparison.Ordinal))
                    {
                        buildReportedSuccess = true;
                    }
                    else if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) &&
                             condition.StartsWith("[Continent Guardian]", StringComparison.Ordinal))
                    {
                        buildReportedFailure = condition;
                    }
                };

                Application.logMessageReceived += buildLogHandler;
                try
                {
                    GuardianProjectSetup.BuildWindows();
                }
                finally
                {
                    Application.logMessageReceived -= buildLogHandler;
                }

                bool built = buildReportedSuccess && File.Exists(outputPath);
                lock (BuildStatusLock)
                {
                    GuardianCliBuildStatus status = EnsureBuildStatus();
                    status.Status = built ? BuildStatusCompleted : BuildStatusFailed;
                    status.Success = built;
                    status.HasResult = true;
                    status.Message = built
                        ? $"Windows build created: {outputPath}"
                        : buildReportedFailure ??
                          "Windows build did not report successful completion. Check the Unity Console.";
                    PersistBuildStatusLocked();
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                lock (BuildStatusLock)
                {
                    GuardianCliBuildStatus status = EnsureBuildStatus();
                    status.Status = BuildStatusFailed;
                    status.Success = false;
                    status.HasResult = true;
                    status.Message = exception.Message;
                    PersistBuildStatusLocked();
                }
            }
            finally
            {
                lock (BuildStatusLock)
                {
                    EnsureBuildStatus().CompletedAtUtc = DateTime.UtcNow.ToString("O");
                    PersistBuildStatusLocked();
                }
            }
        }

        private static void FailQueuedBuild(string message)
        {
            lock (BuildStatusLock)
            {
                GuardianCliBuildStatus status = EnsureBuildStatus();
                status.Status = BuildStatusFailed;
                status.Success = false;
                status.HasResult = true;
                status.Message = message;
                status.CompletedAtUtc = DateTime.UtcNow.ToString("O");
                PersistBuildStatusLocked();
            }
        }

        private static GuardianCliBuildStatus RejectedBuildRequest(string message)
        {
            lock (BuildStatusLock)
            {
                GuardianCliBuildStatus result = CopyBuildStatus(EnsureBuildStatus());
                result.QueueAccepted = false;
                result.Message = message;
                return result;
            }
        }

        private static GuardianCliBuildStatus EnsureBuildStatus()
        {
            lock (BuildStatusLock)
            {
                if (windowsBuildStatus == null)
                {
                    windowsBuildStatus = new GuardianCliBuildStatus
                    {
                        QueueAccepted = false,
                        Status = BuildStatusIdle,
                        Success = false,
                        HasResult = false,
                        Message = "No Windows build has been queued in this editor session.",
                        OutputPath = GetWindowsBuildOutputPath(),
                        RequestedAtUtc = string.Empty,
                        StartedAtUtc = string.Empty,
                        CompletedAtUtc = string.Empty
                    };
                }

                return windowsBuildStatus;
            }
        }

        private static GuardianCliBuildStatus LoadBuildStatus()
        {
            try
            {
                if (!File.Exists(BuildStatusFilePath))
                {
                    return null;
                }

                GuardianCliBuildStatusRecord record =
                    JsonUtility.FromJson<GuardianCliBuildStatusRecord>(File.ReadAllText(BuildStatusFilePath));
                if (record == null || !string.Equals(record.EditorSessionId, BuildSessionId,
                        StringComparison.Ordinal) || string.IsNullOrEmpty(record.Status))
                {
                    return null;
                }

                return new GuardianCliBuildStatus
                {
                    QueueAccepted = record.QueueAccepted,
                    Status = record.Status,
                    Success = record.Success,
                    HasResult = record.HasResult,
                    Message = record.Message ?? string.Empty,
                    OutputPath = string.IsNullOrEmpty(record.OutputPath)
                        ? GetWindowsBuildOutputPath()
                        : record.OutputPath,
                    RequestedAtUtc = record.RequestedAtUtc ?? string.Empty,
                    StartedAtUtc = record.StartedAtUtc ?? string.Empty,
                    CompletedAtUtc = record.CompletedAtUtc ?? string.Empty
                };
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Continent Guardian CLI] Build status recovery failed: " + exception.Message);
                return null;
            }
        }

        private static void PersistBuildStatusLocked()
        {
            if (windowsBuildStatus == null || string.IsNullOrEmpty(BuildStatusFilePath))
            {
                return;
            }

            try
            {
                string directory = Path.GetDirectoryName(BuildStatusFilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var record = new GuardianCliBuildStatusRecord
                {
                    EditorSessionId = BuildSessionId,
                    QueueAccepted = windowsBuildStatus.QueueAccepted,
                    Status = windowsBuildStatus.Status,
                    Success = windowsBuildStatus.Success,
                    HasResult = windowsBuildStatus.HasResult,
                    Message = windowsBuildStatus.Message,
                    OutputPath = windowsBuildStatus.OutputPath,
                    RequestedAtUtc = windowsBuildStatus.RequestedAtUtc,
                    StartedAtUtc = windowsBuildStatus.StartedAtUtc,
                    CompletedAtUtc = windowsBuildStatus.CompletedAtUtc
                };
                File.WriteAllText(BuildStatusFilePath, JsonUtility.ToJson(record));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Continent Guardian CLI] Build status persistence failed: " + exception.Message);
            }
        }

        private static GuardianCliBuildStatus CopyBuildStatus(GuardianCliBuildStatus source)
        {
            return new GuardianCliBuildStatus
            {
                QueueAccepted = source.QueueAccepted,
                Status = source.Status,
                Success = source.Success,
                HasResult = source.HasResult,
                Message = source.Message,
                OutputPath = source.OutputPath,
                RequestedAtUtc = source.RequestedAtUtc,
                StartedAtUtc = source.StartedAtUtc,
                CompletedAtUtc = source.CompletedAtUtc
            };
        }

        private static string GetWindowsBuildOutputPath()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            return Path.GetFullPath(Path.Combine(projectRoot, WindowsBuildPath));
        }

        [Serializable]
        private sealed class GuardianCliBuildStatusRecord
        {
            public string EditorSessionId;
            public bool QueueAccepted;
            public string Status;
            public bool Success;
            public bool HasResult;
            public string Message;
            public string OutputPath;
            public string RequestedAtUtc;
            public string StartedAtUtc;
            public string CompletedAtUtc;
        }

        private static bool TryGetPlayingController(string operation,
            out GuardianGameController controller, out GuardianCliGameOperationResult failure)
        {
            controller = null;
            failure = null;

            if (EditorApplication.isCompiling)
            {
                failure = Snapshot(null, operation, false, "Wait for Unity script compilation to finish.");
                return false;
            }

            if (!EditorApplication.isPlaying || !Application.isPlaying)
            {
                failure = Snapshot(null, operation, false,
                    "Enter Play Mode before using Continent Guardian play commands.");
                return false;
            }

            controller = UnityEngine.Object.FindFirstObjectByType<GuardianGameController>();
            if (controller == null)
            {
                failure = Snapshot(null, operation, false,
                    "No active GuardianGameController was found in the running scene.");
                return false;
            }

            return true;
        }

        private static bool TryPrepareAutomationSandbox(GuardianGameController controller,
            out string saveFilePath, out string failureReason)
        {
            saveFilePath = string.Empty;
            failureReason = string.Empty;
            if (controller == null)
            {
                failureReason = "No active GuardianGameController was found.";
                return false;
            }

            string previousTemporaryPath = controller.TemporaryAutomationSavePath;
            if (!string.IsNullOrEmpty(previousTemporaryPath) &&
                !TryDeleteAutomationSandbox(previousTemporaryPath, out failureReason))
            {
                return false;
            }

            try
            {
                string directory = Path.Combine(Path.GetTempPath(),
                    AutomationSandboxPrefix + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directory);
                saveFilePath = Path.Combine(directory, AutomationSaveFileName);
                if (controller.TryUseTemporaryAutomationPersistence(saveFilePath,
                        out failureReason))
                {
                    return true;
                }

                TryDeleteAutomationSandbox(saveFilePath, out _);
                saveFilePath = string.Empty;
                return false;
            }
            catch (Exception exception)
            {
                failureReason = "Could not create a temporary CLI save sandbox: " + exception.Message;
                if (!string.IsNullOrEmpty(saveFilePath))
                {
                    TryDeleteAutomationSandbox(saveFilePath, out _);
                }
                saveFilePath = string.Empty;
                return false;
            }
        }

        private static bool CleanupCurrentAutomationSandbox(GuardianGameController controller,
            out string failureReason)
        {
            failureReason = string.Empty;
            if (controller == null || !controller.IsUsingTemporaryAutomationPersistence)
            {
                return true;
            }

            string temporaryPath = controller.TemporaryAutomationSavePath;
            if (controller.HasGame) controller.ReturnToMenu();
            controller.RestoreDefaultPersistencePath();
            return TryDeleteAutomationSandbox(temporaryPath, out failureReason);
        }

        private static bool TryDeleteAutomationSandbox(string saveFilePath,
            out string failureReason)
        {
            failureReason = string.Empty;
            if (string.IsNullOrEmpty(saveFilePath)) return true;
            try
            {
                string fullSavePath = Path.GetFullPath(saveFilePath);
                string tempRoot = Path.GetFullPath(Path.GetTempPath())
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                string directory = Path.GetDirectoryName(fullSavePath) ?? string.Empty;
                string directoryName = Path.GetFileName(directory);
                if (!fullSavePath.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(Path.GetFileName(fullSavePath), AutomationSaveFileName,
                        StringComparison.OrdinalIgnoreCase) ||
                    !directoryName.StartsWith(AutomationSandboxPrefix,
                        StringComparison.OrdinalIgnoreCase))
                {
                    failureReason = "Refused to delete a path outside the dedicated CLI Temp sandbox.";
                    return false;
                }

                foreach (string path in new[]
                         {
                             fullSavePath, fullSavePath + ".bak", fullSavePath + ".tmp"
                         })
                {
                    if (File.Exists(path)) File.Delete(path);
                }
                if (Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory, false);
                }
                return true;
            }
            catch (Exception exception)
            {
                failureReason = "Temporary CLI save cleanup failed: " + exception.Message;
                return false;
            }
        }

        private static bool TryValidateRunningGame(GuardianGameController controller, string operation,
            out GuardianCliGameOperationResult failure)
        {
            failure = null;
            if (!controller.HasGame || controller.State == null)
            {
                failure = Snapshot(controller, operation, false,
                    "No game is running. Use guardian_start_game first.");
                return false;
            }

            if (controller.IsGameOver)
            {
                failure = Snapshot(controller, operation, false,
                    "The current game is over. Start a new game before issuing this command.");
                return false;
            }

            return true;
        }

        internal static GuardianCliGameOperationResult Snapshot(GuardianGameController controller,
            string operation, bool success, string message, string requestedCommand = null,
            int requestedTileIndex = -1, int requestedPlayerCount = 0)
        {
            GameState state = controller != null && controller.HasGame ? controller.State : null;
            VictoryResult victory = state == null ? null : GuardianRules.EvaluateVictory(state);
            PlayerState activePlayer = state?.Players != null && state.Players.Count > 0
                ? state.Players[0]
                : null;
            GuardianCliTileProduction[] tileProduction = state?.Tiles == null || controller == null
                ? Array.Empty<GuardianCliTileProduction>()
                : state.Tiles.Select((tile, index) =>
                {
                    TileVisualData visual = controller.GetTileVisual(index);
                    return new GuardianCliTileProduction
                    {
                        TileIndex = index,
                        Q = tile != null ? tile.Coord.Q : 0,
                        R = tile != null ? tile.Coord.R : 0,
                        CoordinateLabel = visual.CoordinateLabel ?? string.Empty,
                        RegionType = visual.RegionType.ToString(),
                        RegionName = visual.RegionName ?? string.Empty,
                        IsCapital = visual.IsCapital,
                        HasResource = visual.HasResource,
                        ResourceType = visual.HasResource
                            ? visual.ResourceType.ToString()
                            : "None",
                        ResourceName = visual.HasResource
                            ? controller.GetResourceName(visual.ResourceType)
                            : string.Empty,
                        CurrentProductionAmount = visual.CurrentProductionAmount,
                        ProductionOwnerId = visual.ProductionOwnerId,
                        ProductionBlocksRemaining = visual.ProductionBlocksRemaining,
                        IsProductionBlocked = visual.ProductionOwnerId >= 0 &&
                                              visual.ProductionBlocksRemaining > 0,
                        ProductionLabel = visual.ProductionLabel ?? string.Empty,
                        TerritoryOwnerId = visual.TerritoryOwnerId,
                        TerritoryOwnerName = visual.TerritoryOwnerName ?? string.Empty,
                        TerritoryOwnerColor = ColorUtility.ToHtmlStringRGBA(visual.OwnerColor),
                        HasTerritoryOwner = visual.HasOwner,
                        RoadOwnerId = visual.RoadOwnerId,
                        RoadOwnerName = visual.RoadOwnerName ?? string.Empty,
                        HasRoad = visual.HasRoad,
                        StructureType = visual.StructureType.ToString(),
                        StructureOwnerId = visual.StructureOwnerId,
                        StructureOwnerName = visual.StructureOwnerName ?? string.Empty,
                        StructureName = visual.StructureName ?? string.Empty,
                        UnitOwnerId = visual.UnitOwnerId,
                        UnitOwnerName = visual.UnitOwnerName ?? string.Empty,
                        UnitOwnerColor = ColorUtility.ToHtmlStringRGBA(visual.UnitOwnerColor),
                        HasUnitOwner = visual.HasUnitOwner,
                        MilitiaCount = visual.MilitiaCount,
                        ArcherCount = visual.ArcherCount,
                        KnightCount = visual.KnightCount,
                        UnitAttackPower = visual.UnitAttackPower,
                        UnitDefensePower = visual.UnitDefensePower,
                        StructureDefensePower = visual.StructureDefensePower,
                        TerrainDefensePower = visual.TerrainDefensePower,
                        TotalDefensePower = visual.TotalDefensePower,
                        MilitiaAttackPower = visual.MilitiaAttackPower,
                        MilitiaDefensePower = visual.MilitiaDefensePower,
                        ArcherAttackPower = visual.ArcherAttackPower,
                        ArcherDefensePower = visual.ArcherDefensePower,
                        KnightAttackPower = visual.KnightAttackPower,
                        KnightDefensePower = visual.KnightDefensePower,
                        IsSelected = visual.IsSelected,
                        IsSetupCandidate = visual.IsSetupCandidate,
                        CanMoveFrom = visual.CanMoveFrom,
                        IsMoveDestination = visual.IsMoveDestination,
                        CanAttackFrom = visual.CanAttackFrom,
                        IsAttackTarget = visual.IsAttackTarget,
                        IsMercenaryTarget = visual.IsMercenaryTarget,
                    };
                }).ToArray();
            GuardianCliTileProduction selectedTileProduction = tileProduction
                .FirstOrDefault(tile => tile.TileIndex == (controller?.SelectedTileIndex ?? -1));
            GuardianCliRecruitmentOption[] recruitmentOptions =
                Enum.GetValues(typeof(UnitType)).Cast<UnitType>().Select(unitType =>
                {
                    string failureReason = "No active controller.";
                    bool canRecruit = controller != null &&
                                      controller.CanRecruit(unitType, out failureReason);
                    return new GuardianCliRecruitmentOption
                    {
                        UnitType = unitType.ToString(),
                        CanRecruit = canRecruit,
                        FailureReason = canRecruit ? string.Empty : failureReason,
                        BaseCost = GuardianRules.GetUnitCost(unitType),
                        EffectiveCost = GuardianRules.GetUnitCost(unitType, activePlayer,
                            state?.Config),
                        InfluenceRequirement = unitType == UnitType.Knight
                            ? GuardianRules.KnightRecruitmentInfluenceRequirement
                            : 0,
                    };
                }).ToArray();

            return new GuardianCliGameOperationResult
            {
                Success = success,
                Message = message,
                Operation = operation,
                RequestedCommand = requestedCommand,
                RequestedTileIndex = requestedTileIndex,
                RequestedPlayerCount = requestedPlayerCount,
                IsPlaying = EditorApplication.isPlaying && Application.isPlaying,
                HasRunningGame = state != null,
                IsGameOver = controller != null && controller.IsGameOver,
                PrestigeVictoryTarget = GuardianRules.PrestigeVictoryTarget,
                VictoryStatus = victory?.Status.ToString() ?? VictoryStatus.InProgress.ToString(),
                WinnerPlayerIds = victory?.WinnerPlayerIds?.ToArray() ?? Array.Empty<int>(),
                ResultTitle = controller?.ResultTitle ?? string.Empty,
                ResultBody = controller?.ResultBody ?? string.Empty,
                KnightRecruitmentInfluenceRequirement =
                    GuardianRules.KnightRecruitmentInfluenceRequirement,
                KingdomAttackActionCost = GuardianRules.KingdomAttackActionCost,
                RecruitmentOptions = recruitmentOptions,
                InvaderSystemEnabled = false,
                CanAdvancePhase = controller != null && controller.CanAdvancePhase,
                CanConfirmStartingTerritory = controller != null &&
                                              controller.CanConfirmStartingTerritory,
                StartingCandidateIndices = controller?.GetStartingTerritoryCandidateIndices() ??
                                           Array.Empty<int>(),
                AwaitingMoveDestination = controller != null && controller.AwaitingMoveDestination,
                MoveSourceTileIndex = controller?.MoveSourceTileIndex ?? -1,
                PendingMoveMilitiaCount = controller?.PendingMoveMilitiaCount ?? 0,
                PendingMoveArcherCount = controller?.PendingMoveArcherCount ?? 0,
                PendingMoveKnightCount = controller?.PendingMoveKnightCount ?? 0,
                PendingMoveUnitCount = controller?.PendingMoveUnitCount ?? 0,
                AvailableMoveMilitiaCount = controller?.GetPendingMoveAvailableCount(
                    UnitType.Militia) ?? 0,
                AvailableMoveArcherCount = controller?.GetPendingMoveAvailableCount(
                    UnitType.Archer) ?? 0,
                AvailableMoveKnightCount = controller?.GetPendingMoveAvailableCount(
                    UnitType.Knight) ?? 0,
                ValidMoveDestinationIndices = controller?.ValidMoveDestinationIndices ??
                                               Array.Empty<int>(),
                CanMoveFromSelectedTile = controller != null &&
                                          controller.CanMoveFromSelectedTile,
                AwaitingAttackTarget = controller != null && controller.AwaitingAttackTarget,
                AttackSourceTileIndex = controller?.AttackSourceTileIndex ?? -1,
                ValidAttackTargetIndices = controller?.ValidAttackTargetIndices ??
                                           Array.Empty<int>(),
                CanAttackFromSelectedTile = controller != null &&
                                            controller.CanAttackFromSelectedTile,
                LastAttackResult = controller?.LastAttackResult,
                CanHireMercenaries = controller != null && controller.CanHireMercenaries,
                MercenaryTargetTileIndices = controller?.GetMercenaryTargetTileIndices() ??
                                             Array.Empty<int>(),
                SelectedTileProductionBlocksRemaining = controller == null
                    ? 0
                    : controller.GetProductionBlocksRemaining(controller.SelectedTileIndex),
                TileProduction = tileProduction,
                SelectedTileProduction = selectedTileProduction,
                MercenaryRaidOrdinal = state?.MercenaryRaidOrdinal ?? 0,
                MercenaryIronCost = GuardianRules.MercenaryHireIronCost,
                MercenaryProductionBlockadeCount =
                    GuardianRules.MercenaryBlockadeProductionCount,
                LatestLog = controller?.Logs?.FirstOrDefault() ?? string.Empty,
                ActionTimeRemainingSeconds = controller?.ActionTimeRemainingSeconds ?? 0f,
                ActionTimeLimitSeconds = controller?.ActionTimeLimitSeconds ?? 0f,
                IsActionTimerRunning = controller != null && controller.IsActionTimerRunning,
                IsActionTimerPaused = controller != null && controller.IsActionTimerPaused,
                HasActionTimerFault = controller != null && controller.HasActionTimerFault,
                UnlimitedRounds = true,
                MaxRounds = controller?.MaxRounds ?? 0,
                Round = state?.RoundNumber ?? 0,
                Phase = state?.Phase.ToString() ?? "None",
                PlayerCount = state?.Players?.Count ?? 0,
                TileCount = state?.Tiles?.Count ?? 0,
                ActivePlayerId = state?.ActivePlayerId ?? -1,
                SelectedTileIndex = controller?.SelectedTileIndex ?? -1,
                ActionsRemaining = activePlayer?.ActionsRemaining ?? 0,
                Iron = activePlayer?.Resources?.Iron ?? 0,
                IsTemporaryPersistence = controller != null &&
                                         controller.IsUsingTemporaryAutomationPersistence,
                TemporarySavePath = controller?.TemporaryAutomationSavePath ?? string.Empty
            };
        }
    }

    [Serializable]
    public sealed class GuardianCliStatus
    {
        public string Status { get; set; }
        public string UnityVersion { get; set; }
        public string ProjectPath { get; set; }
        public string ActiveScene { get; set; }
        public bool IsPlaying { get; set; }
        public bool IsCompiling { get; set; }
        public bool HasRunningGame { get; set; }
        public bool IsGameOver { get; set; }
        public bool InvaderSystemEnabled { get; set; }
        public bool UnlimitedRounds { get; set; }
        public int MaxRounds { get; set; }
        public int PrestigeVictoryTarget { get; set; }
        public int KnightRecruitmentInfluenceRequirement { get; set; }
        public int KingdomAttackActionCost { get; set; }
        public string VictoryStatus { get; set; }
        public int[] WinnerPlayerIds { get; set; }
        public string ResultTitle { get; set; }
        public string ResultBody { get; set; }
        public int Round { get; set; }
        public string Phase { get; set; }
        public int PlayerCount { get; set; }
        public int TileCount { get; set; }
        public int SelectedTileIndex { get; set; }
        public bool IsTemporaryPersistence { get; set; }
        public string TemporarySavePath { get; set; }
    }

    [Serializable]
    public sealed class GuardianCliUiStatus
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string Screen { get; set; }
        public int MenuPlayerCount { get; set; }
        public bool IsModalOpen { get; set; }
        public bool IsBoardInputEnabled { get; set; }
        public bool IsPlaying { get; set; }
        public bool HasRunningGame { get; set; }
        public bool IsActionTimerPaused { get; set; }
        public float ActionTimeRemainingSeconds { get; set; }
    }

    [Serializable]
    public sealed class GuardianCliValidationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string[] Errors { get; set; }
    }

    [Serializable]
    public sealed class GuardianCliOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }

        public static GuardianCliOperationResult Passed(string message)
        {
            return new GuardianCliOperationResult { Success = true, Message = message };
        }

        public static GuardianCliOperationResult Failed(string message)
        {
            return new GuardianCliOperationResult { Success = false, Message = message };
        }
    }

    [Serializable]
    public sealed class GuardianCliBuildStatus
    {
        public bool QueueAccepted { get; set; }
        public string Status { get; set; }
        public bool Success { get; set; }
        public bool HasResult { get; set; }
        public string Message { get; set; }
        public string OutputPath { get; set; }
        public string RequestedAtUtc { get; set; }
        public string StartedAtUtc { get; set; }
        public string CompletedAtUtc { get; set; }
    }

    [Serializable]
    public sealed class GuardianCliGameOperationResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public string Operation { get; set; }
        public string RequestedCommand { get; set; }
        public string[] AvailableCommands { get; set; }
        public int RequestedTileIndex { get; set; }
        public int RequestedPlayerCount { get; set; }
        public bool IsPlaying { get; set; }
        public bool HasRunningGame { get; set; }
        public bool IsGameOver { get; set; }
        public int PrestigeVictoryTarget { get; set; }
        public string VictoryStatus { get; set; }
        public int[] WinnerPlayerIds { get; set; }
        public string ResultTitle { get; set; }
        public string ResultBody { get; set; }
        public int KnightRecruitmentInfluenceRequirement { get; set; }
        public int KingdomAttackActionCost { get; set; }
        public GuardianCliRecruitmentOption[] RecruitmentOptions { get; set; }
        public bool InvaderSystemEnabled { get; set; }
        public bool CanAdvancePhase { get; set; }
        public bool CanConfirmStartingTerritory { get; set; }
        public int[] StartingCandidateIndices { get; set; }
        public bool AwaitingMoveDestination { get; set; }
        public int MoveSourceTileIndex { get; set; }
        public int PendingMoveMilitiaCount { get; set; }
        public int PendingMoveArcherCount { get; set; }
        public int PendingMoveKnightCount { get; set; }
        public int PendingMoveUnitCount { get; set; }
        public int AvailableMoveMilitiaCount { get; set; }
        public int AvailableMoveArcherCount { get; set; }
        public int AvailableMoveKnightCount { get; set; }
        public int[] ValidMoveDestinationIndices { get; set; }
        public bool CanMoveFromSelectedTile { get; set; }
        public bool AwaitingAttackTarget { get; set; }
        public int AttackSourceTileIndex { get; set; }
        public int[] ValidAttackTargetIndices { get; set; }
        public bool CanAttackFromSelectedTile { get; set; }
        public KingdomAttackResult LastAttackResult { get; set; }
        public bool CanHireMercenaries { get; set; }
        public int[] MercenaryTargetTileIndices { get; set; }
        public int SelectedTileProductionBlocksRemaining { get; set; }
        public GuardianCliTileProduction[] TileProduction { get; set; }
        public GuardianCliTileProduction SelectedTileProduction { get; set; }
        public int MercenaryRaidOrdinal { get; set; }
        public int MercenaryIronCost { get; set; }
        public int MercenaryProductionBlockadeCount { get; set; }
        public string LatestLog { get; set; }
        public float ActionTimeRemainingSeconds { get; set; }
        public float ActionTimeLimitSeconds { get; set; }
        public bool IsActionTimerRunning { get; set; }
        public bool IsActionTimerPaused { get; set; }
        public bool HasActionTimerFault { get; set; }
        public bool UnlimitedRounds { get; set; }
        public int MaxRounds { get; set; }
        public int Round { get; set; }
        public string Phase { get; set; }
        public int PlayerCount { get; set; }
        public int TileCount { get; set; }
        public int ActivePlayerId { get; set; }
        public int SelectedTileIndex { get; set; }
        public int ActionsRemaining { get; set; }
        public int Iron { get; set; }
        public bool IsTemporaryPersistence { get; set; }
        public string TemporarySavePath { get; set; }
    }

    [Serializable]
    public sealed class GuardianCliRecruitmentOption
    {
        public string UnitType { get; set; }
        public bool CanRecruit { get; set; }
        public string FailureReason { get; set; }
        public ResourceWallet BaseCost { get; set; }
        public ResourceWallet EffectiveCost { get; set; }
        public int InfluenceRequirement { get; set; }
    }

    [Serializable]
    public sealed class GuardianCliTileProduction
    {
        public int TileIndex { get; set; }
        public int Q { get; set; }
        public int R { get; set; }
        public string CoordinateLabel { get; set; }
        public string RegionType { get; set; }
        public string RegionName { get; set; }
        public bool IsCapital { get; set; }
        public bool HasResource { get; set; }
        public string ResourceType { get; set; }
        public string ResourceName { get; set; }
        public int CurrentProductionAmount { get; set; }
        public int ProductionOwnerId { get; set; }
        public int ProductionBlocksRemaining { get; set; }
        public bool IsProductionBlocked { get; set; }
        public string ProductionLabel { get; set; }
        public int TerritoryOwnerId { get; set; }
        public string TerritoryOwnerName { get; set; }
        public string TerritoryOwnerColor { get; set; }
        public bool HasTerritoryOwner { get; set; }
        public int RoadOwnerId { get; set; }
        public string RoadOwnerName { get; set; }
        public bool HasRoad { get; set; }
        public string StructureType { get; set; }
        public int StructureOwnerId { get; set; }
        public string StructureOwnerName { get; set; }
        public string StructureName { get; set; }
        public int UnitOwnerId { get; set; }
        public string UnitOwnerName { get; set; }
        public string UnitOwnerColor { get; set; }
        public bool HasUnitOwner { get; set; }
        public int MilitiaCount { get; set; }
        public int ArcherCount { get; set; }
        public int KnightCount { get; set; }
        public int UnitAttackPower { get; set; }
        public int UnitDefensePower { get; set; }
        public int StructureDefensePower { get; set; }
        public int TerrainDefensePower { get; set; }
        public int TotalDefensePower { get; set; }
        public int MilitiaAttackPower { get; set; }
        public int MilitiaDefensePower { get; set; }
        public int ArcherAttackPower { get; set; }
        public int ArcherDefensePower { get; set; }
        public int KnightAttackPower { get; set; }
        public int KnightDefensePower { get; set; }
        public bool IsSelected { get; set; }
        public bool IsSetupCandidate { get; set; }
        public bool CanMoveFrom { get; set; }
        public bool IsMoveDestination { get; set; }
        public bool CanAttackFrom { get; set; }
        public bool IsAttackTarget { get; set; }
        public bool IsMercenaryTarget { get; set; }
    }
}
