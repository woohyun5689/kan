using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ContinentGuardian;
using UnityEngine;
using UnityEngine.Rendering;

namespace ContinentGuardian.Editor
{
    internal static class GuardianDeepSmokeTests
    {
        private const int ExpectedDefaultMapRadius = 4;
        private const int ExpectedDefaultTileCount = 1 + 3 * ExpectedDefaultMapRadius *
                                                     (ExpectedDefaultMapRadius + 1);
        private const int ExpectedDefaultStartingCandidateCount =
            6 * ExpectedDefaultMapRadius;

        public static void RunAll(GuardianGameController controller)
        {
            Require(controller != null, "Smoke-test controller was not created.");
            VerifyRandomizedResourceMaps();
            VerifyTerrainResourceIndependenceAndRoadMovement();
            VerifyRegularHexBoardPresentation();
            VerifyMapZoom(controller);
            VerifyStartingTerritorySetup(controller);
            VerifyGlobalOptimalStartingPlacement(controller);
            VerifySetupFailureSafety(controller);
            VerifyRoundTransition(controller, 3);
            VerifyRoundTransition(controller, 4);
            VerifyAiOpeningExpansion(controller);
            VerifyInvalidActionsAndMoveLifecycle(controller);
            VerifyRecruitmentRules(controller);
            VerifyTechnologyBranchesAndCitySpecialization(controller);
            VerifyAiKnightProgressionAndActionEvents(controller);
            VerifyActionTimerAndMoveApis(controller);
            VerifyKingdomAttacksMovementAndUpkeep(controller);
            VerifySelectedKingdomAttackCommitment(controller);
            VerifyTileDetailDataContract(controller);
            VerifyPvPUnitSaveMigration(controller);
            VerifyOwnedTileProduction(controller);
            VerifyProductionGainEventContract(controller);
            VerifyRoadProductionTiming(controller);
            VerifyMercenaryRaidsAndProductionBlockade(controller);
            VerifyAiActionRecovery(controller);
            VerifyTradePartnerLimit(controller);
            VerifyRoadMilestoneCannotBeFarmed(controller);
            VerifyPrestigeVictory(controller);
            VerifyUnlimitedSandboxProgression(controller);
            VerifyUnlimitedCounterPersistence(controller);
            VerifyCapitalRemovalSaveMigration(controller);
            VerifyLegacyBalancedSeededSaveCompatibility(controller);
            VerifyInvaderSystemDisabledAndLegacyMigration(controller);
            VerifyNumericSaturation(controller);
            VerifySaveInputBoundaries(controller);
            VerifySaveSlotAndLegacyStrategicMigration(controller);
            VerifyAtomicSaveReplacement();
            VerifyRenderPipelineValidationContract();
        }

        private static void VerifyMapZoom(GuardianGameController controller)
        {
            controller.StartNewGame(3);
            var root = new GameObject("Guardian Map Zoom Smoke Probe")
                { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            try
            {
                Camera camera = root.AddComponent<Camera>();
                camera.orthographic = true;
                GuardianUI ui = root.AddComponent<GuardianUI>();
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                Type type = typeof(GuardianUI);
                type.GetField("game", flags).SetValue(ui, controller);
                type.GetField("worldCamera", flags).SetValue(ui, camera);
                Action reset = () => type.GetMethod("ResetCamera", flags).Invoke(ui, null);
                Action<float> zoom = amount => type.GetMethod("AdjustCameraZoom", flags)
                    .Invoke(ui, new object[] { amount });
                reset();
                float fullBoard = camera.orthographicSize;
                zoom(-0.7f);
                Require(controller.State.Phase == GamePhase.Setup &&
                        camera.orthographicSize < fullBoard,
                    "Zoom-in was blocked during starting-territory selection.");
                float enlarged = camera.orthographicSize;
                type.GetMethod("UpdateCameraForAspect", flags).Invoke(ui, null);
                Require(Mathf.Approximately(camera.orthographicSize, enlarged),
                    "The next frame reset the selected map zoom.");
                zoom(-100f);
                Require(Mathf.Abs(camera.orthographicSize - fullBoard * .25f) < .001f,
                    "The map did not allow four-times magnification or exceeded its limit.");
                zoom(100f);
                Require(Mathf.Abs(camera.orthographicSize - fullBoard * 1.8f) < .001f,
                    "Zoom-out exceeded the map limit.");
                reset();
                Vector2 pointer = camera.pixelRect.center + new Vector2(40f, 30f);
                Vector3 anchor = camera.ScreenToWorldPoint(pointer);
                type.GetMethod("ApplyMouseWheelZoom", flags)
                    .Invoke(ui, new object[] { 2f, pointer });
                float wheelSize = camera.orthographicSize;
                Require(wheelSize < fullBoard && wheelSize > fullBoard * .75f &&
                        Vector3.Distance(anchor, camera.ScreenToWorldPoint(pointer)) < .001f,
                    "Wheel zoom discarded accumulated input or moved the cursor anchor.");
                zoom(.7f);
                Require(camera.orthographicSize > wheelSize,
                    "Zoom-out failed after cursor-anchored zoom-in.");
                reset();
                Require(Mathf.Approximately(camera.orthographicSize, fullBoard),
                    "Full-map reset did not restore the starting zoom.");
                VerifyMapPointerEvents(ui, camera);
                reset();
                VerifyManualCameraControl(controller, ui, camera, root);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void VerifyMapPointerEvents(GuardianUI ui, Camera camera)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Type type = typeof(GuardianUI);
            var handler = type.GetMethod("HandleMapPointerEvent", flags);
            Action<EventType, Vector2, float> send = (kind, screen, wheel) =>
            {
                var input = new Event { type = kind, button = 0,
                    mousePosition = new Vector2(screen.x, Screen.height - screen.y),
                    delta = new Vector2(0f, wheel) };
                handler.Invoke(ui, new object[] { input });
            };
            Vector2 start = camera.pixelRect.center;
            Vector2 end = start + new Vector2(60f, 35f);
            Vector3 original = camera.transform.position;
            // No Mouse device state or InputAction callback is seeded here: the
            // Game-view event must supply the complete gesture on its own.
            send(EventType.MouseDown, start, 0f);
            send(EventType.MouseDrag, end, 0f);
            Require(camera.transform.position.x < original.x &&
                    camera.transform.position.y < original.y,
                "Game-view mouse events failed to pan without Input System polling.");
            send(EventType.MouseUp, end, 0f);
            Vector3 released = camera.transform.position;
            send(EventType.MouseDrag, end + Vector2.right * 40f, 0f);
            Require(camera.transform.position == released,
                "Mouse-up did not release the captured Game-view drag.");
            float originalSize = camera.orthographicSize;
            send(EventType.ScrollWheel, start, -3f);
            Require(camera.orthographicSize < originalSize,
                "Game-view wheel-up did not zoom in.");
            send(EventType.ScrollWheel, start, 3f);
            Require(Mathf.Abs(camera.orthographicSize - originalSize) < .001f,
                "Game-view wheel-down did not restore zoom.");
            send(EventType.ScrollWheel, Vector2.zero, -3f);
            Require(Mathf.Abs(camera.orthographicSize - originalSize) < .001f,
                "Scrolling outside the map changed map zoom.");
            type.GetField("showPauseMenu", flags).SetValue(ui, true);
            send(EventType.ScrollWheel, start, -3f);
            type.GetField("showPauseMenu", flags).SetValue(ui, false);
            Require(Mathf.Abs(camera.orthographicSize - originalSize) < .001f,
                "Wheel input moved the map behind a modal.");
        }

        private static void VerifyManualCameraControl(GuardianGameController controller,
            GuardianUI ui, Camera camera, GameObject root)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            Type type = typeof(GuardianUI);
            Action<Vector2, bool, bool, bool, bool> drag = (point, left, middleDown, middle, over) =>
                type.GetMethod("UpdateMapDrag", flags).Invoke(ui,
                    new object[] { point, left, middleDown, middle, over });
            Vector2 start = camera.pixelRect.center;
            Vector3 original = camera.transform.position;
            drag(start, false, false, false, true);
            drag(start + Vector2.right * 50f, false, false, false, true);
            Require(camera.transform.position == original,
                "Hovering over the map moved the camera without a drag.");
            type.GetField("leftPressPosition", flags).SetValue(ui, start);
            type.GetField("lastPointerPosition", flags).SetValue(ui, start);
            type.GetField("leftPanArmed", flags).SetValue(ui, true);
            drag(start + new Vector2(80f, 40f), true, false, false, true);
            Require(camera.transform.position.x < original.x &&
                    camera.transform.position.y < original.y &&
                    (bool)type.GetField("isLeftPanning", flags).GetValue(ui),
                "Left dragging did not move the map with the pointer or suppress tile clicks.");
            Vector3 moved = camera.transform.position;
            drag(start + new Vector2(100f, 50f), false, false, false, true);
            Require(camera.transform.position == moved, "Camera kept moving after mouse release.");
            type.GetField("leftPanArmed", flags).SetValue(ui, true);
            type.GetMethod("OnApplicationFocus", flags).Invoke(ui, new object[] { false });
            drag(start + Vector2.right * 160f, true, false, false, true);
            Require(camera.transform.position == moved, "Focus loss left a stale map drag armed.");
            drag(start, false, true, true, true);
            drag(start + Vector2.right * 30f, false, false, true, true);
            Require(camera.transform.position.x < moved.x, "Middle-button map drag regressed.");
            moved = camera.transform.position;
            drag(start + Vector2.right * 60f, false, false, true, false);
            drag(start + Vector2.right * 90f, false, false, true, true);
            Require(camera.transform.position.x < moved.x,
                "A captured drag stopped at a HUD or notification boundary.");
            drag(start + Vector2.right * 90f, false, false, false, false);
            moved = camera.transform.position;
            drag(start + Vector2.right * 120f, false, false, true, true);
            Require(camera.transform.position == moved,
                "An uncaptured held button started a new map drag.");
            drag(start, false, true, true, true);
            drag(start + new Vector2(100000f, 100000f), false, false, true, false);
            Bounds boardBounds = (Bounds)type.GetMethod("GetBoardContentBounds", flags).Invoke(ui, null);
            Vector3 clamped = camera.transform.position;
            Require(clamped.x >= boardBounds.min.x && clamped.y >= boardBounds.min.y &&
                    clamped.x <= boardBounds.max.x && clamped.y <= boardBounds.max.y,
                "An extreme drag moved the camera off the continent.");
            drag(start + new Vector2(99980f, 99980f), false, false, true, false);
            Require(camera.transform.position.x > clamped.x && camera.transform.position.y > clamped.y,
                "The map stuck at its limit when reversing the drag.");
            moved = camera.transform.position;

            var target = new GameObject("AI action target");
            target.transform.SetParent(root.transform, false);
            target.transform.position = new Vector3(20f, 20f, 0f);
            var views = (List<GuardianHexView>)type.GetField("tileViews", flags).GetValue(ui);
            views.Add(target.AddComponent<GuardianHexView>());
            var events = (List<GuardianGameController.AiActionEvent>)typeof(GuardianGameController)
                .GetField("pendingAiActionEvents", flags).GetValue(controller);
            FieldInfo reduceMotion = typeof(GuardianPlayerSettings).GetField("reduceMotion",
                BindingFlags.Static | BindingFlags.NonPublic);
            bool previousReduceMotion = GuardianPlayerSettings.ReduceMotion;
            try
            {
                foreach (bool reduce in new[] { false, true })
                {
                    reduceMotion.SetValue(null, reduce);
                    type.GetField("activeAiAction", flags).SetValue(ui, null);
                    events.Clear();
                    events.Add(new GuardianGameController.AiActionEvent
                        { PlayerId = 1, TargetTileIndex = 0, Summary = "Camera regression probe" });
                    type.GetMethod("UpdateAiActionPresentation", flags).Invoke(ui, null);
                    type.GetMethod("UpdateAiActionPresentation", flags).Invoke(ui, null);
                    Require(camera.transform.position == moved && events.Count == 0,
                        "AI presentation moved the camera or stopped consuming action notifications.");
                }
            }
            finally { reduceMotion.SetValue(null, previousReduceMotion); }
        }

        private static void VerifyRandomizedResourceMaps()
        {
            foreach (int radius in new[] { 3, 4 })
            {
                var config = new GameConfig { MapRadius = radius };
                List<TileState> first = GuardianRules.CreateRandomMap(config, 10101);
                List<TileState> repeat = GuardianRules.CreateRandomMap(config, 10101);
                List<TileState> second = GuardianRules.CreateRandomMap(config, 20202);
                int expectedCount = 1 + 3 * radius * (radius + 1);
                Require(first.Count == expectedCount &&
                        first.Select(tile => tile.Coord).Distinct().Count() == expectedCount &&
                        first.All(tile => tile.HasResource && !tile.IsCapital &&
                                          Enum.IsDefined(typeof(ResourceType), tile.Resource)),
                    "Random map geometry or capital-free resource coverage was invalid at radius " +
                    radius + ".");
                TileState center = first.Single(tile => tile.Coord == new HexCoord(0, 0));
                Require(center.Region == RegionType.Central && center.HasResource &&
                        !center.IsCapital,
                    "The center tile was not converted to a normal resource tile.");

                int[] totalCounts = Enum.GetValues(typeof(ResourceType)).Cast<ResourceType>()
                    .Select(resource => first.Count(tile => tile.Resource == resource)).ToArray();
                int[] outerCounts = Enum.GetValues(typeof(ResourceType)).Cast<ResourceType>()
                    .Select(resource => first.Count(tile => tile.Region == RegionType.Outer &&
                                                           tile.Resource == resource)).ToArray();
                int knowledgeCount = first.Count(tile =>
                    tile.Resource == ResourceType.Knowledge);
                int[] standardResourceCounts = Enum.GetValues(typeof(ResourceType))
                    .Cast<ResourceType>()
                    .Where(resource => resource != ResourceType.Knowledge)
                    .Select(resource => first.Count(tile => tile.Resource == resource))
                    .ToArray();
                bool validTotalDistribution = radius == 4
                    ? knowledgeCount == GuardianRules.RadiusFourKnowledgeTileCount &&
                      standardResourceCounts.Max() - standardResourceCounts.Min() <= 1
                    : totalCounts.Max() - totalCounts.Min() <= 1;
                Require(validTotalDistribution && outerCounts.Max() - outerCounts.Min() <= 1,
                    "Random resources did not preserve the reduced-knowledge full-map " +
                    "distribution and balanced outer ring.");
                Require(MapResourceSignature(first) == MapResourceSignature(repeat) &&
                        MapResourceSignature(first) != MapResourceSignature(second),
                    "Map seeds did not reproduce one layout and vary another layout.");
                Require(string.Join("|", first.Select(tile => tile.Coord + ":" + tile.Region)) ==
                        string.Join("|", second.Select(tile => tile.Coord + ":" + tile.Region)),
                    "Resource randomization changed fixed hex geometry or region types.");

                if (radius == 4)
                {
                    List<TileState> legacy = GuardianRules.CreateLegacyBalancedRandomMap(
                        config, 10101);
                    int legacyKnowledgeCount = legacy.Count(tile =>
                        tile.Resource == ResourceType.Knowledge);
                    Require(legacyKnowledgeCount >= 12 && legacyKnowledgeCount <= 13 &&
                            MapResourceSignature(legacy) != MapResourceSignature(first),
                        "The legacy balanced resource generator no longer preserves old saves.");
                }
            }
        }

        private static void VerifyTerrainResourceIndependenceAndRoadMovement()
        {
            var config = new GameConfig { MapRadius = ExpectedDefaultMapRadius };
            GuardianRules.NormalizeStrategicConfig(config);
            List<TileState> combined = new[] { 10101, 20202, 30303 }
                .SelectMany(seed => GuardianRules.CreateRandomMap(config, seed))
                .ToList();
            TerrainType[] terrainTypes = Enum.GetValues(typeof(TerrainType))
                .Cast<TerrainType>().ToArray();
            ResourceType[] resourceTypes = Enum.GetValues(typeof(ResourceType))
                .Cast<ResourceType>().ToArray();
            Require(terrainTypes.All(terrain => combined.Any(tile =>
                        tile.HasExplicitTerrain && tile.Terrain == terrain)) &&
                    resourceTypes.All(resource => combined
                        .Where(tile => tile.Resource == resource)
                        .Select(tile => tile.Terrain).Distinct().Count() >= 3) &&
                    terrainTypes.All(terrain => combined
                        .Where(tile => tile.Terrain == terrain)
                        .Select(tile => tile.Resource).Distinct().Count() >= 3),
                "The five physical terrains were not generated independently from resources.");

            var expectedMovement = new Dictionary<TerrainType, int>
            {
                { TerrainType.Plains, 2 },
                { TerrainType.Forest, 3 },
                { TerrainType.Hills, 4 },
                { TerrainType.Marsh, 4 },
                { TerrainType.Coast, 2 },
            };
            var expectedDefense = new Dictionary<TerrainType, int>
            {
                { TerrainType.Plains, 0 },
                { TerrainType.Forest, 1 },
                { TerrainType.Hills, 2 },
                { TerrainType.Marsh, 1 },
                { TerrainType.Coast, 0 },
            };
            foreach (TerrainType terrain in terrainTypes)
            {
                var probe = new TileState(new HexCoord(0, 0), RegionType.Outer)
                {
                    HasResource = true,
                    Resource = ResourceType.Wood,
                    Terrain = terrain,
                    HasExplicitTerrain = true,
                };
                int movementBeforeResourceChange = GuardianRules.GetTerrainMovementCost(
                    probe, config);
                int defenseBeforeResourceChange = GuardianRules.GetTerrainDefenseBonus(
                    probe, config);
                probe.Resource = ResourceType.Knowledge;
                Require(movementBeforeResourceChange == expectedMovement[terrain] &&
                        defenseBeforeResourceChange == expectedDefense[terrain] &&
                        GuardianRules.GetTerrainMovementCost(probe, config) ==
                            movementBeforeResourceChange &&
                        GuardianRules.GetTerrainDefenseBonus(probe, config) ==
                            defenseBeforeResourceChange,
                    "Terrain movement/defense changed with the resource on " + terrain + ".");
            }

            var players = new List<PlayerState>
            {
                new PlayerState(0, "road tester", KingdomTrait.Commerce),
                new PlayerState(1, "opponent", KingdomTrait.Mining),
                new PlayerState(2, "opponent 2", KingdomTrait.Agriculture),
            };
            GameState state = GuardianRules.CreateInitialState(players, config, 818181);
            state.Phase = GamePhase.Action;
            int sourceIndex = FindTileIndex(state, new HexCoord(0, 0));
            int middleIndex = FindTileIndex(state, new HexCoord(1, 0));
            int targetIndex = FindTileIndex(state, new HexCoord(2, 0));
            Require(sourceIndex >= 0 && middleIndex >= 0 && targetIndex >= 0,
                "Continuous-road movement fixture coordinates were missing.");
            foreach (int index in new[] { sourceIndex, middleIndex, targetIndex })
            {
                TileState tile = state.Tiles[index];
                tile.RoadOwnerId = 0;
                tile.Structure = StructureType.None;
                tile.StructureOwnerId = -1;
                tile.Terrain = TerrainType.Hills;
                tile.HasExplicitTerrain = true;
            }
            state.FindPlayer(0).Units = new List<UnitStack>
            {
                new UnitStack(0, state.Tiles[sourceIndex].Coord, UnitType.Militia, 1),
            };
            Require(GuardianRules.HasContinuousFriendlyRoadPath(state, 0, sourceIndex,
                        targetIndex, 2) &&
                    GuardianRules.GetMinimumMovementPointCost(state, 0, sourceIndex,
                        targetIndex) == 2 &&
                    GuardianRules.CanMoveStackTo(state, 0, UnitType.Militia, sourceIndex,
                        targetIndex),
                "A continuous two-step friendly road did not extend Militia movement at road cost.");
            state.Tiles[middleIndex].RoadOwnerId = -1;
            Require(!GuardianRules.HasContinuousFriendlyRoadPath(state, 0, sourceIndex,
                        targetIndex, 2) &&
                    !GuardianRules.CanMoveStackTo(state, 0, UnitType.Militia, sourceIndex,
                        targetIndex),
                "A broken road segment still granted extended movement.");
        }

        private static void VerifyRegularHexBoardPresentation()
        {
            const float hexSize = 0.76f;
            var config = new GameConfig { MapRadius = ExpectedDefaultMapRadius };
            List<TileState> tiles = GuardianRules.CreateRandomMap(config, 10101);
            int[] rowCounts = tiles
                .GroupBy(tile => tile.Coord.R)
                .OrderBy(group => group.Key)
                .Select(group => group.Count())
                .ToArray();
            Require(rowCounts.SequenceEqual(new[] { 5, 6, 7, 8, 9, 8, 7, 6, 5 }),
                "The radius-four board rows were not 5-6-7-8-9-8-7-6-5.");

            MethodInfo hexToWorld = typeof(GuardianGameController).GetMethod(
                "HexToWorld",
                BindingFlags.NonPublic | BindingFlags.Static);
            Require(hexToWorld != null, "The pointy-top axial-to-world mapper was not found.");
            var positions = tiles.ToDictionary(
                tile => tile.Coord,
                tile => (Vector2)hexToWorld.Invoke(null, new object[] { tile.Coord }));
            var neighborDistances = new List<float>();
            foreach (TileState tile in tiles)
            {
                foreach (HexCoord neighbor in GuardianRules.GetNeighbors(tile.Coord))
                {
                    if (!positions.TryGetValue(neighbor, out Vector2 neighborPosition) ||
                        tile.Coord.CompareTo(neighbor) >= 0)
                    {
                        continue;
                    }
                    neighborDistances.Add(Vector2.Distance(positions[tile.Coord], neighborPosition));
                }
            }

            float expectedNeighborDistance = Mathf.Sqrt(3f) * hexSize;
            Require(neighborDistances.Count == 156 && neighborDistances.All(distance =>
                        Mathf.Abs(distance - expectedNeighborDistance) <= 0.0001f),
                "The 61-tile board did not preserve equal pointy-top neighbor spacing.");

            Require(GuardianArtCatalog.HasRequiredArt(out string missingArt),
                "Required board art was missing from Resources: " + missingArt);

            var probe = new GameObject("Guardian Regular Hex Smoke Probe")
            {
                hideFlags = HideFlags.HideAndDontSave,
            };
            try
            {
                GuardianHexView view = probe.AddComponent<GuardianHexView>();
                view.Initialize(
                    0,
                    Vector2.zero,
                    hexSize,
                    GuardianTheme.RegionPlains,
                    "식량",
                    null,
                    GuardianHexOrientation.PointyTop);
                PolygonCollider2D collider = probe.GetComponent<PolygonCollider2D>();
                Require(collider != null && collider.pathCount == 1,
                    "The rendered hex did not create one matching polygon collider.");
                Vector2[] points = collider.GetPath(0);
                Require(points.Length == 6 && view.Orientation == GuardianHexOrientation.PointyTop,
                    "The rendered tile was not a six-point pointy-top hex.");
                for (int index = 0; index < points.Length; index++)
                {
                    float radius = points[index].magnitude;
                    float side = Vector2.Distance(points[index], points[(index + 1) % points.Length]);
                    Require(Mathf.Abs(radius - hexSize) <= 0.0001f &&
                            Mathf.Abs(side - hexSize) <= 0.0001f,
                        "The rendered tile did not have six equal radii and sides.");
                }

                view.SetTerrainTexture(GuardianArtCatalog.GetTileTexture(ResourceType.Food));
                view.SetWorldTextVisible(false);
                view.SetState(
                    2,
                    3,
                    2,
                    GuardianTheme.Teal,
                    true,
                    GuardianTheme.Teal,
                    true,
                    0,
                    1,
                    1,
                    1);
                view.SetInfrastructure(true, StructureType.Settlement, 1);
                view.SetUnitCompositionSprites(
                    GuardianArtCatalog.GetUnitSprite(UnitType.Militia),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Archer),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Knight));
                Require(view.HasTerrainTexture && view.HasUnitSprite,
                    "The regular hex did not accept the terrain and chess-piece artwork.");
                string[] unitPieceNames =
                {
                    "__GuardianHex_Militia Unit Piece",
                    "__GuardianHex_Archer Unit Piece",
                    "__GuardianHex_Knight Unit Piece",
                };
                Require(unitPieceNames.All(pieceName =>
                            probe.transform.Find(pieceName)?.GetComponent<SpriteRenderer>()?.enabled == true),
                    "A mixed army did not render one board marker for every occupied unit type.");
                TextMesh[] activeTileText = probe.GetComponentsInChildren<TextMesh>(true)
                    .Where(text => text.gameObject.activeInHierarchy &&
                                   !string.IsNullOrEmpty(text.text))
                    .ToArray();
                Require(activeTileText.Length == 3 && activeTileText.All(text =>
                            text.gameObject.name.Contains("Unit Count Text") && text.text == "1"),
                    "Icon-only mixed armies did not show exactly one count chip per unit type.");
                Transform structureIcon = probe.transform.Find("__GuardianHex_Scene Building");
                Transform roadSegment = probe.transform.Find("__GuardianHex_Road Front 0");
                Transform blockadeSlash = probe.transform.Find("__GuardianHex_Blockade Slash A");
                Require(structureIcon != null &&
                        structureIcon.GetComponent<SpriteRenderer>()?.enabled == true &&
                        structureIcon.GetComponent<SpriteRenderer>()?.sprite ==
                            GuardianSceneArt.Piece("building_atlas", 0) &&
                        roadSegment != null && roadSegment.GetComponent<LineRenderer>()?.enabled == true &&
                        blockadeSlash != null && blockadeSlash.GetComponent<LineRenderer>()?.enabled == true,
                    "Civ-style road, building, or blockade icon presentation was missing.");

                view.SetUnitSprite(GuardianArtCatalog.GetUnitSprite(UnitType.Knight));
                view.SetState(0, 2, 0);
                Transform legacyUnitPiece = probe.transform.Find("__GuardianHex_Unit Piece");
                Require(legacyUnitPiece?.GetComponent<SpriteRenderer>()?.enabled == true &&
                        unitPieceNames.All(pieceName =>
                            probe.transform.Find(pieceName)?.GetComponent<SpriteRenderer>()?.enabled == false),
                    "The legacy single-piece army presentation did not remain backward compatible.");

                view.SetUnitCompositionSprites(
                    GuardianArtCatalog.GetUnitSprite(UnitType.Militia),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Archer),
                    GuardianArtCatalog.GetUnitSprite(UnitType.Knight));
                view.SetState(
                    0,
                    2,
                    0,
                    GuardianTheme.Teal,
                    true,
                    GuardianTheme.Teal,
                    true,
                    0,
                    1,
                    1,
                    0);
                Require(unitPieceNames.Take(2).All(pieceName =>
                            probe.transform.Find(pieceName)?.GetComponent<SpriteRenderer>()?.enabled == true) &&
                        probe.transform.Find(unitPieceNames[2])?.GetComponent<SpriteRenderer>()?.enabled == false,
                    "Switching from legacy art back to a mixed army left stale unit markers.");

                view.SetState(
                    0,
                    0,
                    0,
                    GuardianTheme.Teal,
                    true,
                    GuardianTheme.Teal,
                    false,
                    -1,
                    0,
                    0,
                    0);
                Require(unitPieceNames.All(pieceName =>
                            probe.transform.Find(pieceName)?.GetComponent<SpriteRenderer>()?.enabled == false) &&
                        legacyUnitPiece.GetComponent<SpriteRenderer>()?.enabled == false,
                    "Removing an army left a stale board unit marker enabled.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        private static void VerifyCapitalRemovalSaveMigration(
            GuardianGameController controller)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianCapitalRemoval-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "capital-v7-save.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            bool originalTemporaryPersistence =
                GetPrivateField<bool>(controller, "allowTemporaryTestPersistence");
            try
            {
                Directory.CreateDirectory(testDirectory);
                controller.StartNewGame(3);
                GameState legacyState = controller.State;
                // Version 7 shipped with the radius-three capital map. Keep this fixture at
                // its historical size even though new games now default to radius four.
                legacyState.Config.MapRadius = 3;
                legacyState.MapSeed = 0;
                legacyState.MapGenerationVersion = 0;
                legacyState.Tiles = GuardianRules.CreateLegacyCapitalMap(legacyState.Config);
                Require(legacyState.Tiles.Count(tile => tile.IsCapital) == 1 &&
                        legacyState.Tiles.Count(tile => tile.HasResource) == 36,
                    "The v7 capital-map migration fixture was not constructed.");

                string envelopeJson = "{\"SaveVersion\":7,\"State\":" +
                                      JsonUtility.ToJson(legacyState) +
                                      ",\"SelectedTileIndex\":-1,\"NextInvaderId\":1," +
                                      "\"LastPlayerCount\":3,\"Logs\":[\"keep-v7-map-log\"]," +
                                      "\"TradedPartnerIdsThisTradePhase\":[]," +
                                      "\"HighestRoadCounts\":[]}";
                File.WriteAllText(testSavePath, envelopeJson);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.ReturnToMenu();
                controller.ResumeGame();

                string expectedMap = MapResourceSignature(
                    GuardianRules.CreateLegacyCompatibleMap(controller.State.Config));
                string migratedMap = MapResourceSignature(controller.State.Tiles);
                SaveVersionProbe upgraded = JsonUtility.FromJson<SaveVersionProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame && upgraded?.SaveVersion == 8 &&
                        controller.State.MapSeed == 0 &&
                        controller.State.MapGenerationVersion ==
                        GuardianRules.LegacyBalancedMapGenerationVersion &&
                        controller.State.Tiles.All(tile => !tile.IsCapital && tile.HasResource) &&
                        migratedMap == expectedMap &&
                        controller.State.Tiles.Single(tile =>
                            tile.Coord == new HexCoord(0, 0)).HasResource,
                    "The v7 capital map was not migrated to a stable capital-free v8 map.");

                controller.ReturnToMenu();
                controller.ResumeGame();
                Require(controller.HasGame && controller.State.MapSeed == 0 &&
                        MapResourceSignature(controller.State.Tiles) == migratedMap &&
                        controller.Logs.Count(log => log == "keep-v7-map-log") == 1,
                    "A second resume rerolled or repeated the migrated capital-free map.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence",
                    originalTemporaryPersistence);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyLegacyBalancedSeededSaveCompatibility(
            GuardianGameController controller)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianMapGeneration-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "balanced-v8-save.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            bool originalTemporaryPersistence =
                GetPrivateField<bool>(controller, "allowTemporaryTestPersistence");
            try
            {
                Directory.CreateDirectory(testDirectory);
                controller.StartNewGame(3);
                GameState legacyState = controller.State;
                legacyState.MapSeed = 24680;
                legacyState.MapGenerationVersion = 0;
                legacyState.Tiles = GuardianRules.CreateLegacyBalancedRandomMap(
                    legacyState.Config, legacyState.MapSeed);
                string expectedSignature = MapResourceSignature(legacyState.Tiles);

                string envelopeJson = "{\"SaveVersion\":8,\"State\":" +
                                      JsonUtility.ToJson(legacyState) +
                                      ",\"SelectedTileIndex\":-1,\"NextInvaderId\":1," +
                                      "\"LastPlayerCount\":3,\"Logs\":[]," +
                                      "\"TradedPartnerIdsThisTradePhase\":[]," +
                                      "\"HighestRoadCounts\":[]}";
                File.WriteAllText(testSavePath, envelopeJson);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.ReturnToMenu();
                controller.ResumeGame();

                SaveBoundaryProbe upgraded = JsonUtility.FromJson<SaveBoundaryProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame &&
                        controller.State.MapGenerationVersion ==
                        GuardianRules.LegacyBalancedMapGenerationVersion &&
                        MapResourceSignature(controller.State.Tiles) == expectedSignature &&
                        upgraded?.State?.MapGenerationVersion ==
                        GuardianRules.LegacyBalancedMapGenerationVersion,
                    "A seeded v8 save did not retain its original balanced resource map.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence",
                    originalTemporaryPersistence);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyStartingTerritorySetup(GuardianGameController controller)
        {
            for (int playerCount = 3; playerCount <= 4; playerCount++)
            {
                controller.StartNewGame(playerCount);
                GameState state = controller.State;
                int[] candidates = controller.GetStartingTerritoryCandidateIndices();
                Require(state.Phase == GamePhase.Setup && !controller.CanAdvancePhase &&
                        state.Players.Count == playerCount &&
                        state.Config.MapRadius == ExpectedDefaultMapRadius &&
                        state.Tiles.Count == ExpectedDefaultTileCount,
                    playerCount + "-player game did not remain blocked in Setup.");
                Require(candidates.Length == ExpectedDefaultStartingCandidateCount &&
                        candidates.All(index =>
                            controller.IsStartingTerritoryCandidate(index) &&
                            state.Tiles[index].Region == RegionType.Outer &&
                            GuardianRules.Distance(new HexCoord(0, 0),
                                state.Tiles[index].Coord) == state.Config.MapRadius),
                    playerCount + "-player Setup did not expose all outer-ring candidates.");
                Require(state.Tiles.Select((tile, index) => index)
                            .Count(index => controller.GetTileVisual(index).IsPathHint &&
                                            controller.GetTileVisual(index).IsSetupCandidate) ==
                        ExpectedDefaultStartingCandidateCount &&
                        candidates.All(index =>
                        {
                            TileVisualData visual = controller.GetTileVisual(index);
                            TileState tile = state.Tiles[index];
                            return visual.CoordQ == tile.Coord.Q &&
                                   visual.CoordR == tile.Coord.R &&
                                   visual.CoordinateLabel == tile.Coord.ToString() &&
                                   visual.RegionType == RegionType.Outer &&
                                   visual.RegionName == "외곽 지역" &&
                                   !visual.CanMoveFrom && !visual.CanAttackFrom;
                        }),
                    "Setup candidate path hints did not match the valid candidate set.");
                Require(state.Tiles.All(tile => tile.RoadOwnerId < 0 &&
                                                tile.Structure == StructureType.None &&
                                                tile.StructureOwnerId < 0) &&
                        state.Players.All(player => player.Units.Count == 0 &&
                                                    player.ActionsRemaining == 0),
                    "StartNewGame placed a fixed territory, unit, or Setup action prematurely.");

                int humanChoice = candidates[playerCount];
                controller.SelectTile(humanChoice);
                if (playerCount == 3)
                {
                    VerifySetupResume(controller, humanChoice);
                    state = controller.State;
                    candidates = controller.GetStartingTerritoryCandidateIndices();
                }

                string lastMessage = string.Empty;
                Action<string> handler = message => lastMessage = message ?? string.Empty;
                controller.MessageRaised += handler;
                try
                {
                    int centerIndex = state.Tiles.FindIndex(tile =>
                        tile.Coord == new HexCoord(0, 0));
                    controller.SelectTile(centerIndex);
                    controller.ConfirmStartingTerritory();
                    Require(state.Phase == GamePhase.Setup &&
                            state.Tiles.All(tile => tile.RoadOwnerId < 0) &&
                            !string.IsNullOrEmpty(lastMessage),
                        "The non-outer center resource tile was accepted as a starting territory.");

                    lastMessage = string.Empty;
                    int developedIndex = state.Tiles.FindIndex(tile => tile.Region == RegionType.Developed);
                    controller.SelectTile(developedIndex);
                    controller.ConfirmStartingTerritory();
                    Require(state.Phase == GamePhase.Setup &&
                            state.Tiles.All(tile => tile.RoadOwnerId < 0) &&
                            !string.IsNullOrEmpty(lastMessage),
                        "A non-outer developed tile was accepted as a starting territory.");

                    lastMessage = string.Empty;
                    controller.NextPhase();
                    Require(state.Phase == GamePhase.Setup && !controller.CanAdvancePhase &&
                            !string.IsNullOrEmpty(lastMessage),
                        "NextPhase bypassed starting-territory confirmation.");
                }
                finally
                {
                    controller.MessageRaised -= handler;
                }

                int[] expectedStarts = CalculateExpectedStartingTiles(state, humanChoice);
                controller.SelectTile(humanChoice);
                controller.ConfirmStartingTerritory();
                Require(state.Phase == GamePhase.Production && controller.CanAdvancePhase &&
                        controller.SelectedTileIndex == humanChoice,
                    "Valid human territory did not complete Setup and enter Production.");

                int[] actualStarts = new int[playerCount];
                foreach (PlayerState player in state.Players)
                {
                    int startIndex = state.Tiles.FindIndex(tile =>
                        tile.Structure == StructureType.Settlement &&
                        tile.StructureOwnerId == player.PlayerId &&
                        tile.RoadOwnerId == player.PlayerId);
                    actualStarts[player.PlayerId] = startIndex;
                    Require(startIndex == expectedStarts[player.PlayerId],
                        "AI starting territory did not maximize deterministic minimum spacing.");
                    Require(state.Tiles.Count(tile => tile.RoadOwnerId == player.PlayerId) == 1 &&
                            state.Tiles.Count(tile => tile.StructureOwnerId == player.PlayerId &&
                                                      tile.Structure == StructureType.Settlement) == 1 &&
                            player.Units.Count == 1 && player.GetUnitCount(UnitType.Militia) == 1 &&
                            player.Units[0].Coord == state.Tiles[startIndex].Coord,
                        "A player did not receive exactly one road, settlement, and militia stack.");
                }
                Require(actualStarts.Distinct().Count() == playerCount &&
                        actualStarts.All(index => GuardianRules.Distance(new HexCoord(0, 0),
                            state.Tiles[index].Coord) == state.Config.MapRadius &&
                            state.Tiles[index].Region == RegionType.Outer),
                    "Starting territories were duplicated or placed outside the outer ring.");
                Require(actualStarts[0] == humanChoice,
                    "The confirmed human starting territory was not honored.");

                ProductionResult nextRoundPreview = GuardianRules.PreviewProduction(state);
                foreach (PlayerState player in state.Players)
                {
                    var expectedResources = new ResourceWallet(5, 6, 5, 4, 3);
                    foreach (ProductionGrant grant in nextRoundPreview.Grants
                                 .Where(grant => grant.PlayerId == player.PlayerId))
                    {
                        expectedResources.Add(grant.Resource, grant.Amount);
                    }
                    Require(player.Resources.Equals(expectedResources),
                        "Round-one production did not run exactly once after Setup.");
                }
                Require(controller.Logs.Count(log => log.Contains("영지 생산")) == 1,
                    "Setup completion did not create exactly one production log.");
                Dictionary<int, int> highestRoadCounts = GetPrivateField<Dictionary<int, int>>(
                    controller, "highestRoadCountByPlayer");
                Require(state.Players.All(player => highestRoadCounts[player.PlayerId] == 1),
                    "Road milestone baselines were not updated after starting placement.");

                ResourceWallet[] beforeDuplicateConfirm = state.Players
                    .Select(player => player.Resources.Copy()).ToArray();
                controller.ConfirmStartingTerritory();
                Require(state.Players.Select((player, index) =>
                            player.Resources.Equals(beforeDuplicateConfirm[index])).All(equal => equal) &&
                        controller.Logs.Count(log => log.Contains("영지 생산")) == 1,
                    "Repeated confirmation produced resources more than once.");

                string firstPlacement = StartingPlacementSignature(state);
                string firstMap = MapResourceSignature(state.Tiles);
                int firstMapSeed = state.MapSeed;
                controller.StartNewGame(playerCount);
                controller.SelectTile(humanChoice);
                controller.ConfirmStartingTerritory();
                Require(StartingPlacementSignature(controller.State) == firstPlacement &&
                        controller.State.MapSeed != firstMapSeed &&
                        MapResourceSignature(controller.State.Tiles) != firstMap,
                    "AI placement changed or a new game reused the previous resource map.");
            }
        }

        private static void VerifyGlobalOptimalStartingPlacement(
            GuardianGameController controller)
        {
            for (int playerCount = 3; playerCount <= 4; playerCount++)
            {
                controller.StartNewGame(playerCount);
                int[] humanChoices = controller.GetStartingTerritoryCandidateIndices();
                Require(humanChoices.Length == ExpectedDefaultStartingCandidateCount,
                    "Global-placement fixture did not expose all human choices.");

                foreach (int humanChoice in humanChoices)
                {
                    controller.StartNewGame(playerCount);
                    GameState state = controller.State;
                    int[] expected = CalculateExpectedStartingTiles(state, humanChoice);
                    controller.SelectTile(humanChoice);
                    controller.ConfirmStartingTerritory();

                    int[] actual = new int[playerCount];
                    foreach (PlayerState player in state.Players)
                    {
                        actual[player.PlayerId] = state.Tiles.FindIndex(tile =>
                            tile.Structure == StructureType.Settlement &&
                            tile.StructureOwnerId == player.PlayerId &&
                            tile.RoadOwnerId == player.PlayerId);
                    }
                    Require(actual.SequenceEqual(expected),
                        playerCount + "-player global start optimum changed for human tile " +
                        humanChoice + ".");
                }
            }
        }

        private static void VerifySetupResume(GuardianGameController controller, int selectedTileIndex)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianSetupResume-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "setup-save.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            ResourceWallet[] resourcesBefore = controller.State.Players
                .Select(player => player.Resources.Copy()).ToArray();
            int mapSeedBefore = controller.State.MapSeed;
            string mapBefore = MapResourceSignature(controller.State.Tiles);
            try
            {
                Directory.CreateDirectory(testDirectory);
                string stateJson = JsonUtility.ToJson(controller.State);
                string envelopeJson = "{\"State\":" + stateJson +
                                      ",\"SelectedTileIndex\":" + selectedTileIndex +
                                      ",\"NextInvaderId\":1,\"LastPlayerCount\":3," +
                                      "\"Logs\":[],\"TradedPartnerIdsThisTradePhase\":[]," +
                                      "\"HighestRoadCounts\":[]}";
                File.WriteAllText(testSavePath, envelopeJson);
                SetPrivateField(controller, "savePath", testSavePath);
                controller.ReturnToMenu();
                controller.ResumeGame();

                Require(controller.HasGame && controller.State.Phase == GamePhase.Setup &&
                        controller.SelectedTileIndex == selectedTileIndex &&
                        !controller.CanAdvancePhase && controller.State.MapSeed == mapSeedBefore &&
                        MapResourceSignature(controller.State.Tiles) == mapBefore,
                    "Setup save did not resume with its selected candidate and blocked phase state.");
                Require(controller.State.Tiles.All(tile => tile.RoadOwnerId < 0 &&
                                                           tile.StructureOwnerId < 0) &&
                        controller.State.Players.All(player => player.Units.Count == 0),
                    "Setup resume placed territories before confirmation.");
                Require(controller.State.Players.Select((player, index) =>
                            player.Resources.Equals(resourcesBefore[index])).All(equal => equal) &&
                        controller.Logs.All(log => !log.Contains("영지 생산")),
                    "Setup resume triggered round-one production early.");
            }
            finally
            {
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifySetupFailureSafety(GuardianGameController controller)
        {
            controller.StartNewGame(4);
            GameState state = controller.State;
            int[] candidates = controller.GetStartingTerritoryCandidateIndices();
            Require(candidates.Length == ExpectedDefaultStartingCandidateCount,
                "Candidate-exhaustion fixture did not expose the full outer ring.");
            foreach (int candidateIndex in candidates.Skip(3))
            {
                state.Tiles[candidateIndex].HasResource = false;
            }

            string exhaustionMessage = string.Empty;
            Action<string> exhaustionHandler = message => exhaustionMessage = message ?? string.Empty;
            controller.MessageRaised += exhaustionHandler;
            try
            {
                controller.SelectTile(candidates[0]);
                controller.ConfirmStartingTerritory();
            }
            finally
            {
                controller.MessageRaised -= exhaustionHandler;
            }
            Require(state.Phase == GamePhase.Setup && !string.IsNullOrEmpty(exhaustionMessage) &&
                    state.Tiles.All(tile => tile.RoadOwnerId < 0 &&
                                            tile.Structure == StructureType.None &&
                                            tile.StructureOwnerId < 0) &&
                    state.Players.All(player => player.Units.Count == 0),
                "Candidate exhaustion partially applied starting territories instead of failing atomically.");

            controller.StartNewGame(3);
            state = controller.State;
            candidates = controller.GetStartingTerritoryCandidateIndices();
            TileState collisionTile = state.Tiles[candidates[0]];
            PlayerState aiPlayer = state.FindPlayer(1);
            aiPlayer.Units.Add(new UnitStack(aiPlayer.PlayerId, collisionTile.Coord,
                UnitType.Militia, 1));
            Require(!controller.IsStartingTerritoryCandidate(candidates[0]) &&
                    controller.GetStartingTerritoryCandidateIndices().Length ==
                    ExpectedDefaultStartingCandidateCount - 1,
                "A tile containing a player unit remained a valid starting candidate.");

            string partialMessage = string.Empty;
            Action<string> partialHandler = message => partialMessage = message ?? string.Empty;
            controller.MessageRaised += partialHandler;
            try
            {
                controller.SelectTile(candidates[1]);
                controller.ConfirmStartingTerritory();
            }
            finally
            {
                controller.MessageRaised -= partialHandler;
            }
            Require(state.Phase == GamePhase.Setup && !string.IsNullOrEmpty(partialMessage) &&
                    aiPlayer.Units.Count == 1 && aiPlayer.Units[0].Coord == collisionTile.Coord &&
                    state.Tiles.All(tile => tile.RoadOwnerId < 0),
                "ConfirmStartingTerritory overwrote or accepted a partially populated Setup state.");
            RequireNormalizeRejectsPartialSetup(controller,
                "A Setup save containing a pre-existing unit was not rejected.");

            controller.StartNewGame(3);
            state = controller.State;
            candidates = controller.GetStartingTerritoryCandidateIndices();
            state.Tiles[candidates[0]].RoadOwnerId = 1;
            RequireNormalizeRejectsPartialSetup(controller,
                "A Setup save containing partial territory ownership was not rejected.");
        }

        private static void RequireNormalizeRejectsPartialSetup(GuardianGameController controller,
            string message)
        {
            bool rejected = false;
            try
            {
                InvokePrivate<object>(controller, "NormalizeLoadedState");
            }
            catch (TargetInvocationException exception)
            {
                rejected = exception.InnerException is InvalidDataException;
            }
            Require(rejected, message);
        }

        private static int[] CalculateExpectedStartingTiles(GameState state, int humanTileIndex)
        {
            int[] result = Enumerable.Repeat(-1, state.Players.Max(player => player.PlayerId) + 1)
                .ToArray();
            result[0] = humanTileIndex;
            int[] available = state.Tiles
                .Select((tile, index) => new { Tile = tile, Index = index })
                .Where(item => item.Tile.HasResource && !item.Tile.IsCapital &&
                               item.Tile.Region == RegionType.Outer &&
                               GuardianRules.Distance(new HexCoord(0, 0), item.Tile.Coord) ==
                                state.Config.MapRadius && item.Tile.RoadOwnerId < 0 &&
                               item.Tile.Structure == StructureType.None &&
                               item.Tile.StructureOwnerId < 0 && item.Index != humanTileIndex)
                .OrderBy(item => item.Tile.Coord)
                .Select(item => item.Index)
                .ToArray();
            PlayerState[] aiPlayers = state.Players.Where(player => player.PlayerId != 0)
                .OrderBy(player => player.PlayerId)
                .ToArray();
            var combinations = new List<int[]>();
            BuildStartingCombinations(available, 0, 0, new int[aiPlayers.Length], combinations);

            int[] best = null;
            int bestMinimum = -1;
            int bestTotal = -1;
            foreach (int[] combination in combinations)
            {
                var coords = new List<HexCoord> { state.Tiles[humanTileIndex].Coord };
                coords.AddRange(combination.Select(index => state.Tiles[index].Coord));
                int minimum = int.MaxValue;
                int total = 0;
                for (int left = 0; left < coords.Count; left++)
                {
                    for (int right = left + 1; right < coords.Count; right++)
                    {
                        int distance = GuardianRules.Distance(coords[left], coords[right]);
                        minimum = Math.Min(minimum, distance);
                        total += distance;
                    }
                }

                bool lexicographicallyEarlier = best != null &&
                    CompareStartingCombinationCoords(state, combination, best) < 0;
                if (best == null || minimum > bestMinimum ||
                    (minimum == bestMinimum && total > bestTotal) ||
                    (minimum == bestMinimum && total == bestTotal && lexicographicallyEarlier))
                {
                    best = combination;
                    bestMinimum = minimum;
                    bestTotal = total;
                }
            }

            Require(best != null && best.Length == aiPlayers.Length,
                "No global starting-territory combination was available.");
            for (int i = 0; i < aiPlayers.Length; i++)
            {
                result[aiPlayers[i].PlayerId] = best[i];
            }
            return result;
        }

        private static void BuildStartingCombinations(int[] candidates, int start, int depth,
            int[] current, List<int[]> output)
        {
            if (depth == current.Length)
            {
                output.Add((int[])current.Clone());
                return;
            }

            int remaining = current.Length - depth;
            for (int i = start; i <= candidates.Length - remaining; i++)
            {
                current[depth] = candidates[i];
                BuildStartingCombinations(candidates, i + 1, depth + 1, current, output);
            }
        }

        private static int CompareStartingCombinationCoords(GameState state, int[] left, int[] right)
        {
            for (int i = 0; i < left.Length; i++)
            {
                int comparison = state.Tiles[left[i]].Coord.CompareTo(state.Tiles[right[i]].Coord);
                if (comparison != 0) return comparison;
            }
            return 0;
        }

        private static string StartingPlacementSignature(GameState state)
        {
            return string.Join("|", state.Players.OrderBy(player => player.PlayerId).Select(player =>
            {
                TileState tile = state.Tiles.Single(candidate =>
                    candidate.StructureOwnerId == player.PlayerId &&
                    candidate.Structure == StructureType.Settlement);
                return player.PlayerId + ":" + tile.Coord.Q + "," + tile.Coord.R;
            }));
        }

        private static string MapResourceSignature(IEnumerable<TileState> tiles)
        {
            return string.Join("|", tiles.OrderBy(tile => tile.Coord)
                .Select(tile => tile.Coord.Q + "," + tile.Coord.R + ":" + tile.Resource));
        }

        private static void StartAndConfirmGame(GuardianGameController controller, int playerCount)
        {
            controller.StartNewGame(playerCount);
            int[] candidates = controller.GetStartingTerritoryCandidateIndices();
            Require(candidates.Length == ExpectedDefaultStartingCandidateCount,
                "Starting candidates were unavailable.");
            controller.SelectTile(candidates[0]);
            controller.ConfirmStartingTerritory();
            Require(controller.State.Phase == GamePhase.Production,
                "Starting-territory helper did not enter Production.");
        }

        private static void RestartAndConfirmGame(GuardianGameController controller)
        {
            controller.RestartGame();
            int[] candidates = controller.GetStartingTerritoryCandidateIndices();
            Require(candidates.Length == ExpectedDefaultStartingCandidateCount,
                "Restart did not return to territory Setup.");
            controller.SelectTile(candidates[0]);
            controller.ConfirmStartingTerritory();
            Require(controller.State.Phase == GamePhase.Production,
                "Restart territory confirmation did not enter Production.");
        }

        private static void VerifyRoundTransition(GuardianGameController controller, int playerCount)
        {
            StartAndConfirmGame(controller, playerCount);
            GameState state = controller.State;
            Require(controller.HasGame, playerCount + "-player game did not start.");
            Require(state.Players.Count == playerCount, playerCount + "-player roster is incorrect.");
            Require(state.Tiles.Count == ExpectedDefaultTileCount,
                playerCount + "-player map did not use the default tile count.");
            Require(state.RoundNumber == 1 && state.Phase == GamePhase.Production,
                playerCount + "-player game did not enter round-one production.");

            controller.NextPhase();
            Require(state.Phase == GamePhase.Trade, "Production did not advance to Trade.");
            controller.NextPhase();
            Require(state.Phase == GamePhase.Action, "Trade did not advance to Action.");
            controller.NextPhase();
            Require(state.Phase == GamePhase.RoundEnd &&
                    state.Players.All(player => player.ActionsRemaining == 0),
                "Action did not run AI actions and settle directly into RoundEnd.");
            controller.NextPhase();
            Require(!controller.IsGameOver && state.RoundNumber == 2 &&
                    state.Phase == GamePhase.Production,
                playerCount + "-player game did not begin round two.");
        }

        private static void VerifyAiOpeningExpansion(GuardianGameController controller)
        {
            foreach (int playerCount in new[] { 3, 4 })
            {
                StartAndConfirmGame(controller, playerCount);
                GameState state = controller.State;
                controller.NextPhase();
                controller.NextPhase();
                Require(state.Phase == GamePhase.Action,
                    playerCount + "-player AI opening fixture did not enter Action.");

                PlayerState[] aiPlayers = state.Players.Skip(1).ToArray();
                Dictionary<int, ResourceWallet> resourcesBefore = aiPlayers.ToDictionary(
                    player => player.PlayerId, player => player.Resources.Copy());
                Dictionary<int, int> prestigeBefore = aiPlayers.ToDictionary(
                    player => player.PlayerId, player => player.Prestige);
                Dictionary<int, HexCoord> startingCoords = aiPlayers.ToDictionary(
                    player => player.PlayerId, player => state.Tiles.Single(tile =>
                        tile.RoadOwnerId == player.PlayerId &&
                        tile.StructureOwnerId == player.PlayerId &&
                        tile.Structure == StructureType.Settlement).Coord);
                string unitsBefore = PvPUnitSignature(state);

                controller.NextPhase();
                Require(state.Phase == GamePhase.RoundEnd &&
                        PvPUnitSignature(state) == unitsBefore,
                    playerCount + "-player AI moved troops before completing its opening economy.");

                foreach (PlayerState ai in aiPlayers)
                {
                    int roadCount = state.Tiles.Count(tile => tile.RoadOwnerId == ai.PlayerId);
                    TileState[] settlements = state.Tiles.Where(tile =>
                        tile.StructureOwnerId == ai.PlayerId &&
                        tile.Structure == StructureType.Settlement).ToArray();
                    int cityCount = state.Tiles.Count(tile =>
                        tile.StructureOwnerId == ai.PlayerId &&
                        tile.Structure == StructureType.City);
                    TileState[] expansionSettlements = settlements.Where(tile =>
                        tile.Coord != startingCoords[ai.PlayerId]).ToArray();
                    ResourceWallet expectedResources = resourcesBefore[ai.PlayerId].Copy();
                    Require(expectedResources.TrySpend(state.Config.RoadCost) &&
                            expectedResources.TrySpend(state.Config.SettlementCost),
                        "AI opening fixture could not afford its configured development costs.");

                    Require(roadCount == 2 && settlements.Length == 2 && cityCount == 0 &&
                            expansionSettlements.Length == 1 &&
                            expansionSettlements[0].RoadOwnerId == ai.PlayerId &&
                            GuardianRules.Distance(startingCoords[ai.PlayerId],
                                expansionSettlements[0].Coord) == 1 &&
                            ai.Resources.Equals(expectedResources) &&
                            ai.Prestige == prestigeBefore[ai.PlayerId] +
                            state.Config.SettlementPrestige &&
                            ai.ActionsRemaining == 0,
                        playerCount + "-player AI did not build and pay for one connected " +
                        "road-settlement opening before military movement.");
                }
            }
        }

        private static void VerifyInvalidActionsAndMoveLifecycle(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            string lastMessage = string.Empty;
            Action<string> handler = message => lastMessage = message ?? string.Empty;
            controller.MessageRaised += handler;
            try
            {
                int initialActions = human.ActionsRemaining;
                int initialMilitia = human.GetUnitCount(UnitType.Militia);
                ResourceWallet initialResources = human.Resources.Copy();
                controller.ExecuteCommand(PrototypeCommand.RecruitMilitia);
                Require(human.ActionsRemaining == initialActions &&
                        human.GetUnitCount(UnitType.Militia) == initialMilitia &&
                        human.Resources.Equals(initialResources),
                    "An action executed outside the Action phase.");
                Require(!string.IsNullOrEmpty(lastMessage),
                    "Invalid phase action did not return a user-facing error.");

                int selectedBefore = controller.SelectedTileIndex;
                lastMessage = string.Empty;
                controller.SelectTile(-1);
                Require(controller.SelectedTileIndex == selectedBefore &&
                        !string.IsNullOrEmpty(lastMessage),
                    "Invalid tile selection was not rejected safely.");

                controller.NextPhase();
                controller.NextPhase();
                Require(state.Phase == GamePhase.Action, "Move test did not reach Action.");
                HexCoord humanStart = human.Units.Single(stack =>
                    stack.Type == UnitType.Militia && stack.Count == 1).Coord;
                int sourceIndex = state.Tiles.FindIndex(tile => tile.Coord == humanStart);
                controller.SelectTile(sourceIndex);
                controller.ExecuteCommand(PrototypeCommand.MoveUnits);
                Require(controller.AwaitingMoveDestination, "Move command did not await a destination.");

                int actionsBeforeBlockedCommand = human.ActionsRemaining;
                lastMessage = string.Empty;
                controller.ExecuteCommand(PrototypeCommand.RecruitMilitia);
                Require(controller.AwaitingMoveDestination &&
                        human.ActionsRemaining == actionsBeforeBlockedCommand &&
                        !string.IsNullOrEmpty(lastMessage),
                    "A second action was accepted while a move destination was pending.");

                HexCoord sourceCoord = state.Tiles[sourceIndex].Coord;
                int farIndex = state.Tiles.FindIndex(tile =>
                    GuardianRules.Distance(sourceCoord, tile.Coord) > 2);
                Require(farIndex >= 0, "Move test could not find a distant tile.");
                lastMessage = string.Empty;
                controller.SelectTile(farIndex);
                Require(controller.AwaitingMoveDestination &&
                        human.ActionsRemaining == actionsBeforeBlockedCommand &&
                        !string.IsNullOrEmpty(lastMessage),
                    "An invalid destination cancelled or consumed the pending move.");

                controller.NextPhase();
                Require(state.Phase == GamePhase.Action && controller.AwaitingMoveDestination,
                    "Phase advanced while a move destination was pending.");
                controller.SelectTile(sourceIndex);
                Require(!controller.AwaitingMoveDestination &&
                        human.ActionsRemaining == actionsBeforeBlockedCommand,
                    "Selecting the source tile did not cancel the move cleanly.");
            }
            finally
            {
                controller.MessageRaised -= handler;
            }
        }

        private static void VerifyRecruitmentRules(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();
            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            human.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            human.ActionsRemaining = 20;
            human.Influence = 3;

            int settlementIndex = state.Tiles.FindIndex(tile =>
                tile.StructureOwnerId == human.PlayerId &&
                tile.Structure == StructureType.Settlement);
            int[] fixtureIndices = state.Tiles.Select((tile, index) => new { tile, index })
                .Where(item => !item.tile.IsCapital && item.index != settlementIndex &&
                               GuardianRules.GetTerritoryOwnerId(state, item.tile) < 0)
                .Select(item => item.index)
                .Take(4)
                .ToArray();
            Require(settlementIndex >= 0 && fixtureIndices.Length == 4,
                "Recruitment fixture tiles were unavailable.");
            int cityIndex = fixtureIndices[0];
            int fortressIndex = fixtureIndices[1];
            int roadIndex = fixtureIndices[2];
            int foreignIndex = fixtureIndices[3];
            ConfigureOwnedStructure(state.Tiles[cityIndex], human.PlayerId, StructureType.City);
            ConfigureOwnedStructure(state.Tiles[fortressIndex], human.PlayerId,
                StructureType.Fortress);
            state.Tiles[roadIndex].RoadOwnerId = human.PlayerId;
            state.Tiles[roadIndex].Structure = StructureType.None;
            state.Tiles[roadIndex].StructureOwnerId = -1;
            ConfigureOwnedStructure(state.Tiles[foreignIndex], 1, StructureType.City);

            Require(GuardianRules.CanRecruit(state, 0, settlementIndex, UnitType.Militia,
                        out _) &&
                    GuardianRules.CanRecruit(state, 0, settlementIndex, UnitType.Archer,
                        out _) &&
                    !GuardianRules.CanRecruit(state, 0, settlementIndex, UnitType.Knight,
                        out string settlementKnightReason) &&
                    settlementKnightReason.Contains("도시"),
                "Settlement recruitment did not allow Militia/Archer and reject Knight.");
            Require(GuardianRules.CanRecruit(state, 0, cityIndex, UnitType.Militia, out _) &&
                    GuardianRules.CanRecruit(state, 0, cityIndex, UnitType.Archer, out _) &&
                    GuardianRules.CanRecruit(state, 0, cityIndex, UnitType.Knight, out _),
                "City recruitment did not allow all three unit types at Influence 3.");
            foreach (UnitType unitType in Enum.GetValues(typeof(UnitType)).Cast<UnitType>())
            {
                Require(!GuardianRules.CanRecruit(state, 0, fortressIndex, unitType,
                            out string fortressReason) && fortressReason.Contains("요새") &&
                        !GuardianRules.CanRecruit(state, 0, roadIndex, unitType, out _) &&
                        !GuardianRules.CanRecruit(state, 0, foreignIndex, unitType, out _),
                    "Fortress, road-only, or foreign recruitment was accepted for " + unitType + ".");
            }

            ResourceWallet militiaBase = GuardianRules.GetUnitCost(UnitType.Militia);
            ResourceWallet archerBase = GuardianRules.GetUnitCost(UnitType.Archer);
            ResourceWallet knightBase = GuardianRules.GetUnitCost(UnitType.Knight);
            Require(militiaBase.Equals(new ResourceWallet(0, 2, 0, 1, 0)) &&
                    archerBase.Equals(new ResourceWallet(1, 2, 0, 1, 0)) &&
                    knightBase.Equals(new ResourceWallet(0, 2, 0, 3, 1)),
                "Canonical recruitment base costs do not match the rules.");
            var customConfig = new GameConfig
            {
                MilitiaCost = new ResourceWallet(9, 9, 9, 9, 9),
                ArcherCost = new ResourceWallet(9, 9, 9, 9, 9),
                KnightCost = new ResourceWallet(9, 9, 9, 9, 9),
                MilitaryIronDiscount = 9,
            };
            human.Trait = KingdomTrait.Military;
            Require(GuardianRules.GetUnitCost(UnitType.Archer, human, customConfig)
                        .Equals(new ResourceWallet(1, 2, 0, 0, 0)) &&
                    GuardianRules.GetUnitCost(UnitType.Knight, human, customConfig)
                        .Equals(new ResourceWallet(0, 2, 0, 2, 1)),
                "Military recruitment did not apply exactly one iron discount to canonical costs.");

            human.Influence = 2;
            human.Resources = new ResourceWallet(10, 10, 10, 10, 10);
            human.ActionsRemaining = 5;
            ResourceWallet resourcesBeforeFailure = human.Resources.Copy();
            int actionsBeforeFailure = human.ActionsRemaining;
            string unitsBeforeFailure = PvPUnitSignature(state);
            Require(!GuardianRules.RecruitUnit(state, 0, cityIndex, UnitType.Knight,
                        out string influenceReason) && influenceReason.Contains("영향력 3") &&
                    human.Influence == 2 && human.ActionsRemaining == actionsBeforeFailure &&
                    human.Resources.Equals(resourcesBeforeFailure) &&
                    PvPUnitSignature(state) == unitsBeforeFailure,
                "Influence 2 Knight failure was not atomic.");

            human.Influence = 3;
            int influenceBeforeKnight = human.Influence;
            ResourceWallet resourcesBeforeKnight = human.Resources.Copy();
            Require(GuardianRules.RecruitUnit(state, 0, cityIndex, UnitType.Knight,
                        out _) &&
                    human.Influence == influenceBeforeKnight &&
                    human.ActionsRemaining == actionsBeforeFailure - 1 &&
                    human.Resources.Food == resourcesBeforeKnight.Food - 2 &&
                    human.Resources.Iron == resourcesBeforeKnight.Iron - 2 &&
                    human.Resources.Knowledge == resourcesBeforeKnight.Knowledge - 1 &&
                    human.Units.Any(stack => stack.Coord == state.Tiles[cityIndex].Coord &&
                                             stack.Type == UnitType.Knight && stack.Count == 1),
                "Influence 3 Military Knight recruitment did not spend one action/cost while preserving influence.");

            controller.SelectTile(fortressIndex);
            Require(!controller.CanRecruit(UnitType.Militia, out string publicReason) &&
                    publicReason.Contains("요새") &&
                    controller.GetRecruitmentFailureReason(UnitType.Militia).Contains("요새") &&
                    controller.GetSelectedTileDescription().Contains("민병대: 불가") &&
                    controller.GetSelectedTileDescription().Contains("요새에서는 병력을 모집"),
                "Controller recruitment API/detail did not expose the canonical failure reason.");
            controller.SelectTile(cityIndex);
            GuardianCliGameOperationResult cliSnapshot = GuardianCliCommands.Snapshot(
                controller, "recruitment_test", true, "snapshot");
            GuardianCliRecruitmentOption knightOption = cliSnapshot.RecruitmentOptions.Single(
                option => option.UnitType == UnitType.Knight.ToString());
            Require(cliSnapshot.KnightRecruitmentInfluenceRequirement == 3 &&
                    knightOption.CanRecruit && knightOption.InfluenceRequirement == 3 &&
                    knightOption.BaseCost.Equals(knightBase) &&
                    knightOption.EffectiveCost.Equals(new ResourceWallet(0, 2, 0, 2, 1)),
                "CLI recruitment snapshot did not expose eligibility, threshold, and effective cost.");

            ResetPvPBoard(state);
            PlayerState ai = state.FindPlayer(1);
            int[] aiTiles = state.Tiles.Select((tile, index) => new { tile, index })
                .Where(item => !item.tile.IsCapital)
                .Select(item => item.index)
                .Take(3)
                .ToArray();
            ai.Resources = new ResourceWallet(10, 10, 0, 10, 0);
            ai.ActionsRemaining = 2;
            ai.Influence = 1;
            ai.Trait = KingdomTrait.Agriculture;
            ConfigureOwnedStructure(state.Tiles[aiTiles[0]], ai.PlayerId,
                StructureType.Fortress);
            ConfigureOwnedStructure(state.Tiles[aiTiles[1]], ai.PlayerId,
                StructureType.Settlement);
            Require(InvokePrivate<bool>(controller, "TryAiAction", ai) &&
                    ai.ActionsRemaining == 1 && ai.Influence == 1 &&
                    ai.Units.Any(stack => stack.Coord == state.Tiles[aiTiles[1]].Coord &&
                                          stack.Type == UnitType.Archer && stack.Count == 1) &&
                    ai.Units.All(stack => stack.Coord != state.Tiles[aiTiles[0]].Coord),
                "Non-Commerce AI stopped at a Fortress or double-spent its recruitment action instead of using a legal Settlement.");

            ResetPvPBoard(state);
            ai = state.FindPlayer(1);
            ai.Resources = new ResourceWallet(10, 10, 0, 10, 10);
            ai.ActionsRemaining = 2;
            ai.Influence = 3;
            ConfigureOwnedStructure(state.Tiles[aiTiles[2]], ai.PlayerId, StructureType.City);
            Require(InvokePrivate<bool>(controller, "TryAiAction", ai) &&
                    ai.ActionsRemaining == 1 && ai.Influence == 3 &&
                    ai.Units.Any(stack => stack.Coord == state.Tiles[aiTiles[2]].Coord &&
                                          stack.Type == UnitType.Knight && stack.Count == 1),
                "Influence-qualified AI did not recruit a Knight from its City atomically.");

            GameState validState = state;
            GameState negativeIdState = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(state));
            negativeIdState.Players[1].PlayerId = -1;
            bool negativeIdRejected = false;
            SetPrivateField(controller, "state", negativeIdState);
            try
            {
                InvokePrivate<object>(controller, "NormalizeLoadedState");
            }
            catch (TargetInvocationException exception)
            {
                negativeIdRejected = exception.InnerException is InvalidDataException;
            }
            finally
            {
                SetPrivateField(controller, "state", validState);
            }
            Require(negativeIdRejected,
                "A save with a negative PlayerId was not rejected before owner normalization.");

            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianRecruitment-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "recruitment-v6.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            try
            {
                Directory.CreateDirectory(testDirectory);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                StartAndConfirmGame(controller, 3);
                state = controller.State;
                state.Config.ArcherCost = new ResourceWallet(1, 2, 0, 2, 0);
                state.Config.KnightCost = new ResourceWallet(0, 3, 0, 4, 1);
                state.Config.MilitaryIronDiscount = 9;
                state.Players = new List<PlayerState>
                {
                    state.FindPlayer(2), state.FindPlayer(0), state.FindPlayer(1),
                };
                GetPrivateField<List<string>>(controller, "logs").Insert(0,
                    "keep-v6-recruitment-log");
                InvokePrivate<object>(controller, "SaveGame");
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                controller.ReturnToMenu();
                string v6Json = File.ReadAllText(testSavePath)
                    .Replace("\"SaveVersion\": 8", "\"SaveVersion\": 6");
                Require(v6Json.Contains("\"SaveVersion\": 6") &&
                        v6Json.Contains("\"Iron\": 4"),
                    "The v6 recruitment-cost migration fixture was not constructed.");
                File.WriteAllText(testSavePath, v6Json);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.ResumeGame();

                PrestigeSaveProbe upgraded = JsonUtility.FromJson<PrestigeSaveProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame &&
                        controller.State.Players.Select(player => player.PlayerId)
                            .SequenceEqual(new[] { 0, 1, 2 }) &&
                        GuardianRules.IsRecruitmentConfigCanonical(controller.State.Config) &&
                        upgraded != null && upgraded.SaveVersion == 8 &&
                        GuardianRules.IsRecruitmentConfigCanonical(upgraded.State.Config) &&
                        upgraded.Logs.Contains("keep-v6-recruitment-log") &&
                        controller.Logs.Count(log => log.Contains("새 병력 모집")) == 1,
                    "v6 recruitment costs were not atomically normalized to v8 while preserving logs.");

                controller.NextPhase();
                controller.NextPhase();
                state = controller.State;
                human = state.FindPlayer(0);
                int humanSettlement = state.Tiles.FindIndex(tile =>
                    tile.StructureOwnerId == 0 && tile.Structure == StructureType.Settlement);
                int militiaBefore = human.GetUnitCount(UnitType.Militia);
                int[] aiUnitsBefore = state.Players.Skip(1)
                    .Select(player => player.Units.Sum(stack => stack.Count)).ToArray();
                human.Resources = new ResourceWallet(0, 2, 0, 1, 0);
                human.ActionsRemaining = 2;
                controller.SelectTile(humanSettlement);
                controller.ExecuteCommand(PrototypeCommand.RecruitMilitia);
                Require(human.ActionsRemaining == 1 &&
                        human.GetUnitCount(UnitType.Militia) == militiaBefore + 1 &&
                        state.Players.Skip(1).Select((player, index) =>
                            player.Units.Sum(stack => stack.Count) == aiUnitsBefore[index])
                            .All(unchanged => unchanged),
                    "Canonical player ordering did not route the human recruit command to player 0 only.");
                controller.ReturnToMenu();
                controller.ResumeGame();
                Require(controller.Logs.Count(log => log.Contains("새 병력 모집")) == 1,
                    "A second v8 Resume duplicated the recruitment migration notice.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyTechnologyBranchesAndCitySpecialization(
            GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();
            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            human.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            human.ActionsRemaining = 30;
            human.Prestige = 0;
            human.TechnologiesResearched = 0;
            human.ResearchedTechnologies = new List<TechnologyId>();

            List<TechnologyDefinition> definitions = GuardianRules.GetTechnologyDefinitions();
            Require(definitions.Count == 9 &&
                    Enum.GetValues(typeof(TechnologyBranch)).Cast<TechnologyBranch>()
                        .All(branch => definitions.Count(definition =>
                            definition.Branch == branch) == 3 &&
                            definitions.Where(definition => definition.Branch == branch)
                                .OrderBy(definition => definition.Tier)
                                .Select(definition => definition.Tier)
                                .SequenceEqual(new[] { 1, 2, 3 })) &&
                    definitions.Where(definition => definition.Tier == 1)
                        .All(definition => !definition.HasPrerequisite) &&
                    definitions.Where(definition => definition.Tier > 1)
                        .All(definition => definition.HasPrerequisite),
                "The technology catalog is not three ordered three-tier branches.");
            Require(!GuardianRules.CanResearchTechnology(state, 0,
                        TechnologyId.TradeNetwork, out string prerequisiteReason) &&
                    prerequisiteReason.Contains("선행 기술"),
                "A tier-two technology ignored its tier-one prerequisite.");

            int[] cityIndices = state.Tiles.Select((tile, index) => new { tile, index })
                .Where(item => GuardianRules.GetTerritoryOwnerId(state, item.tile) < 0)
                .Select(item => item.index).Take(3).ToArray();
            Require(cityIndices.Length == 3,
                "City-specialization fixture could not find three neutral tiles.");
            for (int i = 0; i < cityIndices.Length; i++)
            {
                ConfigureOwnedStructure(state.Tiles[cityIndices[i]], 0, StructureType.City);
            }
            Require(GuardianRules.SpecializeCity(state, 0, cityIndices[0],
                        CitySpecialization.Market, out _) &&
                    GuardianRules.SpecializeCity(state, 0, cityIndices[1],
                        CitySpecialization.Barracks, out _) &&
                    GuardianRules.SpecializeCity(state, 0, cityIndices[2],
                        CitySpecialization.Academy, out _) &&
                    !GuardianRules.SpecializeCity(state, 0, cityIndices[0],
                        CitySpecialization.Academy, out string respecializeReason) &&
                    respecializeReason.Contains("이미 전문화"),
                "Cities were not atomically locked to one Market/Barracks/Academy specialization.");
            Require(GuardianRules.GetMarketRatio(human, state.Tiles[cityIndices[0]],
                        state.Config) == state.Config.SpecializedMarketRatio &&
                    GuardianRules.GetUnitCost(UnitType.Archer, human,
                        state.Tiles[cityIndices[1]], state.Config).Iron == 0 &&
                    GuardianRules.GetTechnologyCost(human, state.Tiles[cityIndices[2]],
                        state.Config).Knowledge == 2,
                "Market, Barracks, or Academy specialization did not apply its gameplay effect.");

            human.ActionsRemaining = 20;
            human.Resources.Knowledge = 100;
            int prestigeBeforeResearch = human.Prestige;
            foreach (TechnologyBranch branch in Enum.GetValues(typeof(TechnologyBranch))
                         .Cast<TechnologyBranch>())
            {
                foreach (TechnologyDefinition definition in GuardianRules
                             .GetTechnologyDefinitions(branch).OrderBy(item => item.Tier))
                {
                    Require(GuardianRules.CanResearchTechnology(state, 0, definition.Id,
                                cityIndices[2], out string failureReason) &&
                            GuardianRules.ResearchTechnology(state, 0, definition.Id,
                                cityIndices[2], out failureReason),
                        "Technology research failed in " + branch + " tier " +
                        definition.Tier + ": " + failureReason);
                }
            }
            Require(human.TechnologiesResearched == 9 &&
                    human.ResearchedTechnologies.Distinct().Count() == 9 &&
                    definitions.All(definition => GuardianRules.HasResearchedTechnology(
                        human, definition.Id)) &&
                    human.Prestige == prestigeBeforeResearch +
                        9 * state.Config.TechnologyPrestige &&
                    GuardianRules.GetMarketRatio(state, 0) ==
                        state.Config.SpecializedMarketRatio &&
                    GuardianRules.GetKingdomAttackRange(state, 0, UnitType.Archer) >= 3,
                "Completed technology branches did not persist progress or unlock their effects.");

            GuardianGameController.NewGameOptions options =
                new GuardianGameController.NewGameOptions
                {
                    PlayerCount = 4,
                    HumanDisplayName = "테스트 왕국",
                    HumanTrait = KingdomTrait.Scholarship,
                    AiDifficulty = GuardianGameController.AiDifficulty.Hard,
                    UseCustomMapSeed = true,
                    MapSeed = 424242,
                    AiTraits = new[]
                    {
                        KingdomTrait.Military,
                        KingdomTrait.Fortress,
                        KingdomTrait.Commerce,
                    },
                };
            controller.StartNewGame(options);
            Require(controller.State.Players.Count == 4 &&
                    controller.State.MapSeed == 424242 &&
                    controller.State.FindPlayer(0).DisplayName == "테스트 왕국" &&
                    controller.State.FindPlayer(0).Trait == KingdomTrait.Scholarship &&
                    controller.CurrentAiDifficulty == GuardianGameController.AiDifficulty.Hard &&
                    controller.State.Players.Skip(1).Select(player => player.Trait)
                        .SequenceEqual(options.AiTraits),
                "New-game kingdom traits, AI difficulty, or custom map seed were not applied.");
        }

        private static void VerifyAiKnightProgressionAndActionEvents(
            GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();
            GameState state = controller.State;
            ResetPvPBoard(state);
            PlayerState ai = state.FindPlayer(1);
            int cityIndex = state.Tiles.FindIndex(tile =>
                GuardianRules.GetTerritoryOwnerId(state, tile) < 0);
            Require(cityIndex >= 0, "AI Knight fixture could not find a city tile.");
            ConfigureOwnedStructure(state.Tiles[cityIndex], ai.PlayerId, StructureType.City);
            ai.Influence = 1;
            ai.ActionsRemaining = 0;
            controller.ClearAiActionEvents();
            InvokePrivate<object>(controller, "ResolveRoundEnd");
            InvokePrivate<object>(controller, "ResolveRoundEnd");
            Require(ai.Influence == GuardianRules.KnightRecruitmentInfluenceRequirement &&
                    controller.PendingAiActionEvents.Count(actionEvent =>
                        actionEvent.PlayerId == ai.PlayerId &&
                        actionEvent.Kind == GuardianGameController.AiActionKind.GainInfluence) == 2,
                "An AI city did not gain civic influence up to the Knight threshold.");

            state.Phase = GamePhase.Action;
            ai.ActionsRemaining = 1;
            ai.Resources = GuardianRules.GetUnitCost(UnitType.Knight, ai,
                state.Tiles[cityIndex], state.Config);
            Require(InvokePrivate<bool>(controller, "TryAiAction", ai) &&
                    ai.ActionsRemaining == 0 &&
                    ai.GetUnitCount(UnitType.Knight) == 1 &&
                    controller.PendingAiActionEvents.Any(actionEvent =>
                        actionEvent.PlayerId == ai.PlayerId &&
                        actionEvent.Kind == GuardianGameController.AiActionKind.Recruit),
                "An influence-qualified AI could not recruit a Knight from its city.");

            long previousSequence = 0;
            int dequeued = 0;
            while (controller.TryDequeueAiActionEvent(out
                       GuardianGameController.AiActionEvent actionEvent))
            {
                Require(actionEvent.Sequence > previousSequence &&
                        actionEvent.PlayerId >= 0 &&
                        !string.IsNullOrEmpty(actionEvent.Summary),
                    "AI action events were not queued in descriptive sequence order.");
                previousSequence = actionEvent.Sequence;
                dequeued++;
            }
            Require(dequeued >= 3 && controller.PendingAiActionEvents.Count == 0,
                "AI action events could not be consumed exactly once.");
        }

        private static void VerifyActionTimerAndMoveApis(GuardianGameController controller)
        {
            bool originalApplicationFocus = Application.isFocused;
            try
            {
            StartAndConfirmGame(controller, 3);
            // Make this edit-mode test independent of the host editor window's focus.
            InvokePrivate<object>(controller, "OnApplicationFocus", true);
            GameState state = controller.State;
            Require(Mathf.Approximately(controller.ActionTimeLimitSeconds, 60f) &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds, 0f),
                "The default action timer configuration was not 60 seconds.");
            controller.NextPhase();
            Require(state.Phase == GamePhase.Trade &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds, 0f),
                "The action timer started before entering Action.");
            controller.NextPhase();
            Require(state.Phase == GamePhase.Action && controller.IsActionTimerRunning &&
                    !controller.IsActionTimerPaused &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds,
                        controller.ActionTimeLimitSeconds),
                "Trade -> Action did not reset and start the timer.");

            float initialRemaining = controller.ActionTimeRemainingSeconds;
            controller.TickActionTimer(-1f);
            controller.TickActionTimer(float.NaN);
            controller.TickActionTimer(float.PositiveInfinity);
            Require(Mathf.Approximately(controller.ActionTimeRemainingSeconds, initialRemaining),
                "Invalid timer deltas changed the remaining action time.");
            controller.TickActionTimer(0.5f);
            Require(Mathf.Approximately(controller.ActionTimeRemainingSeconds,
                    initialRemaining - 0.5f),
                "A valid unscaled timer tick was not applied.");
            float beforeCappedTick = controller.ActionTimeRemainingSeconds;
            controller.TickActionTimer(10f);
            Require(Mathf.Approximately(controller.ActionTimeRemainingSeconds,
                    beforeCappedTick - 1f),
                "A focus-resume sized timer delta was not capped safely.");

            controller.SetActionTimerPaused(true);
            float pausedRemaining = controller.ActionTimeRemainingSeconds;
            controller.TickActionTimer(1f);
            Require(controller.IsActionTimerPaused && !controller.IsActionTimerRunning &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds, pausedRemaining),
                "A paused action timer continued counting down.");
            InvokePrivate<object>(controller, "OnApplicationFocus", false);
            controller.SetActionTimerPaused(false);
            Require(controller.IsActionTimerPaused && !controller.IsActionTimerRunning,
                "Clearing the help pause incorrectly cleared the independent focus pause.");
            InvokePrivate<object>(controller, "OnApplicationFocus", true);
            Require(!controller.IsActionTimerPaused && controller.IsActionTimerRunning,
                "The action timer did not resume after both pause reasons were cleared.");

            PlayerState human = state.FindPlayer(0);
            HexCoord sourceCoord = human.Units.Single(stack =>
                stack.Type == UnitType.Militia && stack.Count == 1).Coord;
            int sourceIndex = state.Tiles.FindIndex(tile => tile.Coord == sourceCoord);
            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.MoveUnits);
            Require(controller.MoveSourceTileIndex == sourceIndex,
                "The pending move source was not exposed by the public API.");
            VerifyActionTimerResume(controller, pausedRemaining);

            state = controller.State;
            human = state.FindPlayer(0);
            sourceCoord = human.Units.Single(stack =>
                stack.Type == UnitType.Militia && stack.Count == 1).Coord;
            sourceIndex = state.Tiles.FindIndex(tile => tile.Coord == sourceCoord);
            Require(state.Phase == GamePhase.Action && !controller.AwaitingMoveDestination &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds,
                        controller.ActionTimeLimitSeconds),
                "Legacy Action timer migration or pending-move resume policy was incorrect.");

            human.Units.Add(new UnitStack(human.PlayerId, sourceCoord, UnitType.Archer, 2));
            human.Units.Add(new UnitStack(human.PlayerId, sourceCoord, UnitType.Knight, 2));
            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.MoveUnits);
            Require(controller.PendingMoveUnitCount == 0 &&
                    controller.PendingMoveMilitiaCount == 0 &&
                    controller.PendingMoveArcherCount == 0 &&
                    controller.PendingMoveKnightCount == 0 &&
                    controller.ValidMoveDestinationIndices.Length == 0,
                "A new move did not begin with an explicit empty unit selection.");
            int actionsBeforeInvalidSelection = human.ActionsRemaining;
            Require(!controller.TrySetPendingMoveSelection(-1, 0, 0, out _) &&
                    !controller.TrySetPendingMoveSelection(2, 0, 0, out _) &&
                    controller.PendingMoveUnitCount == 0 &&
                    human.ActionsRemaining == actionsBeforeInvalidSelection,
                "Invalid negative or over-capacity move counts changed pending state.");

            Require(controller.TrySetPendingMoveSelection(0, 0, 1, out string knightFailure),
                "Knight-only partial move selection failed: " + knightFailure);
            int[] knightDestinations = state.Tiles
                .Select((tile, index) => new { Tile = tile, Index = index })
                .Where(item => GuardianRules.CanMoveStackTo(state, human.PlayerId,
                    UnitType.Knight, sourceIndex, item.Index))
                .Select(item => item.Index)
                .ToArray();
            Require(controller.MoveSourceTileIndex == sourceIndex &&
                    controller.ValidMoveDestinationIndices.SequenceEqual(knightDestinations) &&
                    knightDestinations.All(index => controller.IsValidMoveDestination(index) &&
                        controller.CanMoveTo(index) && controller.GetTileVisual(index).IsPathHint) &&
                    controller.GetPendingMovePointBudget() ==
                        GuardianRules.GetUnitMovementPoints(state, human.PlayerId,
                            UnitType.Knight, sourceIndex) &&
                    knightDestinations.All(index =>
                        controller.GetPendingMovePathCost(index) ==
                        GuardianRules.GetMinimumMovementPointCost(state, human.PlayerId,
                            sourceIndex, index, false)) &&
                    !controller.IsValidMoveDestination(sourceIndex) &&
                    !controller.GetTileVisual(sourceIndex).IsPathHint,
                "Knight-only selected destinations, path costs, or visual hints diverged from movement rules.");

            Require(controller.TrySetPendingMoveSelection(1, 1, 1, out string mixedFailure),
                "Mixed partial move selection failed: " + mixedFailure);
            int[] mixedDestinations = state.Tiles
                .Select((tile, index) => new { Tile = tile, Index = index })
                .Where(item => GuardianRules.CanMoveStackTo(state, human.PlayerId,
                                   UnitType.Militia, sourceIndex, item.Index) &&
                               GuardianRules.CanMoveStackTo(state, human.PlayerId,
                                   UnitType.Archer, sourceIndex, item.Index) &&
                               GuardianRules.CanMoveStackTo(state, human.PlayerId,
                                   UnitType.Knight, sourceIndex, item.Index))
                .Select(item => item.Index)
                .ToArray();
            Require(controller.ValidMoveDestinationIndices.SequenceEqual(mixedDestinations) &&
                    mixedDestinations.All(index => GuardianRules.Distance(sourceCoord,
                        state.Tiles[index].Coord) == 1),
                "Mixed selected units did not expose the intersection of their movement ranges.");

            int distanceTwoIndex = knightDestinations.First(index =>
                GuardianRules.Distance(sourceCoord, state.Tiles[index].Coord) == 2);
            Require(!controller.IsValidMoveDestination(distanceTwoIndex),
                "A mixed selection exposed a two-tile destination that non-knights cannot reach.");
            Require(controller.TrySetPendingMoveSelection(0, 0, 1, out knightFailure),
                "Restoring knight-only movement failed: " + knightFailure);
            int actionsBeforeMove = human.ActionsRemaining;
            controller.SelectTile(distanceTwoIndex);
            Require(!controller.AwaitingMoveDestination &&
                    human.ActionsRemaining == actionsBeforeMove - 1 &&
                    human.Units.Where(stack => stack.Type == UnitType.Knight &&
                                               stack.Coord == state.Tiles[distanceTwoIndex].Coord)
                        .Sum(stack => stack.Count) == 1 &&
                    human.Units.Where(stack => stack.Type == UnitType.Knight &&
                                               stack.Coord == sourceCoord)
                        .Sum(stack => stack.Count) == 1 &&
                    human.Units.Where(stack => stack.Type == UnitType.Militia &&
                                               stack.Coord == sourceCoord)
                        .Sum(stack => stack.Count) == 1 &&
                    human.Units.Where(stack => stack.Type == UnitType.Archer &&
                                               stack.Coord == sourceCoord)
                        .Sum(stack => stack.Count) == 2,
                "A one-knight partial move changed unselected source units.");

            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.MoveUnits);
            Require(controller.TrySetPendingMoveSelection(1, 0, 0, out string militiaFailure),
                "Militia-only move selection failed: " + militiaFailure);
            int[] militiaDestinations = state.Tiles
                .Select((tile, index) => new { Tile = tile, Index = index })
                .Where(item => GuardianRules.CanMoveStackTo(state, human.PlayerId,
                    UnitType.Militia, sourceIndex, item.Index))
                .Select(item => item.Index)
                .ToArray();
            Require(controller.ValidMoveDestinationIndices.SequenceEqual(militiaDestinations),
                "Militia-only movement exposed a destination farther than one tile.");
            controller.SelectTile(distanceTwoIndex);
            Require(controller.AwaitingMoveDestination &&
                    human.ActionsRemaining == actionsBeforeMove - 1,
                "An invalid destination cancelled or consumed the pending militia move.");

            state.ActionTimeRemainingSeconds = 0.25f;
            int stateChangedCount = 0;
            Action stateChangedHandler = () => stateChangedCount++;
            controller.StateChanged += stateChangedHandler;
            int timeoutLogsBefore = controller.Logs.Count(log => log.Contains("행동 시간이 종료"));
            try
            {
                controller.TickActionTimer(1f);
                Require(state.Phase == GamePhase.RoundEnd && !controller.AwaitingMoveDestination &&
                        controller.MoveSourceTileIndex == -1 &&
                        controller.PendingMoveUnitCount == 0 &&
                        Mathf.Approximately(state.ActionTimeRemainingSeconds, 0f) &&
                        controller.Logs.Count(log => log.Contains("행동 시간이 종료")) ==
                        timeoutLogsBefore + 1 && stateChangedCount == 1,
                    "Timer expiry did not cancel the move and settle the round exactly once.");

                controller.TickActionTimer(1f);
                Require(state.Phase == GamePhase.RoundEnd && stateChangedCount == 1 &&
                        controller.Logs.Count(log => log.Contains("행동 시간이 종료")) ==
                        timeoutLogsBefore + 1,
                    "Repeated timer ticks duplicated the timeout transition.");

                controller.NextPhase();
                Require(state.Phase == GamePhase.RoundEnd && stateChangedCount == 1,
                    "A same-frame phase request advanced again after the timeout transition.");

                // Edit-mode smoke does not naturally advance frames, so emulate the next frame.
                SetPrivateField(controller, "phaseAdvanceSuppressedFrame", Time.frameCount - 1);
                controller.NextPhase();
                Require(state.Phase == GamePhase.Production && state.RoundNumber == 2 &&
                        stateChangedCount == 2,
                    "Phase advance remained blocked after the timeout frame ended.");
            }
            finally
            {
                controller.StateChanged -= stateChangedHandler;
            }

            StartAndConfirmGame(controller, 3);
            state = controller.State;
            state.Config.ActionPhaseTimeLimitSeconds = 7f;
            controller.NextPhase();
            controller.NextPhase();
            Require(state.Phase == GamePhase.Action &&
                    Mathf.Approximately(controller.ActionTimeLimitSeconds, 7f) &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds, 7f),
                "A configured action time limit was not used on Trade -> Action reset.");
            controller.NextPhase();
            Require(state.Phase == GamePhase.RoundEnd &&
                    Mathf.Approximately(controller.ActionTimeRemainingSeconds, 0f),
                "Manual Action exit did not clear the timer.");

            InvokePrivate<object>(controller, "OnApplicationPause", true);
            StartAndConfirmGame(controller, 3);
            InvokePrivate<object>(controller, "OnApplicationFocus", true);
            state = controller.State;
            controller.NextPhase();
            controller.NextPhase();
            Require(state.Phase == GamePhase.Action && controller.IsActionTimerPaused &&
                    !controller.IsActionTimerRunning,
                "StartNewGame cleared an existing application-pause timer reason.");
            InvokePrivate<object>(controller, "OnApplicationPause", false);
            Require(!controller.IsActionTimerPaused && controller.IsActionTimerRunning,
                "The action timer did not resume after the preserved application pause ended.");
            }
            finally
            {
                InvokePrivate<object>(controller, "OnApplicationFocus", originalApplicationFocus);
            }
        }

        private static void VerifyActionTimerResume(GuardianGameController controller,
            float expectedRemaining)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianTimerResume-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "timer-save.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            try
            {
                Directory.CreateDirectory(testDirectory);
                string stateJson = JsonUtility.ToJson(controller.State);
                File.WriteAllText(testSavePath, "{\"SaveVersion\":2,\"State\":" + stateJson +
                    ",\"SelectedTileIndex\":" + controller.SelectedTileIndex +
                    ",\"NextInvaderId\":1,\"LastPlayerCount\":3,\"Logs\":[]," +
                    "\"TradedPartnerIdsThisTradePhase\":[],\"HighestRoadCounts\":[]}");
                SetPrivateField(controller, "savePath", testSavePath);
                controller.ReturnToMenu();
                controller.ResumeGame();
                InvokePrivate<object>(controller, "OnApplicationFocus", true);
                Require(controller.HasGame && controller.State.Phase == GamePhase.Action &&
                        !controller.AwaitingMoveDestination &&
                        controller.PendingMoveUnitCount == 0 &&
                        !controller.IsActionTimerPaused &&
                        Mathf.Approximately(controller.ActionTimeRemainingSeconds,
                            expectedRemaining),
                    "A current Action save did not preserve remaining time or cancel pending movement.");

                controller.State.ActionTimeRemainingSeconds = 0f;
                stateJson = JsonUtility.ToJson(controller.State);
                File.WriteAllText(testSavePath, "{\"State\":" + stateJson +
                    ",\"SelectedTileIndex\":" + controller.SelectedTileIndex +
                    ",\"NextInvaderId\":1,\"LastPlayerCount\":3,\"Logs\":[]," +
                    "\"TradedPartnerIdsThisTradePhase\":[],\"HighestRoadCounts\":[]}");
                controller.ReturnToMenu();
                controller.ResumeGame();
                InvokePrivate<object>(controller, "OnApplicationFocus", true);
                Require(controller.HasGame && controller.State.Phase == GamePhase.Action &&
                        Mathf.Approximately(controller.ActionTimeRemainingSeconds,
                            controller.ActionTimeLimitSeconds),
                    "A legacy Action save without timer data was not migrated to the configured limit.");
            }
            finally
            {
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyKingdomAttacksMovementAndUpkeep(
            GuardianGameController controller)
        {
            Require(GuardianRules.KingdomAttackActionCost == 2,
                "Kingdom attacks must cost exactly two actions.");
            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();
            InvokePrivate<object>(controller, "OnApplicationFocus", true);
            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            PlayerState opponent = state.FindPlayer(1);
            PlayerState third = state.FindPlayer(2);
            int sourceIndex = FindTileIndex(state, new HexCoord(-2, 1));
            int nearIndex = FindTileIndex(state, new HexCoord(-1, 1));
            int farIndex = FindTileIndex(state, new HexCoord(0, 1));
            Require(sourceIndex >= 0 && nearIndex >= 0 && farIndex >= 0,
                "PvP fixture coordinates were not present on the map.");

            state.Config.MilitiaStats.FoodUpkeep = 99;
            state.Config.ArcherStats.FoodUpkeep = 98;
            state.Config.KnightStats.FoodUpkeep = 97;
            human.Units = new List<UnitStack>
            {
                new UnitStack(0, state.Tiles[sourceIndex].Coord, UnitType.Militia, 2),
                new UnitStack(0, state.Tiles[sourceIndex].Coord, UnitType.Knight, 1),
            };
            human.Resources.Food = 11;
            int foodBeforeSettlement = human.Resources.Food;
            int unitsBeforeSettlement = human.Units.Sum(stack => stack.Count);
            Require(GuardianRules.GetUnitStats(UnitType.Militia, state.Config).FoodUpkeep == 0 &&
                    GuardianRules.GetUnitUpkeep(human.Units[0], state.Config) == 0 &&
                    GuardianRules.GetTotalUpkeep(human, state.Config) == 0 &&
                    GuardianRules.TryPayUpkeep(human, state.Config),
                "Removed food upkeep was still observable through a public core API.");
            InvokePrivate<object>(controller, "ResolveRoundEnd");
            Require(human.Resources.Food == foodBeforeSettlement &&
                    human.Units.Sum(stack => stack.Count) == unitsBeforeSettlement,
                "Round settlement still consumed food or units.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[nearIndex].RoadOwnerId = opponent.PlayerId;
            Require(!GuardianRules.CanMoveStackTo(state, 0, UnitType.Militia,
                        sourceIndex, nearIndex) &&
                    !GuardianRules.CanMoveStackTo(state, 0, UnitType.Knight,
                        sourceIndex, nearIndex),
                "Normal movement entered a hostile territory.");
            state.Tiles[farIndex].RoadOwnerId = -1;
            Require(!GuardianRules.CanMoveStackTo(state, 0, UnitType.Knight,
                    sourceIndex, farIndex),
                "A knight crossed a hostile intermediate tile.");
            state.Tiles[nearIndex].RoadOwnerId = -1;
            Require(GuardianRules.CanMoveStackTo(state, 0, UnitType.Knight,
                        sourceIndex, farIndex) &&
                    !GuardianRules.CanMoveStackTo(state, 0, UnitType.Militia,
                        sourceIndex, farIndex),
                "Open two-step movement did not admit only the knight.");
            opponent.Units.Add(new UnitStack(opponent.PlayerId,
                state.Tiles[nearIndex].Coord, UnitType.Militia, 1));
            Require(!GuardianRules.CanMoveStackTo(state, 0, UnitType.Militia,
                    sourceIndex, nearIndex),
                "Normal movement entered a neutral tile occupied by an opponent.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Archer, 1));
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[nearIndex].RoadOwnerId = opponent.PlayerId;
            state.Tiles[nearIndex].Region = RegionType.Outer;
            string stateBeforePreview = JsonUtility.ToJson(state);
            KingdomAttackResult mixedNear = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, nearIndex);
            int mixedNearTerrainDefense = GuardianRules.GetTerrainDefenseBonus(state,
                state.Tiles[nearIndex]);
            Require(mixedNear.Success && mixedNear.AttackPower == 10 &&
                    mixedNear.DefensePower == mixedNearTerrainDefense &&
                    mixedNear.TerrainDefenseBonus == mixedNearTerrainDefense &&
                    JsonUtility.ToJson(state) == stateBeforePreview,
                "Range-one mixed attack power, terrain defense, or preview purity was incorrect.");
            state.Tiles[nearIndex].RoadOwnerId = -1;
            state.Tiles[farIndex].RoadOwnerId = opponent.PlayerId;
            state.Tiles[farIndex].Region = RegionType.Outer;
            KingdomAttackResult distanceTwoCombined = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, farIndex);
            Require(distanceTwoCombined.Success && distanceTwoCombined.AttackPower == 8 &&
                    distanceTwoCombined.RangedAttackPower == 3 &&
                    distanceTwoCombined.AttackerCommitments.Count == 2 &&
                    distanceTwoCombined.AttackerCommitments.Any(item =>
                        item.UnitType == UnitType.Archer && item.Count == 1 &&
                        item.IsRangedSupport && !item.CanAdvanceOnVictory) &&
                    distanceTwoCombined.AttackerCommitments.Any(item =>
                        item.UnitType == UnitType.Knight && item.Count == 1 &&
                        !item.IsRangedSupport && item.CanAdvanceOnVictory) &&
                    distanceTwoCombined.AttackerCommitments.All(item =>
                        item.UnitType != UnitType.Militia),
                "A distance-two attack did not combine ranged Archer support with the advancing Knight correctly.");
            state.Tiles[nearIndex].RoadOwnerId = third.PlayerId;
            KingdomAttackResult rangedOverHostile = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, farIndex);
            Require(rangedOverHostile.Success && rangedOverHostile.AttackPower == 3 &&
                    rangedOverHostile.RangedAttackPower == 3 &&
                    rangedOverHostile.AttackerCommitments.Count == 1 &&
                    rangedOverHostile.AttackerCommitments[0].UnitType == UnitType.Archer &&
                    rangedOverHostile.AttackerCommitments[0].IsRangedSupport &&
                    !rangedOverHostile.AttackerCommitments[0].CanAdvanceOnVictory,
                "A distance-two Archer shot was incorrectly blocked or allowed a melee unit to cross hostile ground.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[nearIndex].RoadOwnerId = 1;
            state.Tiles[nearIndex].Region = RegionType.Outer;
            human.ActionsRemaining = 2;
            int actionsBeforeTie = human.ActionsRemaining;
            KingdomAttackResult tie = GuardianRules.AttackKingdom(state, 0, sourceIndex,
                nearIndex);
            Require(tie.Success && !tie.AttackersWon && tie.AttackPower == tie.DefensePower &&
                    tie.AttackerCasualties.Count == 0 && tie.DefenderCasualties.Count == 0 &&
                    human.ActionsRemaining == 0,
                "A tied battle did not favor the defender while consuming two actions.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[nearIndex].RoadOwnerId = 1;
            human.ActionsRemaining = 1;
            string insufficientActionState = JsonUtility.ToJson(state);
            Require(!GuardianRules.CanAttackKingdom(state, 0, sourceIndex, nearIndex,
                        out string insufficientActionReason) &&
                    insufficientActionReason.Contains("행동 2") &&
                    !GuardianRules.PreviewKingdomAttack(state, 0, sourceIndex, nearIndex).Success &&
                    !GuardianRules.AttackKingdom(state, 0, sourceIndex, nearIndex).Success &&
                    JsonUtility.ToJson(state) == insufficientActionState,
                "A kingdom attack started or mutated state with fewer than two actions.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[nearIndex].RoadOwnerId = 1;
            state.Tiles[nearIndex].Region = RegionType.Outer;
            KingdomAttackResult loss = GuardianRules.AttackKingdom(state, 0, sourceIndex,
                nearIndex);
            Require(!loss.AttackersWon && loss.AttackerCasualties.Sum(item => item.Count) == 1 &&
                    human.Units.Count == 0 && opponent.Units.Sum(item => item.Count) == 1,
                "Deterministic defender counterattack casualties were incorrect.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Archer, 1));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[nearIndex].RoadOwnerId = 1;
            state.Tiles[nearIndex].Region = RegionType.Outer;
            KingdomAttackResult mutualDestruction = GuardianRules.AttackKingdom(state, 0,
                sourceIndex, nearIndex);
            Require(mutualDestruction.AttackersWon &&
                    mutualDestruction.SurvivingAttackerCount == 0 &&
                    !mutualDestruction.AttackersAdvanced &&
                    !mutualDestruction.TerritoryCaptured && human.Units.Count == 0 &&
                    opponent.Units.Count == 0 && state.Tiles[nearIndex].RoadOwnerId == 1,
                "An attacker-favored mutual destruction incorrectly captured the territory.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[nearIndex].Region = RegionType.Outer;
            KingdomAttackResult neutralAdvance = GuardianRules.AttackKingdom(state, 0,
                sourceIndex, nearIndex);
            TileVisualData neutralArmyVisual = controller.GetTileVisual(nearIndex);
            Require(neutralAdvance.AttackersWon && neutralAdvance.AttackersAdvanced &&
                    !neutralAdvance.TerritoryCaptured &&
                    GuardianRules.GetTerritoryOwnerId(state, state.Tiles[nearIndex]) < 0 &&
                    human.Units.Single().Coord == state.Tiles[nearIndex].Coord &&
                    !neutralArmyVisual.HasOwner && neutralArmyVisual.HasUnitOwner &&
                    neutralArmyVisual.UnitOwnerId == 0,
                "Winning against an army on neutral land did not advance without capturing territory.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[nearIndex].RoadOwnerId = 1;
            state.Tiles[nearIndex].Region = RegionType.Developed;
            KingdomAttackResult canonicalFailure = GuardianRules.AttackKingdom(state, 0,
                sourceIndex, nearIndex);
            Require(!canonicalFailure.AttackersWon && human.Units.Count == 1 &&
                    human.Units[0].Type == UnitType.Militia && human.Units[0].Count == 1 &&
                    human.Units[0].Coord == state.Tiles[sourceIndex].Coord,
                "Failed battle survivors were not merged into deterministic stacks.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 2));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Archer, 1));
            opponent.Units.Add(new UnitStack(1, state.Tiles[nearIndex].Coord,
                UnitType.Archer, 1));
            state.Tiles[nearIndex].RoadOwnerId = 1;
            state.Tiles[nearIndex].Region = RegionType.Outer;
            KingdomAttackResult orderedPreview = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, nearIndex);
            human.Units.Reverse();
            opponent.Units.Reverse();
            KingdomAttackResult shuffledPreview = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, nearIndex);
            Require(KingdomAttackSignature(orderedPreview) ==
                    KingdomAttackSignature(shuffledPreview),
                "Battle preview depended on serialized stack order.");
            KingdomAttackResult win = GuardianRules.AttackKingdom(state, 0, sourceIndex,
                nearIndex);
            Require(win.AttackersWon && win.AttackersAdvanced && win.TerritoryCaptured &&
                    win.AttackerCasualties.Sum(item => item.Count) == 2 &&
                    win.DefenderCasualties.Sum(item => item.Count) == 2 &&
                    human.Units.Count == 1 && human.Units[0].Count == 1 &&
                    human.Units[0].Coord == state.Tiles[nearIndex].Coord &&
                    opponent.Units.Count == 0 && state.Tiles[nearIndex].RoadOwnerId == 0,
                "Winning battle damage, advance, capture, or canonical merge was incorrect.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            TileState defendedTarget = state.Tiles[nearIndex];
            defendedTarget.RoadOwnerId = 1;
            defendedTarget.Structure = StructureType.Fortress;
            defendedTarget.StructureOwnerId = 1;
            defendedTarget.Region = RegionType.Outer;
            KingdomAttackResult outerFortress = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, nearIndex);
            defendedTarget.Region = RegionType.Developed;
            KingdomAttackResult developedFortress = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, nearIndex);
            Require(GuardianRules.GetTerrainDefenseBonus(defendedTarget, state.Config) == 1 &&
                    outerFortress.StructureDefenseBonus == 4 && outerFortress.DefensePower == 4 &&
                    outerFortress.AttackersWon && developedFortress.DefensePower == 5 &&
                    !developedFortress.AttackersWon,
                "Fortress or terrain passive defense did not use exact 4/0/1 bonuses.");
            defendedTarget.Region = RegionType.Central;
            Require(GuardianRules.GetTerrainDefenseBonus(defendedTarget, state.Config) == 2,
                "Central terrain defense was not two.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            TileState conflictTarget = state.Tiles[nearIndex];
            conflictTarget.RoadOwnerId = 1;
            conflictTarget.Structure = StructureType.City;
            conflictTarget.StructureOwnerId = 2;
            conflictTarget.Region = RegionType.Outer;
            conflictTarget.ProductionDisabledRoundsRemaining = 2;
            int prestigeBeforeCapture = human.Prestige;
            third.Prestige = 7;
            int previousOwnerPrestigeBeforeCapture = third.Prestige;
            int expectedPrestigeTransfer = GuardianRules.GetStructurePrestigeValue(
                StructureType.City, state.Config);
            KingdomAttackResult canonicalCapture = GuardianRules.AttackKingdom(state, 0,
                sourceIndex, nearIndex);
            Require(canonicalCapture.DefendingTerritoryOwnerId == 2 &&
                    conflictTarget.RoadOwnerId == 0 && conflictTarget.StructureOwnerId == 0 &&
                    conflictTarget.ProductionDisabledRoundsRemaining == 2 &&
                    canonicalCapture.PrestigeTransferred == expectedPrestigeTransfer &&
                    human.Prestige == prestigeBeforeCapture + expectedPrestigeTransfer &&
                    third.Prestige == previousOwnerPrestigeBeforeCapture -
                        expectedPrestigeTransfer &&
                    canonicalCapture.AttackerPrestigeAfter == human.Prestige &&
                    canonicalCapture.DefenderPrestigeAfter == third.Prestige,
                "Canonical structure ownership, blockade preservation, or captured-city prestige transfer failed.");

            VerifyControllerAttackLifecycle(controller, sourceIndex, nearIndex, farIndex);
            VerifyAiKingdomActions(controller, sourceIndex, nearIndex, farIndex);
        }

        private static void VerifySelectedKingdomAttackCommitment(
            GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();
            GameState state = controller.State;
            ResetPvPBoard(state);
            PlayerState human = state.FindPlayer(0);
            int sourceIndex = FindTileIndex(state, new HexCoord(-2, 1));
            int targetIndex = FindTileIndex(state, new HexCoord(-1, 1));
            Require(sourceIndex >= 0 && targetIndex >= 0,
                "Selected-attack fixture coordinates were missing.");
            HexCoord sourceCoord = state.Tiles[sourceIndex].Coord;
            HexCoord targetCoord = state.Tiles[targetIndex].Coord;
            human.Units = new List<UnitStack>
            {
                new UnitStack(0, sourceCoord, UnitType.Militia, 3),
                new UnitStack(0, sourceCoord, UnitType.Archer, 2),
                new UnitStack(0, sourceCoord, UnitType.Knight, 2),
            };
            state.Tiles[targetIndex].RoadOwnerId = 1;
            state.Tiles[targetIndex].Region = RegionType.Outer;
            human.ActionsRemaining = GuardianRules.KingdomAttackActionCost;
            var selection = new KingdomAttackSelection
            {
                MilitiaCount = 1,
                ArcherCount = 1,
                KnightCount = 1,
            };
            KingdomAttackResult preview = GuardianRules.PreviewKingdomAttack(state, 0,
                sourceIndex, targetIndex, selection);
            Require(preview.Success && preview.AttackerCommitments.Count == 3 &&
                    preview.AttackerCommitments.All(commitment => commitment.Count == 1) &&
                    preview.AttackerCommitments.Single(commitment =>
                        commitment.UnitType == UnitType.Archer).IsRangedSupport &&
                    !preview.AttackerCommitments.Single(commitment =>
                        commitment.UnitType == UnitType.Archer).CanAdvanceOnVictory &&
                    preview.AttackerCommitments.Where(commitment =>
                            commitment.UnitType != UnitType.Archer)
                        .All(commitment => commitment.CanAdvanceOnVictory),
                "A range-one selected attack did not commit exactly one of each unit type.");
            string stateBeforeInvalidSelection = JsonUtility.ToJson(state);
            Require(!GuardianRules.PreviewKingdomAttack(state, 0, sourceIndex, targetIndex,
                        new KingdomAttackSelection { MilitiaCount = 4 }).Success &&
                    !GuardianRules.PreviewKingdomAttack(state, 0, sourceIndex, targetIndex,
                        new KingdomAttackSelection()).Success &&
                    JsonUtility.ToJson(state) == stateBeforeInvalidSelection,
                "An empty/oversized attack selection was accepted or mutated state.");

            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
            Require(controller.AwaitingAttackTarget &&
                    controller.GetPendingAttackAvailableCount(UnitType.Militia) == 3 &&
                    controller.GetPendingAttackAvailableCount(UnitType.Archer) == 2 &&
                    controller.GetPendingAttackAvailableCount(UnitType.Knight) == 2 &&
                    controller.TrySetPendingAttackSelection(1, 1, 1,
                        out string selectionFailure) &&
                    string.IsNullOrEmpty(selectionFailure) &&
                    controller.PendingAttackUnitCount == 3,
                "Controller attack selection did not expose or accept exact available counts.");
            KingdomAttackResult controllerPreview = controller.GetPendingAttackPreview(
                targetIndex);
            Require(controllerPreview.Success &&
                    controllerPreview.AttackerCommitments.All(item => item.Count == 1),
                "Controller pending-attack preview ignored the selected counts.");
            Require(controller.ConfirmPendingAttack(targetIndex) &&
                    !controller.AwaitingAttackTarget &&
                    human.ActionsRemaining == 0 &&
                    human.Units.Single(stack => stack.Coord == sourceCoord &&
                        stack.Type == UnitType.Militia).Count == 2 &&
                    human.Units.Single(stack => stack.Coord == sourceCoord &&
                        stack.Type == UnitType.Archer).Count == 2 &&
                    human.Units.Single(stack => stack.Coord == sourceCoord &&
                        stack.Type == UnitType.Knight).Count == 1 &&
                    human.Units.Where(stack => stack.Coord == targetCoord)
                        .Sum(stack => stack.Count) == 2,
                "Selected attack moved the entire source army instead of leaving uncommitted defenders.");

            ResetPvPBoard(state);
            human.Units = new List<UnitStack>
            {
                new UnitStack(0, sourceCoord, UnitType.Archer, 2),
            };
            state.Tiles[targetIndex].RoadOwnerId = 1;
            human.ActionsRemaining = GuardianRules.KingdomAttackActionCost;
            KingdomAttackResult ranged = GuardianRules.AttackKingdom(state, 0,
                sourceIndex, targetIndex, new KingdomAttackSelection { ArcherCount = 1 });
            Require(ranged.Success && ranged.AttackersWon && ranged.RangedAttackPower == 3 &&
                    !ranged.AttackersAdvanced && !ranged.TerritoryCaptured &&
                    human.Units.Single(stack => stack.Coord == sourceCoord &&
                        stack.Type == UnitType.Archer).Count == 2 &&
                    human.Units.All(stack => stack.Coord != targetCoord) &&
                    state.Tiles[targetIndex].RoadOwnerId == 1,
                "A range-one Archer support attack advanced or captured territory.");

            ResetPvPBoard(state);
            int distanceTwoIndex = FindTileIndex(state, new HexCoord(0, 1));
            human.Units = new List<UnitStack>
            {
                new UnitStack(0, sourceCoord, UnitType.Archer, 2),
            };
            state.Tiles[distanceTwoIndex].RoadOwnerId = 1;
            human.ActionsRemaining = GuardianRules.KingdomAttackActionCost;
            KingdomAttackResult rangedOnly = GuardianRules.AttackKingdom(state, 0,
                sourceIndex, distanceTwoIndex,
                new KingdomAttackSelection { ArcherCount = 1 });
            Require(rangedOnly.Success && rangedOnly.RangedAttackPower == 3 &&
                    !rangedOnly.AttackersAdvanced && !rangedOnly.TerritoryCaptured &&
                    human.Units.Single(stack => stack.Type == UnitType.Archer).Coord ==
                        sourceCoord &&
                    human.Units.Single(stack => stack.Type == UnitType.Archer).Count == 2 &&
                    state.Tiles[distanceTwoIndex].RoadOwnerId == 1,
                "A distance-two Archer support attack advanced or captured territory.");
        }

        private static void VerifyControllerAttackLifecycle(GuardianGameController controller,
            int sourceIndex, int targetIndex, int neutralIndex)
        {
            GameState state = controller.State;
            ResetPvPBoard(state);
            PlayerState human = state.FindPlayer(0);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[targetIndex].RoadOwnerId = 1;
            state.Tiles[targetIndex].Region = RegionType.Outer;
            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
            GuardianCliGameOperationResult pendingSnapshot = GuardianCliCommands.Snapshot(
                controller, "pvp_pending", true, string.Empty);
            Require(controller.AwaitingAttackTarget &&
                    controller.AttackSourceTileIndex == sourceIndex &&
                    controller.ValidAttackTargetIndices.Contains(targetIndex) &&
                    controller.GetTileVisual(targetIndex).IsPathHint &&
                    pendingSnapshot.AwaitingAttackTarget &&
                    pendingSnapshot.KingdomAttackActionCost == 2 &&
                    pendingSnapshot.AttackSourceTileIndex == sourceIndex &&
                    pendingSnapshot.ValidAttackTargetIndices.Contains(targetIndex),
                "Controller did not expose the pending attack source and valid targets.");
            int actionsBeforeInvalid = human.ActionsRemaining;
            controller.SelectTile(neutralIndex);
            Require(controller.AwaitingAttackTarget &&
                    human.ActionsRemaining == actionsBeforeInvalid,
                "An invalid attack target consumed or cancelled the pending action.");
            controller.CancelAttack();
            Require(!controller.AwaitingAttackTarget &&
                    human.ActionsRemaining == actionsBeforeInvalid,
                "Attack cancellation consumed an action.");

            human.ActionsRemaining = 1;
            controller.SelectTile(sourceIndex);
            Require(!controller.CanAttackFromSelectedTile &&
                    !GuardianCliCommands.Snapshot(controller, "pvp_attack_cost", true,
                        string.Empty).CanAttackFromSelectedTile,
                "Controller or CLI exposed an attack source with fewer than two actions.");
            controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
            Require(!controller.AwaitingAttackTarget &&
                    human.ActionsRemaining == 1,
                "Controller entered attack targeting or consumed the final single action.");
            human.ActionsRemaining = actionsBeforeInvalid;

            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
            int prestigeBefore = human.Prestige;
            controller.SelectTile(targetIndex);
            TileVisualData visual = controller.GetTileVisual(targetIndex);
            GuardianCliGameOperationResult snapshot = GuardianCliCommands.Snapshot(controller,
                "pvp_smoke", true, string.Empty);
            Require(!controller.AwaitingAttackTarget && human.ActionsRemaining ==
                        actionsBeforeInvalid - GuardianRules.KingdomAttackActionCost &&
                    controller.LastAttackResult != null &&
                    state.Tiles[targetIndex].RoadOwnerId == 0 && human.Prestige == prestigeBefore &&
                    visual.TerritoryOwnerId == 0 && visual.UnitOwnerId == 0 &&
                    visual.HasUnitOwner && visual.UnitOwnerColor == visual.OwnerColor &&
                    visual.KnightCount == 1 && visual.UnitAttackPower == 5 &&
                    snapshot.LastAttackResult != null &&
                    snapshot.TileProduction[targetIndex].TerritoryOwnerId == 0 &&
                    snapshot.TileProduction[targetIndex].UnitOwnerId == 0 &&
                    snapshot.TileProduction[targetIndex].KnightCount == 1,
                "Controller/visual/CLI attack result state diverged.");
            Dictionary<int, int> roadHighWater = GetPrivateField<Dictionary<int, int>>(
                controller, "highestRoadCountByPlayer");
            Require(roadHighWater[0] == state.Tiles.Count(tile => tile.RoadOwnerId == 0),
                "Captured roads did not synchronize the no-prestige high-water mark.");

            VerifyPendingAttackResume(controller, sourceIndex, targetIndex);

            state = controller.State;
            human = state.FindPlayer(0);
            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 2));
            human.Units.Add(new UnitStack(0, state.Tiles[neutralIndex].Coord,
                UnitType.Knight, 4));
            controller.SelectTile(sourceIndex);
            Require(controller.CanMoveFromSelectedTile &&
                    GuardianCliCommands.Snapshot(controller, "pvp_move_ready", true,
                        string.Empty).CanMoveFromSelectedTile,
                "Controller or CLI did not expose a valid normal move source.");
            controller.ExecuteCommand(PrototypeCommand.MoveUnits);
            Require(controller.TrySetPendingMoveSelection(0, 0, 2,
                    out string partialKnightFailure),
                "Duplicate-stack partial selection failed: " + partialKnightFailure);
            GuardianCliGameOperationResult partialMoveSnapshot = GuardianCliCommands.Snapshot(
                controller, "pvp_partial_move", true, string.Empty);
            Require(partialMoveSnapshot.PendingMoveKnightCount == 2 &&
                    partialMoveSnapshot.PendingMoveUnitCount == 2 &&
                    partialMoveSnapshot.AvailableMoveKnightCount == 3,
                "CLI did not expose pending partial-move selection and availability.");
            controller.SelectTile(neutralIndex);
            Require(human.Units.Count == 2 &&
                    human.Units.Single(stack => stack.Coord == state.Tiles[sourceIndex].Coord &&
                                                stack.Type == UnitType.Knight).Count == 1 &&
                    human.Units.Single(stack => stack.Coord == state.Tiles[neutralIndex].Coord &&
                                                stack.Type == UnitType.Knight).Count == 6,
                "Partial movement did not preserve the source remainder or merge destination stacks.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            foreach (TileState tile in state.Tiles.Where((tile, index) =>
                         index != sourceIndex))
            {
                tile.RoadOwnerId = 1;
            }
            controller.SelectTile(sourceIndex);
            int actionsBeforeBlockedMove = human.ActionsRemaining;
            Require(!controller.CanMoveFromSelectedTile,
                "A fully surrounded army exposed a normal move destination.");
            controller.ExecuteCommand(PrototypeCommand.MoveUnits);
            Require(!controller.AwaitingMoveDestination &&
                    human.ActionsRemaining == actionsBeforeBlockedMove,
                "A fully surrounded army entered a dead pending-move state.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[targetIndex].RoadOwnerId = 1;
            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
            state.FindPlayer(1).ActionsRemaining = 0;
            state.FindPlayer(2).ActionsRemaining = 0;
            state.ActionTimeRemainingSeconds = 0.1f;
            controller.SetActionTimerPaused(false);
            InvokePrivate<object>(controller, "OnApplicationFocus", true);
            InvokePrivate<object>(controller, "OnApplicationPause", false);
            SetPrivateField(controller, "phaseAdvanceSuppressedFrame", Time.frameCount - 1);
            controller.TickActionTimer(1f);
            Require(state.Phase == GamePhase.RoundEnd && !controller.AwaitingAttackTarget &&
                    controller.AttackSourceTileIndex == -1,
                "Action timeout did not cancel a pending attack and settle once.");

            ResetPvPBoard(state);
            human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[sourceIndex].RoadOwnerId = -1;
            human.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            controller.SelectTile(sourceIndex);
            controller.ExecuteCommand(PrototypeCommand.BuildRoad);
            Require(state.Tiles[sourceIndex].RoadOwnerId == 0,
                "A territoryless player could not seed a comeback road under its neutral army.");

            VerifyHostileArmyBlocksRoadAndResumes(controller, sourceIndex, targetIndex);
        }

        private static void VerifyTileDetailDataContract(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            ResetPvPBoard(state);
            PlayerState human = state.FindPlayer(0);
            PlayerState opponent = state.FindPlayer(1);
            Require(human != null && opponent != null,
                "Tile-detail fixture requires human and opponent players.");

            int sourceIndex = -1;
            int targetIndex = -1;
            for (int i = 0; i < state.Tiles.Count && sourceIndex < 0; i++)
            {
                TileState sourceCandidate = state.Tiles[i];
                if (sourceCandidate == null || sourceCandidate.IsCapital ||
                    !sourceCandidate.HasResource) continue;
                for (int j = 0; j < state.Tiles.Count; j++)
                {
                    TileState targetCandidate = state.Tiles[j];
                    if (j == i || targetCandidate == null || targetCandidate.IsCapital ||
                        !targetCandidate.HasResource ||
                        GuardianRules.Distance(sourceCandidate.Coord,
                            targetCandidate.Coord) != 1) continue;
                    sourceIndex = i;
                    targetIndex = j;
                    break;
                }
            }
            Require(sourceIndex >= 0 && targetIndex >= 0,
                "Tile-detail fixture could not find adjacent resource tiles.");

            TileState source = state.Tiles[sourceIndex];
            TileState target = state.Tiles[targetIndex];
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
            target.ProductionDisabledRoundsRemaining = 2;
            opponent.Units.Add(new UnitStack(opponent.PlayerId, target.Coord,
                UnitType.Militia, 1));
            opponent.Units.Add(new UnitStack(opponent.PlayerId, target.Coord,
                UnitType.Archer, 2));
            opponent.Units.Add(new UnitStack(opponent.PlayerId, target.Coord,
                UnitType.Knight, 1));

            controller.SelectTile(sourceIndex);
            TileVisualData sourceVisual = controller.GetTileVisual(sourceIndex);
            TileVisualData targetVisual = controller.GetTileVisual(targetIndex);
            UnitStats militiaStats = GuardianRules.GetUnitStats(UnitType.Militia,
                state.Config);
            UnitStats archerStats = GuardianRules.GetUnitStats(UnitType.Archer, state.Config);
            UnitStats knightStats = GuardianRules.GetUnitStats(UnitType.Knight, state.Config);
            int expectedSourceUnitAttack = militiaStats.Attack * 2 + archerStats.Attack +
                                           knightStats.Attack;
            int expectedSourceUnitDefense = militiaStats.Defense * 2 + archerStats.Defense +
                                            knightStats.Defense;
            int expectedSourceStructureDefense = GuardianRules.GetStructureDefenseBonus(source);
            int expectedSourceTerrainDefense = GuardianRules.GetTerrainDefenseBonus(source,
                state.Config);
            Require(sourceVisual.CoordQ == source.Coord.Q &&
                    sourceVisual.CoordR == source.Coord.R &&
                    sourceVisual.CoordinateLabel == source.Coord.ToString() &&
                    sourceVisual.RegionType == source.Region &&
                    !string.IsNullOrEmpty(sourceVisual.RegionName) &&
                    sourceVisual.IsCapital == source.IsCapital &&
                    sourceVisual.ResourceName == controller.GetResourceName(source.Resource) &&
                    sourceVisual.TerritoryOwnerId == human.PlayerId &&
                    sourceVisual.TerritoryOwnerName == human.DisplayName &&
                    sourceVisual.RoadOwnerId == human.PlayerId && sourceVisual.HasRoad &&
                    sourceVisual.RoadOwnerName == human.DisplayName &&
                    sourceVisual.StructureType == StructureType.City &&
                    sourceVisual.StructureOwnerId == human.PlayerId &&
                    sourceVisual.StructureOwnerName == human.DisplayName &&
                    sourceVisual.StructureName == "도시" &&
                    sourceVisual.UnitOwnerId == human.PlayerId &&
                    sourceVisual.UnitOwnerName == human.DisplayName &&
                    sourceVisual.MilitiaCount == 2 && sourceVisual.ArcherCount == 1 &&
                    sourceVisual.KnightCount == 1 &&
                    sourceVisual.MilitiaAttackPower == militiaStats.Attack * 2 &&
                    sourceVisual.MilitiaDefensePower == militiaStats.Defense * 2 &&
                    sourceVisual.ArcherAttackPower == archerStats.Attack &&
                    sourceVisual.ArcherDefensePower == archerStats.Defense &&
                    sourceVisual.KnightAttackPower == knightStats.Attack &&
                    sourceVisual.KnightDefensePower == knightStats.Defense &&
                    sourceVisual.UnitAttackPower == expectedSourceUnitAttack &&
                    sourceVisual.UnitDefensePower == expectedSourceUnitDefense &&
                    sourceVisual.StructureDefensePower == expectedSourceStructureDefense &&
                    sourceVisual.TerrainDefensePower == expectedSourceTerrainDefense &&
                    sourceVisual.TotalDefensePower == expectedSourceUnitDefense +
                        expectedSourceStructureDefense + expectedSourceTerrainDefense &&
                    sourceVisual.CanMoveFrom && sourceVisual.CanAttackFrom &&
                    !sourceVisual.IsMoveDestination && !sourceVisual.IsAttackTarget,
                "TileVisualData did not expose complete owner, geography, force, defense, or interaction details.");
            Require(targetVisual.StructureType == StructureType.Fortress &&
                    targetVisual.StructureName == "요새" &&
                    targetVisual.StructureDefensePower == 4 &&
                    targetVisual.IsProductionBlocked &&
                    targetVisual.ProductionBlocksRemaining == 2 &&
                    targetVisual.CurrentProductionAmount == 0 &&
                    targetVisual.UnitOwnerName == opponent.DisplayName &&
                    !targetVisual.IsMercenaryTarget,
                "Enemy fortress/blockade detail fields were not exposed consistently.");

            controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
            sourceVisual = controller.GetTileVisual(sourceIndex);
            targetVisual = controller.GetTileVisual(targetIndex);
            Require(controller.AwaitingAttackTarget && !sourceVisual.CanMoveFrom &&
                    !sourceVisual.CanAttackFrom && !targetVisual.IsMercenaryTarget &&
                    targetVisual.IsAttackTarget && targetVisual.IsPathHint,
                "Pending-attack interaction detail flags were not mutually exclusive.");
            GuardianCliGameOperationResult snapshot = GuardianCliCommands.Snapshot(controller,
                "tile_detail_contract", true, string.Empty);
            GuardianCliTileProduction sourceCli = snapshot.TileProduction[sourceIndex];
            GuardianCliTileProduction targetCli = snapshot.TileProduction[targetIndex];
            Require(sourceCli.CoordinateLabel == sourceVisual.CoordinateLabel &&
                    sourceCli.RegionType == sourceVisual.RegionType.ToString() &&
                    sourceCli.RegionName == sourceVisual.RegionName &&
                    sourceCli.ResourceName == sourceVisual.ResourceName &&
                    sourceCli.TerritoryOwnerName == human.DisplayName &&
                    sourceCli.RoadOwnerId == human.PlayerId && sourceCli.HasRoad &&
                    sourceCli.StructureType == StructureType.City.ToString() &&
                    sourceCli.StructureOwnerName == human.DisplayName &&
                    sourceCli.UnitOwnerName == human.DisplayName &&
                    sourceCli.MilitiaCount == 2 && sourceCli.ArcherCount == 1 &&
                    sourceCli.KnightCount == 1 &&
                    sourceCli.UnitAttackPower == expectedSourceUnitAttack &&
                    sourceCli.UnitDefensePower == expectedSourceUnitDefense &&
                    sourceCli.StructureDefensePower == expectedSourceStructureDefense &&
                    sourceCli.TerrainDefensePower == expectedSourceTerrainDefense &&
                    sourceCli.TotalDefensePower == sourceVisual.TotalDefensePower &&
                    targetCli.IsProductionBlocked && targetCli.IsAttackTarget &&
                    targetCli.StructureName == "요새" &&
                    targetCli.ProductionBlocksRemaining == 2,
                "CLI snapshot drifted from the complete tile-detail contract.");
            controller.CancelAttack();
        }

        private static void VerifyHostileArmyBlocksRoadAndResumes(
            GuardianGameController controller, int networkIndex, int targetIndex)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianHostileRoad-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "hostile-road.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            try
            {
                Directory.CreateDirectory(testDirectory);
                GameState state = controller.State;
                ResetPvPBoard(state);
                PlayerState human = state.FindPlayer(0);
                PlayerState ai = state.FindPlayer(1);
                state.Tiles[networkIndex].RoadOwnerId = 0;
                ai.Units.Add(new UnitStack(1, state.Tiles[targetIndex].Coord,
                    UnitType.Militia, 1));
                controller.SelectTile(targetIndex);
                ResourceWallet resourcesBefore = human.Resources.Copy();
                int actionsBefore = human.ActionsRemaining;
                controller.ExecuteCommand(PrototypeCommand.BuildRoad);
                Require(state.Tiles[targetIndex].RoadOwnerId < 0 &&
                        human.ActionsRemaining == actionsBefore &&
                        human.Resources.Equals(resourcesBefore),
                    "Human road construction bypassed a hostile neutral garrison.");

                ResetPvPBoard(state);
                state.Tiles[networkIndex].RoadOwnerId = 1;
                human.Units.Add(new UnitStack(0, state.Tiles[targetIndex].Coord,
                    UnitType.Militia, 1));
                ResourceWallet aiResourcesBefore = ai.Resources.Copy();
                int aiActionsBefore = ai.ActionsRemaining;
                Require(!InvokePrivate<bool>(controller, "TryBuildRoad", ai, targetIndex,
                            false) && state.Tiles[targetIndex].RoadOwnerId < 0 &&
                        ai.ActionsRemaining == aiActionsBefore &&
                        ai.Resources.Equals(aiResourcesBefore),
                    "AI road construction bypassed a hostile neutral garrison.");

                ResetPvPBoard(state);
                int[] adjacentCandidates = state.Tiles
                    .Select((tile, index) => new { Tile = tile, Index = index })
                    .Where(item => !item.Tile.IsCapital && item.Index != networkIndex &&
                                   GuardianRules.Distance(item.Tile.Coord,
                                       state.Tiles[networkIndex].Coord) == 1)
                    .Select(item => item.Index)
                    .OrderBy(index => index)
                    .Take(2)
                    .ToArray();
                Require(adjacentCandidates.Length == 2,
                    "AI hostile-road fixture lacks two adjacent candidates.");
                int hostileCandidate = adjacentCandidates[0];
                int safeCandidate = adjacentCandidates[1];
                state.Tiles[networkIndex].RoadOwnerId = 1;
                human.Units.Add(new UnitStack(0, state.Tiles[hostileCandidate].Coord,
                    UnitType.Militia, 1));
                for (int index = 0; index < state.Tiles.Count; index++)
                {
                    if (index == networkIndex || index == hostileCandidate ||
                        index == safeCandidate || state.Tiles[index].IsCapital)
                    {
                        continue;
                    }
                    state.Tiles[index].RoadOwnerId = 2;
                }
                ai.Resources = new ResourceWallet(2, 0, 1, 0, 0);
                ai.ActionsRemaining = 2;
                Require(InvokePrivate<bool>(controller, "TryAiAction", ai) &&
                        state.Tiles[hostileCandidate].RoadOwnerId < 0 &&
                        state.Tiles[safeCandidate].RoadOwnerId == 1 &&
                        ai.ActionsRemaining == 1,
                    "AI stopped at an earlier hostile road candidate instead of choosing the later safe tile.");

                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                InvokePrivate<object>(controller, "SaveGame");
                controller.ReturnToMenu();
                controller.ResumeGame();
                state = controller.State;
                Require(controller.HasGame && state.Phase == GamePhase.Action &&
                        state.Tiles[hostileCandidate].RoadOwnerId < 0 &&
                        state.FindPlayer(0).Units.Any(stack => stack.Count == 1 &&
                            stack.Coord == state.Tiles[hostileCandidate].Coord) &&
                        HasCanonicalPvPUnits(state),
                    "A rejected road-under-hostile state did not remain valid across save/resume.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyPendingAttackResume(GuardianGameController controller,
            int sourceIndex, int targetIndex)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianPendingAttack-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "pending-attack.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            try
            {
                Directory.CreateDirectory(testDirectory);
                GameState state = controller.State;
                ResetPvPBoard(state);
                PlayerState human = state.FindPlayer(0);
                human.Units.Add(new UnitStack(0, state.Tiles[sourceIndex].Coord,
                    UnitType.Knight, 1));
                state.Tiles[targetIndex].RoadOwnerId = 1;
                state.ActionTimeRemainingSeconds = 31f;
                controller.SelectTile(sourceIndex);
                controller.ExecuteCommand(PrototypeCommand.AttackKingdom);
                Require(controller.AwaitingAttackTarget,
                    "Pending-attack resume fixture did not enter target mode.");
                int actionsBefore = human.ActionsRemaining;
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                InvokePrivate<object>(controller, "SaveGame");
                controller.ReturnToMenu();
                controller.ResumeGame();
                Require(controller.HasGame && controller.State.Phase == GamePhase.Action &&
                        !controller.AwaitingAttackTarget &&
                        controller.AttackSourceTileIndex == -1 &&
                        controller.State.FindPlayer(0).ActionsRemaining == actionsBefore &&
                        Mathf.Approximately(controller.ActionTimeRemainingSeconds, 31f),
                    "Resume did not cancel pending attack while preserving its action and timer.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyAiKingdomActions(GuardianGameController controller,
            int sourceIndex, int targetIndex, int farIndex)
        {
            GameState state = controller.State;
            ResetPvPBoard(state);
            PlayerState human = state.FindPlayer(0);
            PlayerState ai = state.FindPlayer(1);
            ai.Units.Add(new UnitStack(1, state.Tiles[sourceIndex].Coord,
                UnitType.Knight, 1));
            state.Tiles[sourceIndex].RoadOwnerId = 1;
            state.Tiles[targetIndex].RoadOwnerId = 0;
            state.Tiles[targetIndex].Region = RegionType.Outer;
            ai.ActionsRemaining = 1;
            Require(!InvokePrivate<bool>(controller, "TryAiKingdomAttack", ai) &&
                    ai.ActionsRemaining == 1 &&
                    state.Tiles[targetIndex].RoadOwnerId == 0,
                "AI attacked with fewer than two actions.");
            ai.ActionsRemaining = 2;
            Require(InvokePrivate<bool>(controller, "TryAiKingdomAttack", ai) &&
                    ai.ActionsRemaining == 0 && state.Tiles[targetIndex].RoadOwnerId == 1,
                "AI did not prioritize a productive adjacent kingdom attack.");

            ResetPvPBoard(state);
            ai.Units.Add(new UnitStack(1, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[sourceIndex].RoadOwnerId = 1;
            state.Tiles[targetIndex].RoadOwnerId = 0;
            state.Tiles[targetIndex].Structure = StructureType.Fortress;
            state.Tiles[targetIndex].StructureOwnerId = 0;
            state.Tiles[targetIndex].Region = RegionType.Outer;
            ai.ActionsRemaining = 2;
            Require(!InvokePrivate<bool>(controller, "TryAiKingdomAttack", ai) &&
                    ai.ActionsRemaining == 2,
                "AI spent an action on a battle with no win or projected casualty.");

            ResetPvPBoard(state);
            ai.Units.Add(new UnitStack(1, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[sourceIndex].RoadOwnerId = 1;
            state.Tiles[farIndex].RoadOwnerId = 0;
            ai.ActionsRemaining = 1;
            int oldDistance = GuardianRules.Distance(state.Tiles[sourceIndex].Coord,
                state.Tiles[farIndex].Coord);
            Require(InvokePrivate<bool>(controller, "TryAiMoveTowardHostile", ai) &&
                    ai.ActionsRemaining == 0 &&
                    ai.Units.All(stack => GuardianRules.Distance(stack.Coord,
                        state.Tiles[farIndex].Coord) < oldDistance),
                "AI did not move one legal step toward a hostile kingdom.");

            ResetPvPBoard(state);
            ai.Units.Add(new UnitStack(1, state.Tiles[sourceIndex].Coord,
                UnitType.Militia, 1));
            state.Tiles[sourceIndex].RoadOwnerId = -1;
            ai.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            ai.ActionsRemaining = 1;
            Require(InvokePrivate<bool>(controller, "TryAiAction", ai) &&
                    state.Tiles[sourceIndex].RoadOwnerId == 1,
                "A territoryless AI could not seed a comeback road under its neutral army.");
        }

        private static void VerifyPvPUnitSaveMigration(GuardianGameController controller)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianPvPMigration-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "pvp-v4.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            try
            {
                Directory.CreateDirectory(testDirectory);
                StartAndConfirmGame(controller, 3);
                GameState state = controller.State;
                state.Phase = GamePhase.Action;
                state.ActionTimeRemainingSeconds = 23f;
                foreach (PlayerState player in state.Players)
                {
                    player.Units.Clear();
                    player.Resources.Food = 20 + player.PlayerId;
                }
                state.Config.MilitiaStats.FoodUpkeep = 9;
                state.Config.ArcherStats.FoodUpkeep = 8;
                state.Config.KnightStats.FoodUpkeep = 7;
                TileState playerOneHome = state.Tiles.First(tile =>
                    GuardianRules.GetTerritoryOwnerId(state, tile) == 1);
                TileState neutral = state.Tiles.First(tile =>
                    !tile.IsCapital && GuardianRules.GetTerritoryOwnerId(state, tile) < 0);
                state.FindPlayer(0).Units.Add(new UnitStack(0, playerOneHome.Coord,
                    UnitType.Militia, 1));
                state.FindPlayer(0).Units.Add(new UnitStack(0, playerOneHome.Coord,
                    UnitType.Militia, 2));
                state.FindPlayer(1).Units.Add(new UnitStack(1, neutral.Coord,
                    UnitType.Archer, 1));
                state.FindPlayer(2).Units.Add(new UnitStack(2, neutral.Coord,
                    UnitType.Knight, 1));
                int[] foodBefore = state.Players.Select(player => player.Resources.Food).ToArray();
                string legacyEnvelopeJson = "{\"SaveVersion\":4,\"State\":" +
                    JsonUtility.ToJson(state) + ",\"SelectedTileIndex\":-1," +
                    "\"NextInvaderId\":1,\"LastPlayerCount\":3," +
                    "\"Logs\":[\"keep-pvp-log\"],\"TradedPartnerIdsThisTradePhase\":[]," +
                    "\"HighestRoadCounts\":[]}";
                // Return while persistence is still suppressed, then place the crafted v4
                // envelope. Otherwise ReturnToMenu would overwrite the migration fixture with
                // a current save before ResumeGame reads it.
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                controller.ReturnToMenu();
                File.WriteAllText(testSavePath, legacyEnvelopeJson);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.ResumeGame();

                state = controller.State;
                Require(controller.HasGame && state.Phase == GamePhase.Action &&
                        !controller.AwaitingMoveDestination && !controller.AwaitingAttackTarget &&
                        Mathf.Approximately(state.ActionTimeRemainingSeconds, 23f) &&
                        state.Players.Select((player, index) =>
                            player.Resources.Food == foodBefore[index]).All(value => value) &&
                        state.Config.MilitiaStats.FoodUpkeep == 0 &&
                        state.Config.ArcherStats.FoodUpkeep == 0 &&
                        state.Config.KnightStats.FoodUpkeep == 0 &&
                        state.FindPlayer(0).GetUnitCount(UnitType.Militia) == 3 &&
                        HasCanonicalPvPUnits(state),
                    "v4 PvP migration did not relocate/merge units or preserve timer, food, and upkeep-zero state.");
                Require(controller.Logs.Contains("keep-pvp-log") &&
                        controller.Logs.Count(log => log.Contains("왕국 간 전투 규칙")) == 1,
                    "v4 PvP migration lost old logs or duplicated its notice.");
                string upgradedJson = File.ReadAllText(testSavePath);
                SaveVersionProbe probe = JsonUtility.FromJson<SaveVersionProbe>(upgradedJson);
                Require(probe != null && probe.SaveVersion == 8,
                    "v4 PvP migration was not atomically upgraded to v8.");
                string firstSignature = PvPUnitSignature(state);
                controller.ReturnToMenu();
                controller.ResumeGame();
                Require(PvPUnitSignature(controller.State) == firstSignature &&
                        controller.Logs.Count(log => log.Contains("왕국 간 전투 규칙")) == 1,
                    "A second v8 resume repeated PvP relocation or its migration notice.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyOwnedTileProduction(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            Require(state.ProductionNumber == 0 && state.Tiles.All(tile => tile.ProductionNumber == 0),
                "A new game still assigned production dice numbers.");
            string initialProductionLog = controller.Logs.FirstOrDefault(log =>
                log.Contains("영지 생산"));
            Require(!string.IsNullOrEmpty(initialProductionLog) &&
                    !initialProductionLog.Contains("주사위") &&
                    state.Players.All(player => initialProductionLog.Contains(player.DisplayName + ":")),
                "Production log did not provide no-dice, per-player resource summaries.");

            for (int index = 0; index < state.Tiles.Count; index++)
            {
                TileState tile = state.Tiles[index];
                tile.HasResource = false;
                tile.IsInvaderOccupied = false;
                tile.Structure = StructureType.None;
                tile.StructureOwnerId = -1;
                tile.RoadOwnerId = -1;
                // Legacy values must have no effect on territory production.
                tile.ProductionNumber = 2 + index % 11;
            }

            TileState[] tiles = state.Tiles
                .Where(tile => tile.Coord != new HexCoord(0, 0)).Take(11).ToArray();
            Require(tiles.Length == 11, "Production fixture could not find enough resource tiles.");
            ConfigureProductionTile(tiles[0], ResourceType.Wood, 0);
            ConfigureProductionTile(tiles[1], ResourceType.Knowledge, -1,
                StructureType.Settlement, 0);
            ConfigureProductionTile(tiles[2], ResourceType.Wood, -1,
                StructureType.Fortress, 0);
            ConfigureProductionTile(tiles[3], ResourceType.Food, -1,
                StructureType.City, 0);
            ConfigureProductionTile(tiles[4], ResourceType.Stone, 0,
                StructureType.City, 0);
            ConfigureProductionTile(tiles[5], ResourceType.Iron, -1,
                StructureType.City, 0, true);
            ConfigureProductionTile(tiles[6], ResourceType.Iron, 1);
            ConfigureProductionTile(tiles[7], ResourceType.Stone, -1,
                StructureType.Fortress, 1);
            ConfigureProductionTile(tiles[8], ResourceType.Food, -1,
                StructureType.Settlement, 2);
            // Malformed legacy conflict: a valid structure deterministically owns production.
            ConfigureProductionTile(tiles[9], ResourceType.Knowledge, 0,
                StructureType.City, 1);
            ConfigureProductionTile(tiles[10], ResourceType.Food);

            TileState center = state.Tiles.Single(tile => tile.Coord == new HexCoord(0, 0));
            center.HasResource = true;
            center.Resource = ResourceType.Wood;
            center.RoadOwnerId = 0;

            state.Threat = 0;
            ProductionResult noArgumentPreview = GuardianRules.PreviewProduction(state);
            ProductionResult legacyTwoPreview = GuardianRules.PreviewProduction(state, 2);
            ProductionResult legacyTwelvePreview = GuardianRules.PreviewProduction(state, 12);
            Require(noArgumentPreview.ProductionNumber == 0 &&
                    ProductionSignature(noArgumentPreview) == ProductionSignature(legacyTwoPreview) &&
                    ProductionSignature(noArgumentPreview) == ProductionSignature(legacyTwelvePreview),
                "Legacy production-number overloads still filtered owned resource tiles.");
            Require(noArgumentPreview.Grants.Count == 11 &&
                    noArgumentPreview.TotalProduced.Total == 18,
                "Owned-tile production produced an unexpected grant count or total.");
            RequireProductionGrant(noArgumentPreview, tiles[0], 0, ResourceType.Wood, 1,
                "Road-only tile");
            RequireProductionGrant(noArgumentPreview, tiles[1], 0, ResourceType.Knowledge, 1,
                "Settlement tile");
            RequireProductionGrant(noArgumentPreview, tiles[2], 0, ResourceType.Wood, 1,
                "Fortress tile");
            RequireProductionGrant(noArgumentPreview, tiles[3], 0, ResourceType.Food, 2,
                "City tile");
            RequireProductionGrant(noArgumentPreview, tiles[4], 0, ResourceType.Stone, 2,
                "Same-owner road and city tile");
            RequireProductionGrant(noArgumentPreview, tiles[5], 0, ResourceType.Iron, 2,
                "Legacy occupied city tile");
            RequireProductionGrant(noArgumentPreview, tiles[6], 1, ResourceType.Iron, 2,
                "Mining road tile");
            RequireProductionGrant(noArgumentPreview, tiles[7], 1, ResourceType.Stone, 2,
                "Mining fortress tile");
            RequireProductionGrant(noArgumentPreview, tiles[8], 2, ResourceType.Food, 2,
                "Agriculture settlement tile");
            RequireProductionGrant(noArgumentPreview, tiles[9], 1, ResourceType.Knowledge, 2,
                "Conflicting-owner city tile");
            RequireProductionGrant(noArgumentPreview, center, 0, ResourceType.Wood, 1,
                "Center resource tile");
            Require(noArgumentPreview.Grants.All(grant =>
                        grant.SourceTile != tiles[10].Coord),
                "An unowned resource tile produced resources.");
            Require(tiles.Take(10).All(tile =>
                        GuardianRules.GetTileProductionAmount(state, tile) ==
                        noArgumentPreview.Grants.Single(grant =>
                            grant.SourceTile == tile.Coord).Amount) &&
                    GuardianRules.GetTileProductionAmount(state, tiles[10]) == 0 &&
                    GuardianRules.GetTileProductionAmount(state, center) == 1 &&
                    GuardianRules.GetTileProductionAmount(null, tiles[0]) == 0 &&
                    GuardianRules.GetTileProductionAmount(state, null) == 0,
                "The O(1) tile-production API drifted from PreviewProduction.");

            int woodTileIndex = state.Tiles.IndexOf(tiles[0]);
            int cityFoodTileIndex = state.Tiles.IndexOf(tiles[3]);
            int miningTileIndex = state.Tiles.IndexOf(tiles[6]);
            int unownedFoodTileIndex = state.Tiles.IndexOf(tiles[10]);
            int centerIndex = state.Tiles.IndexOf(center);
            int nonResourceTileIndex = state.Tiles.FindIndex(tile =>
                tile != null && !tile.HasResource);
            Require(nonResourceTileIndex >= 0,
                "Production fixture could not find a non-resource tile.");
            TileVisualData woodVisual = controller.GetTileVisual(woodTileIndex);
            TileVisualData cityFoodVisual = controller.GetTileVisual(cityFoodTileIndex);
            TileVisualData miningVisual = controller.GetTileVisual(miningTileIndex);
            TileVisualData conflictVisual = controller.GetTileVisual(state.Tiles.IndexOf(tiles[9]));
            TileVisualData unownedFoodVisual = controller.GetTileVisual(unownedFoodTileIndex);
            TileVisualData centerVisual = controller.GetTileVisual(centerIndex);
            TileVisualData nonResourceVisual = controller.GetTileVisual(nonResourceTileIndex);
            Require(woodVisual.HasResource && woodVisual.ResourceType == ResourceType.Wood &&
                    woodVisual.CurrentProductionAmount == 1 &&
                    woodVisual.ProductionOwnerId == 0 &&
                    woodVisual.ProductionBlocksRemaining == 0 &&
                    woodVisual.ProductionLabel == "목재\n+1" &&
                    woodVisual.Label == woodVisual.ProductionLabel,
                "Road-only wood production was not exposed by TileVisualData.");
            Require(cityFoodVisual.HasResource &&
                    cityFoodVisual.ResourceType == ResourceType.Food &&
                    cityFoodVisual.CurrentProductionAmount == 2 &&
                    cityFoodVisual.ProductionOwnerId == 0 &&
                    cityFoodVisual.ProductionLabel == "식량\n+2",
                "City food production was not exposed by TileVisualData.");
            Require(miningVisual.HasResource && miningVisual.ResourceType == ResourceType.Iron &&
                    miningVisual.CurrentProductionAmount == 2 &&
                    miningVisual.ProductionOwnerId == 1 &&
                    miningVisual.ProductionLabel == "철\n+2",
                "Mining trait production was not exposed by TileVisualData.");
            Require(conflictVisual.HasResource &&
                    conflictVisual.ResourceType == ResourceType.Knowledge &&
                    conflictVisual.CurrentProductionAmount == 2 &&
                    conflictVisual.ProductionOwnerId == 1 &&
                    conflictVisual.ProductionLabel == "지식\n+2",
                "Structure-owner priority was not exposed by TileVisualData.");
            Require(unownedFoodVisual.HasResource &&
                    unownedFoodVisual.ResourceType == ResourceType.Food &&
                    unownedFoodVisual.CurrentProductionAmount == 0 &&
                    unownedFoodVisual.ProductionOwnerId == -1 &&
                    unownedFoodVisual.ProductionLabel == "식량",
                "An unowned resource tile did not expose its type without production.");
            Require(centerVisual.HasResource && !centerVisual.IsCapital &&
                    centerVisual.ResourceType == ResourceType.Wood &&
                    centerVisual.CurrentProductionAmount == 1 &&
                    centerVisual.ProductionOwnerId == 0 &&
                    centerVisual.ProductionLabel == "목재\n+1" &&
                    !nonResourceVisual.HasResource &&
                    nonResourceVisual.CurrentProductionAmount == 0 &&
                    nonResourceVisual.ProductionOwnerId == -1 &&
                    nonResourceVisual.ProductionLabel == "-",
                "Center resource and non-resource tile labels were not kept distinct.");
            Require(new[]
                    {
                        ResourceType.Wood, ResourceType.Food, ResourceType.Stone,
                        ResourceType.Iron, ResourceType.Knowledge,
                    }.All(resource => state.Tiles.Select((tile, index) =>
                            controller.GetTileVisual(index))
                        .Any(visual => visual.HasResource && visual.ResourceType == resource)),
                "Tile visuals did not expose all five resource types.");

            TileState traitCity = state.Tiles[nonResourceTileIndex];
            ConfigureProductionTile(traitCity, ResourceType.Iron, 0,
                StructureType.City, 1);
            TileVisualData traitCityVisual = controller.GetTileVisual(nonResourceTileIndex);
            Require(GuardianRules.GetTileProductionAmount(state, traitCity) == 3 &&
                    traitCityVisual.HasResource &&
                    traitCityVisual.ResourceType == ResourceType.Iron &&
                    traitCityVisual.CurrentProductionAmount == 3 &&
                    traitCityVisual.ProductionOwnerId == 1 &&
                    traitCityVisual.ProductionLabel == "철\n+3",
                "Mining trait and city bonuses were not combined in the production API.");
            ConfigureProductionTile(traitCity, ResourceType.Food, 0,
                StructureType.City, 2);
            traitCityVisual = controller.GetTileVisual(nonResourceTileIndex);
            Require(GuardianRules.GetTileProductionAmount(state, traitCity) == 3 &&
                    traitCityVisual.ResourceType == ResourceType.Food &&
                    traitCityVisual.CurrentProductionAmount == 3 &&
                    traitCityVisual.ProductionOwnerId == 2 &&
                    traitCityVisual.ProductionLabel == "식량\n+3",
                "Agriculture trait and city bonuses were not combined in the production API.");
            traitCity.HasResource = false;
            traitCity.Structure = StructureType.None;
            traitCity.StructureOwnerId = -1;
            traitCity.RoadOwnerId = -1;
            controller.SelectTile(miningTileIndex);
            Require(controller.GetTileVisual(miningTileIndex).Label == "철\n+2" &&
                    controller.GetTileProductionAmount(miningTileIndex) == 2 &&
                    controller.GetTileProductionLabel(miningTileIndex) == "철\n+2" &&
                    controller.GetSelectedTileDescription().Contains("다음 생산 예정 2") &&
                    !controller.GetSelectedTileDescription().Contains("생산 번호"),
                "Tile UI did not show the resource type and next adjusted production.");
            GuardianCliGameOperationResult productionSnapshot = GuardianCliCommands.Snapshot(
                controller, "deep_smoke_production", true, string.Empty);
            GuardianCliTileProduction selectedProduction =
                productionSnapshot.SelectedTileProduction;
            GuardianCliTileProduction conflictProduction = productionSnapshot.TileProduction
                .Single(tile => tile.TileIndex == state.Tiles.IndexOf(tiles[9]));
            Require(productionSnapshot.TileProduction != null &&
                    productionSnapshot.TileProduction.Length == state.Tiles.Count &&
                    selectedProduction != null &&
                    selectedProduction.TileIndex == miningTileIndex &&
                    selectedProduction.HasResource &&
                    selectedProduction.ResourceType == "Iron" &&
                    selectedProduction.ResourceName == "철" &&
                    selectedProduction.CurrentProductionAmount == 2 &&
                    selectedProduction.ProductionOwnerId == 1 &&
                    selectedProduction.ProductionBlocksRemaining == 0 &&
                    !selectedProduction.IsProductionBlocked &&
                    selectedProduction.ProductionLabel == "철\n+2" &&
                    conflictProduction.CurrentProductionAmount == 2 &&
                    conflictProduction.ProductionOwnerId == 1 &&
                    conflictProduction.ProductionLabel == "지식\n+2" &&
                    productionSnapshot.TileProduction.Any(tile =>
                        tile.ResourceType == "Wood" && tile.ResourceName == "목재") &&
                    productionSnapshot.TileProduction.Any(tile =>
                        tile.ResourceType == "Food" && tile.ResourceName == "식량") &&
                    productionSnapshot.TileProduction.Any(tile =>
                        tile.ResourceType == "Stone" && tile.ResourceName == "석재") &&
                    productionSnapshot.TileProduction.Any(tile =>
                        tile.ResourceType == "Knowledge" && tile.ResourceName == "지식"),
                "CLI snapshot did not expose complete per-tile resource production data.");
            int occupiedTileIndex = state.Tiles.IndexOf(tiles[5]);
            controller.SelectTile(occupiedTileIndex);
            Require(controller.GetSelectedTileDescription().Contains("다음 생산 예정 2") &&
                    !controller.GetSelectedTileDescription().Contains("정복자"),
                "A legacy occupied flag still blocked production or leaked into tile details.");

            foreach (PlayerState player in state.Players) player.Resources = new ResourceWallet();
            ProductionResult normalResult = InvokePrivate<ProductionResult>(controller,
                "ResolveProduction");
            Require(normalResult.TotalProduced.Total == 18 && state.ProductionNumber == 0,
                "Controller did not resolve all owned tiles with ProductionNumber disabled.");
            Require(state.FindPlayer(0).Resources.Equals(new ResourceWallet(3, 2, 2, 2, 1)) &&
                    state.FindPlayer(1).Resources.Equals(new ResourceWallet(0, 0, 2, 2, 2)) &&
                    state.FindPlayer(2).Resources.Equals(new ResourceWallet(0, 2, 0, 0, 0)),
                "Normal production was not credited to the correct owners/resources.");

            state.Threat = state.Config.ProductionShortageThreat;
            int cityTileIndex = state.Tiles.IndexOf(tiles[3]);
            controller.SelectTile(cityTileIndex);
            Require(controller.GetSelectedTileDescription().Contains("다음 생산 예정 2"),
                "Legacy threat still reduced city production details.");
            foreach (PlayerState player in state.Players) player.Resources = new ResourceWallet();
            ProductionResult shortageResult = InvokePrivate<ProductionResult>(controller,
                "ResolveProduction");
            Require(shortageResult.TotalProduced.Total == 18 &&
                    state.FindPlayer(0).Resources.Equals(new ResourceWallet(3, 2, 2, 2, 1)) &&
                    state.FindPlayer(1).Resources.Equals(new ResourceWallet(0, 0, 2, 2, 2)) &&
                    state.FindPlayer(2).Resources.Equals(new ResourceWallet(0, 2, 0, 0, 0)),
                "Legacy threat still changed owned-tile production.");

            TileState legacyRoad = tiles[10];
            ConfigureProductionTile(legacyRoad, ResourceType.Wood, 0,
                StructureType.Road, 2);
            state.Phase = GamePhase.Production;
            state.ProductionNumber = 8;
            ResourceWallet[] resourcesBeforeNormalization = state.Players
                .Select(player => player.Resources.Copy()).ToArray();
            Dictionary<HexCoord, TileState> canonicalMap = GuardianRules
                .CreateRandomMap(state.Config, state.MapSeed)
                .ToDictionary(tile => tile.Coord);
            foreach (TileState tile in state.Tiles)
            {
                TileState canonicalTile = canonicalMap[tile.Coord];
                tile.Region = canonicalTile.Region;
                tile.IsCapital = canonicalTile.IsCapital;
                tile.HasResource = canonicalTile.HasResource;
                tile.Resource = canonicalTile.Resource;
            }
            InvokePrivate<object>(controller, "NormalizeLoadedState");
            Require(state.ProductionNumber == 0 &&
                    state.Tiles.All(tile => tile.ProductionNumber == 0),
                "Legacy production numbers were not cleared during load normalization.");
            Require(tiles[9].RoadOwnerId == tiles[9].StructureOwnerId &&
                    tiles[9].StructureOwnerId == 1,
                "Conflicting road/structure owners were not normalized to structure ownership.");
            Require(legacyRoad.Structure == StructureType.None &&
                    legacyRoad.StructureOwnerId == -1 && legacyRoad.RoadOwnerId == 2,
                "Legacy StructureType.Road was not migrated to RoadOwnerId.");
            Require(state.Players.Select((player, index) =>
                    player.Resources.Equals(resourcesBeforeNormalization[index])).All(equal => equal),
                "Loading a legacy save already in Production granted resources a second time.");
        }

        private static void VerifyProductionGainEventContract(
            GuardianGameController controller)
        {
            controller.StartNewGame(new GuardianGameController.NewGameOptions
            {
                PlayerCount = 4,
                UseCustomMapSeed = true,
                MapSeed = 919191,
            });
            IReadOnlyList<GuardianGameController.ProductionGainEntry> raisedGains = null;
            Action<IReadOnlyList<GuardianGameController.ProductionGainEntry>> handler = gains =>
                raisedGains = gains?.Select(gain => gain.Copy()).ToArray();
            controller.ProductionResolved += handler;
            try
            {
                int start = controller.GetStartingTerritoryCandidateIndices().First();
                controller.SelectTile(start);
                controller.ConfirmStartingTerritory();
            }
            finally
            {
                controller.ProductionResolved -= handler;
            }

            Require(controller.State.Phase == GamePhase.Production &&
                    raisedGains != null && raisedGains.Count > 0 &&
                    controller.LastProductionGains.Count == raisedGains.Count,
                "Production did not publish a non-empty per-tile gain event.");
            for (int i = 0; i < raisedGains.Count; i++)
            {
                GuardianGameController.ProductionGainEntry gain = raisedGains[i];
                Require(gain.PlayerId >= 0 && gain.PlayerId < 4 && gain.TileIndex >= 0 &&
                        gain.TileIndex < controller.State.Tiles.Count && gain.Amount > 0 &&
                        controller.State.Tiles[gain.TileIndex].Coord == gain.Coord &&
                        controller.State.Tiles[gain.TileIndex].Resource == gain.Resource &&
                        controller.LastProductionGains.Any(current =>
                            current.PlayerId == gain.PlayerId &&
                            current.TileIndex == gain.TileIndex &&
                            current.Coord == gain.Coord &&
                            current.Resource == gain.Resource &&
                            current.Amount == gain.Amount),
                    "A production gain entry did not identify its player, tile, resource, and amount.");
            }
            Require(raisedGains.Sum(gain => gain.Amount) ==
                    controller.LastProductionGains.Sum(gain => gain.Amount),
                "Published production gains diverged from the controller's last-production record.");
        }

        private static void VerifyRoadProductionTiming(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();

            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            Require(state.Phase == GamePhase.Action && human != null,
                "Road-production timing fixture did not enter the Action phase.");

            int networkIndex = state.Tiles.FindIndex(tile =>
                tile.RoadOwnerId == human.PlayerId && tile.StructureOwnerId == human.PlayerId);
            Require(networkIndex >= 0,
                "Road-production timing fixture could not find the human starting network.");

            TileState networkTile = state.Tiles[networkIndex];
            int targetIndex = state.Tiles.FindIndex(tile =>
                tile != null && tile.HasResource && tile.RoadOwnerId < 0 &&
                tile.StructureOwnerId < 0 && tile.ProductionDisabledRoundsRemaining == 0 &&
                GuardianRules.Distance(networkTile.Coord, tile.Coord) == 1);
            Require(targetIndex >= 0,
                "Road-production timing fixture could not find an adjacent resource tile.");

            TileState target = state.Tiles[targetIndex];
            human.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            human.ActionsRemaining = Math.Max(1, human.ActionsRemaining);
            foreach (PlayerState ai in state.Players.Where(player => player.PlayerId != human.PlayerId))
            {
                ai.ActionsRemaining = 0;
            }

            string lastMessage = string.Empty;
            Action<string> handler = message => lastMessage = message;
            controller.MessageRaised += handler;
            try
            {
                controller.SelectTile(targetIndex);
                controller.ExecuteCommand(PrototypeCommand.BuildRoad);
            }
            finally
            {
                controller.MessageRaised -= handler;
            }

            int roadProduction = GuardianRules.GetTileProductionAmount(state, target);
            Require(target.RoadOwnerId == human.PlayerId && roadProduction > 0 &&
                    lastMessage.Contains("다음 생산") &&
                    lastMessage.Contains(controller.GetResourceName(target.Resource) + " +" + roadProduction) &&
                    controller.Logs.First().Contains("다음 생산 예정"),
                "Road construction did not expose its next-production timing and amount.");

            ResourceWallet afterRoadConstruction = human.Resources.Copy();
            controller.NextPhase();
            Require(state.Phase == GamePhase.RoundEnd &&
                    human.Resources.Equals(afterRoadConstruction),
                "A new road produced immediately instead of waiting for the next Production phase.");

            ProductionResult preview = GuardianRules.PreviewProduction(state);
            ProductionGrant roadGrant = preview.Grants.SingleOrDefault(grant =>
                grant.PlayerId == human.PlayerId && grant.SourceTile == target.Coord);
            string previewSummary = controller.GetNextProductionSummary();
            Require(roadGrant != null && roadGrant.Amount == roadProduction &&
                    controller.NextPhaseLabel == "다음 라운드 · 자원 생산" &&
                    controller.GetPhaseHint().Contains(previewSummary) &&
                    controller.GetPhaseLongDescription().Contains(previewSummary),
                "Round-end UI did not preview the new road's upcoming production.");

            ResourceWallet expectedAfterProduction = afterRoadConstruction.Copy();
            foreach (ProductionGrant grant in preview.Grants.Where(grant =>
                         grant.PlayerId == human.PlayerId))
            {
                expectedAfterProduction.Add(grant.Resource, grant.Amount);
            }

            controller.NextPhase();
            Require(state.Phase == GamePhase.Production &&
                    human.Resources.Equals(expectedAfterProduction) &&
                    controller.Logs.First().Contains("영지 생산"),
                "The next Production phase did not credit the road and the other owned tiles.");
        }

        private static void VerifyMercenaryRaidsAndProductionBlockade(
            GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            PlayerState firstVictim = state.FindPlayer(1);
            PlayerState secondVictim = state.FindPlayer(2);
            int humanHomeIndex = state.Tiles.FindIndex(tile =>
                tile.StructureOwnerId == human.PlayerId);
            int firstVictimHomeIndex = state.Tiles.FindIndex(tile =>
                tile.StructureOwnerId == firstVictim.PlayerId);
            int unownedIndex = state.Tiles.FindIndex(tile =>
                tile.RoadOwnerId < 0 && tile.StructureOwnerId < 0);
            Require(humanHomeIndex >= 0 && firstVictimHomeIndex >= 0 && unownedIndex >= 0,
                "Mercenary fixture could not find starting and unowned territories.");

            ResourceWallet militaryCost = GuardianRules.GetActionCost(
                GameActionType.HireMercenaries,
                new PlayerState(9, "cost probe", KingdomTrait.Military),
                new GameConfig
                {
                    MercenaryIronCost = 9,
                    MercenaryProductionBlockadeCount = 7,
                });
            Require(militaryCost.Equals(new ResourceWallet(0, 0, 0, 3, 0)),
                "Mercenary action cost was not the exact, non-discountable iron 3.");

            human.Resources = new ResourceWallet(0, 0, 0, 10, 0);
            human.ActionsRemaining = 2;
            controller.SelectTile(firstVictimHomeIndex);
            int ordinalBeforeInvalid = state.MercenaryRaidOrdinal;
            Require(!controller.HireMercenariesOnSelectedTile() &&
                    human.Resources.Iron == 10 && human.ActionsRemaining == 2 &&
                    state.MercenaryRaidOrdinal == ordinalBeforeInvalid,
                "A mercenary raid mutated state outside the Action phase.");

            TileState center = state.Tiles.Single(tile => tile.Coord == new HexCoord(0, 0));
            int centerRoadOwner = center.RoadOwnerId;
            center.RoadOwnerId = firstVictim.PlayerId;
            int centerRaidDistance = GuardianRules.GetMercenaryRaidDistance(state,
                human.PlayerId, state.Tiles.IndexOf(center));
            Require(centerRaidDistance > state.Config.MercenaryMaximumRange &&
                    !GuardianRules.IsMercenaryRaidTarget(state, human.PlayerId,
                        state.Tiles.IndexOf(center)),
                "A territory beyond the three-tile mercenary range was accepted.");
            center.RoadOwnerId = centerRoadOwner;

            TileState nonResourceTarget = state.Tiles[unownedIndex];
            bool originalHasResource = nonResourceTarget.HasResource;
            nonResourceTarget.HasResource = false;
            nonResourceTarget.RoadOwnerId = firstVictim.PlayerId;
            Require(!GuardianRules.IsMercenaryRaidTarget(state, human.PlayerId, unownedIndex),
                "A non-resource territory was accepted as a mercenary target.");
            nonResourceTarget.HasResource = originalHasResource;
            nonResourceTarget.RoadOwnerId = -1;

            TileState savedTile = state.Tiles[unownedIndex];
            state.Tiles[unownedIndex] = null;
            Require(!GuardianRules.IsMercenaryRaidTarget(state, human.PlayerId, unownedIndex) &&
                    !GuardianRules.CanHireMercenaries(state, human.PlayerId, unownedIndex,
                        out _),
                "A null public-rule tile was not rejected safely.");
            state.Tiles[unownedIndex] = savedTile;

            controller.NextPhase();
            controller.NextPhase();
            Require(state.Phase == GamePhase.Action,
                "Mercenary fixture did not reach the Action phase.");

            HexCoord humanHome = state.Tiles[humanHomeIndex].Coord;
            int[] raidFixtureIndices = state.Tiles
                .Select((tile, index) => new { tile, index })
                .Where(item => !item.tile.IsCapital && item.tile.RoadOwnerId < 0 &&
                               item.tile.StructureOwnerId < 0 &&
                               GuardianRules.Distance(humanHome, item.tile.Coord) >= 1 &&
                               GuardianRules.Distance(humanHome, item.tile.Coord) <=
                                   state.Config.MercenaryMaximumRange)
                .OrderByDescending(item => GuardianRules.Distance(humanHome, item.tile.Coord))
                .ThenBy(item => item.tile.Coord)
                .Select(item => item.index)
                .Take(3)
                .ToArray();
            Require(raidFixtureIndices.Length == 3,
                "Mercenary fixture could not find three targets inside range three.");
            TileState roadTarget = state.Tiles[raidFixtureIndices[0]];
            roadTarget.HasResource = true;
            roadTarget.Resource = ResourceType.Wood;
            roadTarget.RoadOwnerId = firstVictim.PlayerId;
            int roadTargetIndex = state.Tiles.IndexOf(roadTarget);

            TileState conflictTarget = state.Tiles[raidFixtureIndices[1]];
            conflictTarget.HasResource = true;
            conflictTarget.Resource = ResourceType.Iron;
            conflictTarget.RoadOwnerId = firstVictim.PlayerId;
            conflictTarget.Structure = StructureType.City;
            conflictTarget.StructureOwnerId = secondVictim.PlayerId;
            int conflictTargetIndex = state.Tiles.IndexOf(conflictTarget);

            TileState emptyWalletTarget = state.Tiles[raidFixtureIndices[2]];
            emptyWalletTarget.HasResource = true;
            emptyWalletTarget.Resource = ResourceType.Food;
            emptyWalletTarget.RoadOwnerId = secondVictim.PlayerId;
            int emptyWalletTargetIndex = state.Tiles.IndexOf(emptyWalletTarget);
            int stillUnownedIndex = state.Tiles.FindIndex(tile => !tile.IsCapital &&
                tile != roadTarget && tile != conflictTarget && tile != emptyWalletTarget &&
                tile.RoadOwnerId < 0 && tile.StructureOwnerId < 0);
            Require(stillUnownedIndex >= 0,
                "Mercenary fixture could not retain an unowned target.");

            Require(GuardianRules.GetMercenaryRaidDistance(state, human.PlayerId,
                        roadTargetIndex) == state.Config.MercenaryMaximumRange,
                "The mercenary boundary fixture was not exactly three tiles away.");
            human.ActionsRemaining = 2;
            human.Resources = new ResourceWallet(0, 0, 0, 10, 0);
            roadTarget.Structure = StructureType.Fortress;
            roadTarget.StructureOwnerId = firstVictim.PlayerId;
            string protectedState = JsonUtility.ToJson(state);
            MercenaryRaidResult fortressBlocked = GuardianRules.HireMercenaries(state,
                human.PlayerId, roadTargetIndex);
            Require(!GuardianRules.IsMercenaryRaidTarget(state, human.PlayerId,
                        roadTargetIndex) && !fortressBlocked.Success &&
                    fortressBlocked.BlockedByFortress &&
                    !fortressBlocked.BlockedByGarrison &&
                    fortressBlocked.RaidDistance == 3 &&
                    fortressBlocked.FailureReason.Contains("요새") &&
                    JsonUtility.ToJson(state) == protectedState,
                "A Fortress did not atomically block a range-three mercenary raid.");
            roadTarget.Structure = StructureType.None;
            roadTarget.StructureOwnerId = -1;
            firstVictim.Units.Add(new UnitStack(firstVictim.PlayerId, roadTarget.Coord,
                UnitType.Militia, 2));
            protectedState = JsonUtility.ToJson(state);
            MercenaryRaidResult garrisonBlocked = GuardianRules.HireMercenaries(state,
                human.PlayerId, roadTargetIndex);
            Require(!GuardianRules.IsMercenaryRaidTarget(state, human.PlayerId,
                        roadTargetIndex) && !garrisonBlocked.Success &&
                    !garrisonBlocked.BlockedByFortress &&
                    garrisonBlocked.BlockedByGarrison &&
                    garrisonBlocked.GarrisonDefensePower >=
                        state.Config.MercenaryGarrisonDefenseThreshold &&
                    garrisonBlocked.FailureReason.Contains("주둔군") &&
                    JsonUtility.ToJson(state) == protectedState,
                "A qualifying garrison did not atomically block a mercenary raid.");
            firstVictim.Units.RemoveAll(stack => stack.Coord == roadTarget.Coord);

            Require(controller.IsMercenaryTarget(roadTargetIndex) &&
                    controller.GetMercenaryTargetTileIndices().Contains(roadTargetIndex) &&
                    !controller.IsMercenaryTarget(humanHomeIndex) &&
                    !controller.IsMercenaryTarget(stillUnownedIndex),
                "Controller mercenary target APIs did not match opponent ownership.");
            Require(GuardianRules.GetTerritoryOwnerId(state, conflictTarget) ==
                    secondVictim.PlayerId,
                "A conflicting road owner overrode the productive structure owner.");

            human.ActionsRemaining = 2;
            human.Resources = new ResourceWallet(0, 0, 0, 2, 0);
            controller.SelectTile(roadTargetIndex);
            Require(!controller.CanHireMercenaries &&
                    !controller.HireMercenariesOnSelectedTile() &&
                    human.ActionsRemaining == 2 && human.Resources.Iron == 2 &&
                    roadTarget.ProductionDisabledRoundsRemaining == 0 &&
                    state.MercenaryRaidOrdinal == ordinalBeforeInvalid,
                "Insufficient iron did not reject a mercenary raid atomically.");

            human.Resources.Iron = 10;
            human.ActionsRemaining = 0;
            Require(!controller.HireMercenariesOnSelectedTile() &&
                    human.Resources.Iron == 10 && state.MercenaryRaidOrdinal == ordinalBeforeInvalid,
                "A zero-action mercenary raid consumed resources or randomness.");

            human.ActionsRemaining = 2;
            controller.SelectTile(humanHomeIndex);
            Require(!controller.HireMercenariesOnSelectedTile() && human.Resources.Iron == 10,
                "A self-owned territory accepted a mercenary raid.");
            controller.SelectTile(stillUnownedIndex);
            Require(!controller.HireMercenariesOnSelectedTile() && human.Resources.Iron == 10,
                "An unowned territory accepted a mercenary raid.");

            controller.SelectTile(humanHomeIndex);
            controller.ExecuteCommand(PrototypeCommand.MoveUnits);
            Require(controller.AwaitingMoveDestination,
                "Pending-move mercenary fixture did not enter move mode.");
            int actionsBeforePendingRaid = human.ActionsRemaining;
            Require(!controller.HireMercenariesOnSelectedTile() &&
                    human.ActionsRemaining == actionsBeforePendingRaid &&
                    human.Resources.Iron == 10 &&
                    controller.GetMercenaryTargetTileIndices().Length == 0,
                "A pending move allowed or exposed a mercenary raid.");
            controller.CancelMove();

            human.ActionsRemaining = 2;
            human.Resources = new ResourceWallet(0, 0, 0, 10, 0);
            firstVictim.Resources = new ResourceWallet(2, 0, 0, 0, 0);
            state.MercenaryRaidOrdinal = 0;
            controller.SelectTile(roadTargetIndex);
            string successMessage = string.Empty;
            Action<string> successHandler = message => successMessage = message ?? string.Empty;
            controller.MessageRaised += successHandler;
            bool roadRaidSucceeded;
            try
            {
                roadRaidSucceeded = controller.CanHireMercenaries &&
                                      controller.HireMercenariesOnSelectedTile();
            }
            finally
            {
                controller.MessageRaised -= successHandler;
            }
            TileVisualData blockedRoadVisual = controller.GetTileVisual(roadTargetIndex);
            Require(roadRaidSucceeded &&
                    human.ActionsRemaining == 1 && human.Resources.Iron == 7 &&
                    human.Resources.Wood == 1 && firstVictim.Resources.Wood == 1 &&
                    roadTarget.ProductionDisabledRoundsRemaining == 2 &&
                    state.MercenaryRaidOrdinal == 1 &&
                    controller.GetProductionBlocksRemaining(roadTargetIndex) == 2 &&
                    controller.GetTileProductionAmount(roadTargetIndex) == 0 &&
                    blockedRoadVisual.HasResource &&
                    blockedRoadVisual.ResourceType == ResourceType.Wood &&
                    blockedRoadVisual.ProductionOwnerId == firstVictim.PlayerId &&
                    blockedRoadVisual.CurrentProductionAmount == 0 &&
                    blockedRoadVisual.ProductionBlocksRemaining == 2 &&
                    blockedRoadVisual.ProductionLabel == "목재\n봉쇄" &&
                    controller.GetSelectedTileDescription().Contains("생산 봉쇄 남은 2회") &&
                    successMessage.Contains("철 3 사용") &&
                    successMessage.Contains("목재 1 약탈") &&
                    successMessage.Contains("생산 2회 봉쇄"),
                "Road-only mercenary raid did not spend, steal, block, or expose state correctly.");
            GuardianCliTileProduction blockedCliProduction = GuardianCliCommands.Snapshot(
                    controller, "deep_smoke_blockade", true, string.Empty)
                .SelectedTileProduction;
            Require(blockedCliProduction != null &&
                    blockedCliProduction.TileIndex == roadTargetIndex &&
                    blockedCliProduction.CurrentProductionAmount == 0 &&
                    blockedCliProduction.ProductionOwnerId == firstVictim.PlayerId &&
                    blockedCliProduction.ProductionBlocksRemaining == 2 &&
                    blockedCliProduction.IsProductionBlocked &&
                    blockedCliProduction.ProductionLabel == "목재\n봉쇄",
                "CLI snapshot did not expose the selected tile blockade.");

            ProductionResult blockedPreview = GuardianRules.PreviewProduction(state);
            Require(roadTarget.ProductionDisabledRoundsRemaining == 2 &&
                    blockedPreview.Grants.All(grant => grant.SourceTile != roadTarget.Coord),
                "Production preview mutated or included a blocked tile.");
            ProductionResult abandonedFirstBlock = GuardianRules.ResolveProduction(state);
            TileVisualData oneBlockRoadVisual = controller.GetTileVisual(roadTargetIndex);
            Require(roadTarget.ProductionDisabledRoundsRemaining == 1 &&
                    abandonedFirstBlock.Grants.All(grant => grant.SourceTile != roadTarget.Coord) &&
                    oneBlockRoadVisual.CurrentProductionAmount == 0 &&
                    oneBlockRoadVisual.ProductionBlocksRemaining == 1 &&
                    oneBlockRoadVisual.ProductionLabel == "목재\n봉쇄",
                "The first blocked production did not decrement exactly once.");

            controller.SelectTile(roadTargetIndex);
            Require(controller.HireMercenariesOnSelectedTile() &&
                    roadTarget.ProductionDisabledRoundsRemaining == 2 &&
                    state.MercenaryRaidOrdinal == 2,
                "A repeated raid did not refresh blockade to two without stacking.");
            blockedPreview = GuardianRules.PreviewProduction(state);
            Require(roadTarget.ProductionDisabledRoundsRemaining == 2 &&
                    blockedPreview.Grants.All(grant => grant.SourceTile != roadTarget.Coord),
                "A refreshed blockade changed during preview.");
            ProductionResult firstBlockedProduction = GuardianRules.ResolveProduction(state);
            TileVisualData refreshedOneBlockVisual = controller.GetTileVisual(roadTargetIndex);
            ProductionResult secondBlockedProduction = GuardianRules.ResolveProduction(state);
            TileVisualData justRestoredVisual = controller.GetTileVisual(roadTargetIndex);
            ProductionResult restoredProduction = GuardianRules.ResolveProduction(state);
            Require(firstBlockedProduction.Grants.All(grant => grant.SourceTile != roadTarget.Coord) &&
                    secondBlockedProduction.Grants.All(grant => grant.SourceTile != roadTarget.Coord) &&
                    refreshedOneBlockVisual.CurrentProductionAmount == 0 &&
                    refreshedOneBlockVisual.ProductionBlocksRemaining == 1 &&
                    refreshedOneBlockVisual.ProductionLabel == "목재\n봉쇄" &&
                    justRestoredVisual.CurrentProductionAmount == 1 &&
                    justRestoredVisual.ProductionBlocksRemaining == 0 &&
                    justRestoredVisual.ProductionLabel == "목재\n+1" &&
                    restoredProduction.Grants.Any(grant => grant.SourceTile == roadTarget.Coord &&
                        grant.PlayerId == firstVictim.PlayerId && grant.Amount == 1) &&
                    roadTarget.ProductionDisabledRoundsRemaining == 0,
                "A blockade did not suppress exactly two production resolutions then recover.");

            human.ActionsRemaining = 1;
            human.Resources = new ResourceWallet(0, 0, 0, 10, 0);
            secondVictim.Resources = new ResourceWallet();
            controller.SelectTile(emptyWalletTargetIndex);
            int ordinalBeforeEmptyRaid = state.MercenaryRaidOrdinal;
            Require(controller.HireMercenariesOnSelectedTile() &&
                    human.ActionsRemaining == 0 && human.Resources.Iron == 7 &&
                    secondVictim.Resources.IsEmpty &&
                    emptyWalletTarget.ProductionDisabledRoundsRemaining == 2 &&
                    state.MercenaryRaidOrdinal == ordinalBeforeEmptyRaid + 1,
                "An empty-wallet raid did not succeed without a phantom resource transfer.");

            human.ActionsRemaining = 1;
            human.Resources = new ResourceWallet(0, 0, 0, 10, 0);
            firstVictim.Resources = new ResourceWallet(0, 5, 0, 0, 0);
            secondVictim.Resources = new ResourceWallet(0, 0, 0, 1, 0);
            controller.SelectTile(conflictTargetIndex);
            Require(controller.HireMercenariesOnSelectedTile() &&
                    human.Resources.Iron == 8 && secondVictim.Resources.Iron == 0 &&
                    firstVictim.Resources.Food == 5 &&
                    conflictTarget.ProductionDisabledRoundsRemaining == 2,
                "Structure-owner priority or iron-loot net cost was incorrect.");

            human.ActionsRemaining = 1;
            human.Resources = new ResourceWallet(1, 1, 1, 10, 1);
            secondVictim.Resources = new ResourceWallet(2, 2, 2, 2, 2);
            state.MercenaryRaidOrdinal = 41;
            GameState deterministicA = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(state));
            GameState deterministicB = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(state));
            MercenaryRaidResult deterministicResultA = GuardianRules.HireMercenaries(
                deterministicA, human.PlayerId, conflictTargetIndex);
            MercenaryRaidResult deterministicResultB = GuardianRules.HireMercenaries(
                deterministicB, human.PlayerId, conflictTargetIndex);
            Require(deterministicResultA.Success && deterministicResultB.Success &&
                    deterministicResultA.StolenResource == deterministicResultB.StolenResource &&
                    deterministicA.MercenaryRaidOrdinal == 42 &&
                    deterministicB.MercenaryRaidOrdinal == 42,
                "Serialized raid ordinal did not produce deterministic resource selection.");

            firstVictim.ActionsRemaining = 1;
            firstVictim.Resources = new ResourceWallet(0, 0, 0, 3, 0);
            firstVictim.Units.Clear();
            human.Resources = new ResourceWallet(5, 5, 5, 5, 5);
            foreach (TileState tile in state.Tiles)
            {
                if (GuardianRules.GetTerritoryOwnerId(state, tile) == human.PlayerId)
                {
                    tile.ProductionDisabledRoundsRemaining = 0;
                }
            }
            int ordinalBeforeAiRaid = state.MercenaryRaidOrdinal;
            bool aiActed = InvokePrivate<bool>(controller, "TryAiAction", firstVictim);
            Require(aiActed && firstVictim.ActionsRemaining == 0 &&
                    firstVictim.Resources.Iron == 0 &&
                    state.MercenaryRaidOrdinal == ordinalBeforeAiRaid + 1 &&
                    state.Tiles.Any(tile => GuardianRules.GetTerritoryOwnerId(state, tile) ==
                                            human.PlayerId &&
                                            tile.ProductionDisabledRoundsRemaining == 2),
                "An economically eligible AI did not use a mercenary raid rationally.");

            VerifyMercenarySaveUpgradeAndResume(controller);
        }

        private static void VerifyMercenarySaveUpgradeAndResume(
            GuardianGameController controller)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianMercenary-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "legacy-v3.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            try
            {
                Directory.CreateDirectory(testDirectory);
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                StartAndConfirmGame(controller, 3);
                controller.NextPhase();
                controller.NextPhase();
                GameState state = controller.State;
                PlayerState human = state.FindPlayer(0);
                PlayerState victim = state.FindPlayer(1);
                int targetIndex = state.Tiles.FindIndex(tile =>
                    tile.StructureOwnerId == victim.PlayerId);
                Require(targetIndex >= 0 && state.Phase == GamePhase.Action,
                    "Mercenary save fixture did not reach a valid target in Action.");
                int nearbyHumanRoadIndex = state.Tiles
                    .Select((tile, index) => new { tile, index })
                    .Where(item => item.index != targetIndex &&
                                   GuardianRules.Distance(item.tile.Coord,
                                       state.Tiles[targetIndex].Coord) <= 3 &&
                                   item.tile.StructureOwnerId < 0)
                    .OrderBy(item => GuardianRules.Distance(item.tile.Coord,
                        state.Tiles[targetIndex].Coord))
                    .Select(item => item.index)
                    .DefaultIfEmpty(-1).First();
                Require(nearbyHumanRoadIndex >= 0,
                    "Mercenary save fixture could not establish a range-three staging road.");
                state.Tiles[nearbyHumanRoadIndex].RoadOwnerId = human.PlayerId;
                human.ActionsRemaining = 1;
                human.Resources = new ResourceWallet(1, 1, 1, 10, 1);
                victim.Resources = new ResourceWallet(2, 2, 2, 2, 2);
                state.Config.MercenaryIronCost = 9;
                state.Config.MercenaryProductionBlockadeCount = 7;
                state.MercenaryRaidOrdinal = 0;
                string legacyStateJson = JsonUtility.ToJson(state)
                    .Replace(",\"MercenaryRaidOrdinal\":0", string.Empty)
                    .Replace(",\"MercenaryIronCost\":9", string.Empty)
                    .Replace(",\"MercenaryProductionBlockadeCount\":7", string.Empty)
                    .Replace(",\"ProductionDisabledRoundsRemaining\":0", string.Empty);
                Require(!legacyStateJson.Contains("MercenaryRaidOrdinal") &&
                        !legacyStateJson.Contains("MercenaryIronCost") &&
                        !legacyStateJson.Contains("MercenaryProductionBlockadeCount") &&
                        !legacyStateJson.Contains("ProductionDisabledRoundsRemaining"),
                    "The legacy v3 fixture still contained new mercenary fields.");
                File.WriteAllText(testSavePath, "{\"SaveVersion\":3,\"State\":" +
                    legacyStateJson + ",\"SelectedTileIndex\":" + targetIndex +
                    ",\"NextInvaderId\":1,\"LastPlayerCount\":3," +
                    "\"Logs\":[\"v3 mercenary keep\"]," +
                    "\"TradedPartnerIdsThisTradePhase\":[],\"HighestRoadCounts\":[]}");
                SetPrivateField(controller, "savePath", testSavePath);
                controller.ReturnToMenu();
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.ResumeGame();

                state = controller.State;
                Require(controller.HasGame && state.Phase == GamePhase.Action &&
                        state.Config.MercenaryIronCost == 3 &&
                        state.Config.MercenaryProductionBlockadeCount == 2 &&
                        state.MercenaryRaidOrdinal == 0 &&
                        state.Tiles.All(tile => tile.ProductionDisabledRoundsRemaining == 0) &&
                        controller.Logs.Any(log => log.Contains("v3 mercenary keep")) &&
                        controller.Logs.All(log => !log.Contains("침략자 없는")),
                    "A v3 save did not preserve logs and normalize missing mercenary state.");
                SaveVersionProbe upgradedProbe = JsonUtility.FromJson<SaveVersionProbe>(
                    File.ReadAllText(testSavePath));
                Require(upgradedProbe != null && upgradedProbe.SaveVersion == 8,
                    "A v3 save was not immediately upgraded to v8.");

                human = state.FindPlayer(0);
                victim = state.FindPlayer(1);
                targetIndex = controller.SelectedTileIndex;
                human.ActionsRemaining = 1;
                human.Resources = new ResourceWallet(1, 1, 1, 10, 1);
                victim.Resources = new ResourceWallet(2, 2, 2, 2, 2);
                state.MercenaryRaidOrdinal = 7;
                InvokePrivate<object>(controller, "SaveGame");
                controller.ReturnToMenu();
                controller.ResumeGame();
                GameState expectedState = JsonUtility.FromJson<GameState>(
                    JsonUtility.ToJson(controller.State));
                MercenaryRaidResult expectedResult = GuardianRules.HireMercenaries(
                    expectedState, 0, targetIndex);
                Require(expectedResult.Success &&
                        controller.HireMercenariesOnSelectedTile(),
                    "A resumed deterministic raid could not execute.");
                state = controller.State;
                TileVisualData resumedBlockedVisual = controller.GetTileVisual(targetIndex);
                Require(state.MercenaryRaidOrdinal == expectedState.MercenaryRaidOrdinal &&
                        state.FindPlayer(0).Resources.Equals(
                            expectedState.FindPlayer(0).Resources) &&
                        state.FindPlayer(1).Resources.Equals(
                            expectedState.FindPlayer(1).Resources) &&
                        resumedBlockedVisual.CurrentProductionAmount == 0 &&
                        resumedBlockedVisual.ProductionBlocksRemaining == 2 &&
                        resumedBlockedVisual.ProductionLabel ==
                            controller.GetResourceName(resumedBlockedVisual.ResourceType) +
                            "\n봉쇄",
                    "Resume changed the saved ordinal's deterministic raid outcome.");

                TileState target = state.Tiles[targetIndex];
                target.ProductionDisabledRoundsRemaining = 1;
                state.Phase = GamePhase.Production;
                InvokePrivate<object>(controller, "SaveGame");
                controller.ReturnToMenu();
                controller.ResumeGame();
                TileVisualData resumedProductionVisual =
                    controller.GetTileVisual(targetIndex);
                Require(controller.State.Phase == GamePhase.Production &&
                        controller.State.Tiles[targetIndex]
                            .ProductionDisabledRoundsRemaining == 1 &&
                        resumedProductionVisual.CurrentProductionAmount == 0 &&
                        resumedProductionVisual.ProductionBlocksRemaining == 1 &&
                        resumedProductionVisual.ProductionLabel ==
                            controller.GetResourceName(resumedProductionVisual.ResourceType) +
                            "\n봉쇄",
                    "Resuming in Production decremented a blockade a second time.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyAiActionRecovery(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 4);
            controller.NextPhase();
            controller.NextPhase();
            GameState state = controller.State;
            Require(state.Phase == GamePhase.Action,
                "AI recovery fixture did not reach Action.");
            state.FindPlayer(1).Resources = null;
            state.FindPlayer(1).Units = null;
            state.Config.CityCost = null;
            state.Config.SettlementCost = null;
            state.Config.RoadCost = null;
            state.Config.TechnologyCost = null;
            controller.NextPhase();
            Require(state.Phase == GamePhase.RoundEnd && !controller.HasActionTimerFault &&
                    state.Players.Skip(1).All(player => player.ActionsRemaining == 0) &&
                    state.FindPlayer(1).Resources != null && state.FindPlayer(1).Units != null,
                "Manual Action advance did not recover null AI runtime data safely.");

            StartAndConfirmGame(controller, 4);
            InvokePrivate<object>(controller, "OnApplicationFocus", true);
            InvokePrivate<object>(controller, "OnApplicationPause", false);
            controller.NextPhase();
            controller.NextPhase();
            state = controller.State;
            state.FindPlayer(2).Resources = null;
            state.FindPlayer(2).Units = null;
            state.Config.CityCost = null;
            state.Config.MilitiaCost = null;
            state.Config.KnightCost = null;
            state.ActionTimeRemainingSeconds = 0.1f;
            controller.SetActionTimerPaused(false);
            controller.TickActionTimer(1f);
            int logsAfterTimeout = controller.Logs.Count;
            Require(state.Phase == GamePhase.RoundEnd && !controller.HasActionTimerFault &&
                    state.Players.Skip(1).All(player => player.ActionsRemaining == 0) &&
                    state.FindPlayer(2).Resources != null && state.FindPlayer(2).Units != null,
                "Action timeout did not recover null AI runtime data and settle once.");
            controller.TickActionTimer(0f);
            controller.TickActionTimer(1f);
            Require(state.Phase == GamePhase.RoundEnd && controller.Logs.Count == logsAfterTimeout,
                "A completed timeout transition repeated AI actions or settlement.");
            InvokePrivate<object>(controller, "OnApplicationFocus", Application.isFocused);
        }

        private static void VerifyTradePartnerLimit(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            controller.NextPhase();
            Require(state.Phase == GamePhase.Trade, "Trade-limit test did not enter Trade.");
            foreach (PlayerState player in state.Players)
            {
                player.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            }

            PlayerState human = state.FindPlayer(0);
            int tradesBefore = human.SuccessfulTrades;
            int influenceBefore = human.Influence;
            controller.DirectTradeWithAI();
            controller.DirectTradeWithAI();
            controller.DirectTradeWithAI();
            Require(human.SuccessfulTrades == tradesBefore + 2,
                "A human traded with the same AI more than once in one Trade phase.");
            Require(human.Influence == influenceBefore +
                    (2 * state.Config.CommerceTradeInfluence),
                "Blocked duplicate trades changed Commerce influence.");

            state.Phase = GamePhase.Production;
            controller.NextPhase();
            controller.DirectTradeWithAI();
            Require(human.SuccessfulTrades == tradesBefore + 3,
                "AI trade-partner limits were not reset for a new Trade phase.");
        }

        private static void VerifyRoadMilestoneCannotBeFarmed(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            controller.NextPhase();
            controller.NextPhase();
            PlayerState human = state.FindPlayer(0);
            human.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            human.ActionsRemaining = 10;

            SetPlayerRoad(state, new HexCoord(-1, 0), human.PlayerId);
            SetPlayerRoad(state, new HexCoord(0, -1), human.PlayerId);
            TileState candidate = state.FindTile(new HexCoord(1, -1));
            Require(candidate != null, "Road milestone test tile is missing.");
            candidate.Structure = StructureType.None;
            candidate.StructureOwnerId = -1;
            candidate.RoadOwnerId = -1;
            int candidateIndex = state.Tiles.IndexOf(candidate);
            int prestigeBefore = human.Prestige;

            controller.SelectTile(candidateIndex);
            controller.ExecuteCommand(PrototypeCommand.BuildRoad);
            Require(candidate.RoadOwnerId == human.PlayerId &&
                    human.Prestige == prestigeBefore + state.Config.MajorRoadPrestige,
                "The first four-road milestone was not awarded.");

            candidate.RoadOwnerId = -1;
            human.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            human.ActionsRemaining = 10;
            controller.SelectTile(candidateIndex);
            controller.ExecuteCommand(PrototypeCommand.BuildRoad);
            Require(candidate.RoadOwnerId == human.PlayerId &&
                    human.Prestige == prestigeBefore + state.Config.MajorRoadPrestige,
                    "Destroying and rebuilding road four farmed the same prestige milestone.");
        }

        private static void VerifyPrestigeVictory(GuardianGameController controller)
        {
            GameState canonicalState = GuardianRules.CreateInitialState(
                Array.Empty<PlayerState>(), new GameConfig { PrestigeVictoryTarget = 99 });
            Require(GuardianRules.PrestigeVictoryTarget == 20 &&
                    canonicalState.Config.PrestigeVictoryTarget == 20 &&
                    controller.PrestigeVictoryTarget == 20,
                "The prestige victory target was not canonically fixed at 20.");

            StartAndConfirmGame(controller, 3);
            controller.NextPhase();
            controller.NextPhase();
            GameState state = controller.State;
            GameState coreFixture = JsonUtility.FromJson<GameState>(JsonUtility.ToJson(state));
            coreFixture.Phase = GamePhase.Action;
            ConfigureVictoryPrestigeFixture(coreFixture,
                new Dictionary<int, int> { { 0, 20 } });
            Require(!GuardianRules.EvaluateVictory(coreFixture).IsGameOver,
                "Prestige 20 ended the game before RoundEnd settlement.");
            coreFixture.Phase = GamePhase.RoundEnd;
            ConfigureVictoryPrestigeFixture(coreFixture,
                new Dictionary<int, int> { { 0, 19 } });
            Require(!GuardianRules.EvaluateVictory(coreFixture).IsGameOver,
                "Prestige below 20 ended the game.");
            coreFixture.FindPlayer(0).Prestige = 999;
            foreach (TileState tile in coreFixture.Tiles.Where(tile =>
                         tile.StructureOwnerId == 0))
            {
                tile.Structure = StructureType.None;
                tile.StructureOwnerId = -1;
            }
            Require(GuardianRules.CalculateVictoryPrestige(coreFixture, 0) == 0 &&
                    !GuardianRules.EvaluateVictory(coreFixture).IsGameOver,
                "Historical territory prestige still counted after every scoring territory was lost.");
            ConfigureVictoryPrestigeFixture(coreFixture,
                new Dictionary<int, int> { { 0, 20 } });
            VictoryResult individualCore = GuardianRules.EvaluateVictory(coreFixture);
            Require(individualCore.IsGameOver &&
                    individualCore.Status == VictoryStatus.IndividualVictory &&
                    individualCore.WinnerPlayerIds.SequenceEqual(new[] { 0 }),
                "Core did not resolve a sole prestige leader as an individual victory.");
            ConfigureVictoryPrestigeFixture(coreFixture,
                new Dictionary<int, int> { { 0, 20 }, { 1, 20 } });
            coreFixture.FindPlayer(1).Resources = new ResourceWallet(99, 99, 99, 99, 99);
            VictoryResult sharedCore = GuardianRules.EvaluateVictory(coreFixture);
            Require(sharedCore.IsGameOver && sharedCore.Status == VictoryStatus.Tie &&
                    sharedCore.WinnerPlayerIds.SequenceEqual(new[] { 0, 1 }),
                "Core used secondary ranking fields instead of shared highest prestige.");

            ConfigureVictoryPrestigeFixture(state,
                new Dictionary<int, int> { { 0, 19 }, { 1, 20 }, { 2, 19 } });
            foreach (PlayerState player in state.Players) player.ActionsRemaining = 0;
            Require(!controller.IsGameOver && state.Phase == GamePhase.Action,
                "An AI reaching prestige 20 ended the game during the Action phase.");
            controller.NextPhase();
            Require(controller.IsGameOver && state.Phase == GamePhase.Finished &&
                    controller.CurrentVictoryResult.Status == VictoryStatus.IndividualVictory &&
                    controller.CurrentVictoryResult.WinnerPlayerIds.SequenceEqual(new[] { 1 }) &&
                    controller.ResultTitle == "패배" &&
                    controller.ResultBody.Contains(state.FindPlayer(1).DisplayName +
                                                     " · 명성 1위로 승리했습니다.") &&
                    controller.ResultBody.Contains("명성 20점 이상"),
                "RoundEnd did not finalize an AI prestige leader as a human-perspective defeat.");

            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianPrestigeVictory-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "prestige-save.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            bool originalFocusPause = GetPrivateField<bool>(controller, "isActionTimerFocusPaused");
            try
            {
                Directory.CreateDirectory(testDirectory);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                StartAndConfirmGame(controller, 3);
                GetPrivateField<List<string>>(controller, "logs").Insert(0,
                    "keep-v5-prestige-log");
                controller.State.Config.PrestigeVictoryTarget = 0;
                InvokePrivate<object>(controller, "SaveGame");
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                controller.ReturnToMenu();
                string v5Json = File.ReadAllText(testSavePath)
                    .Replace("\"SaveVersion\": 8", "\"SaveVersion\": 5");
                Require(v5Json.Contains("\"SaveVersion\": 5") &&
                        v5Json.Contains("\"PrestigeVictoryTarget\": 0"),
                    "The v5 prestige-config migration fixture was not constructed.");
                File.WriteAllText(testSavePath, v5Json);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.ResumeGame();

                PrestigeSaveProbe upgraded = JsonUtility.FromJson<PrestigeSaveProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame && !controller.IsGameOver &&
                        controller.State.Config.PrestigeVictoryTarget == 20 &&
                        upgraded != null && upgraded.SaveVersion == 8 &&
                        upgraded.State?.Config?.PrestigeVictoryTarget == 20 &&
                        upgraded.Logs.Contains("keep-v5-prestige-log"),
                    "A normal v5 save did not preserve logs and atomically normalize to v6/20.");

                controller.NextPhase();
                controller.NextPhase();
                state = controller.State;
                PlayerState human = state.FindPlayer(0);
                PlayerState ai = state.FindPlayer(1);
                foreach (PlayerState player in state.Players)
                {
                    player.Prestige = 0;
                    player.CompletedPersonalGoals = 0;
                    player.ActionsRemaining = 0;
                }
                TileState humanHome = state.Tiles.First(tile =>
                    GuardianRules.GetTerritoryOwnerId(state, tile) == human.PlayerId);
                human.Units = new List<UnitStack>
                {
                    new UnitStack(human.PlayerId, humanHome.Coord, UnitType.Militia, 5),
                };
                ConfigureVictoryPrestigeFixture(state,
                    new Dictionary<int, int> { { human.PlayerId, 18 }, { ai.PlayerId, 20 } });
                human.Prestige = 18;
                ai.Prestige = 20;
                state.ActionTimeRemainingSeconds = 0.25f;
                SetPrivateField(controller, "isActionTimerFocusPaused", false);
                controller.TickActionTimer(1f);

                VictoryResult settledVictory = controller.CurrentVictoryResult;
                Require(controller.IsGameOver && state.Phase == GamePhase.Finished &&
                        human.CompletedPersonalGoals == 1 && human.Prestige == 20 &&
                        settledVictory.Status == VictoryStatus.Tie &&
                        settledVictory.WinnerPlayerIds.SequenceEqual(new[] { 0, 1 }) &&
                        controller.ResultTitle == "공동 승리" &&
                        controller.ResultBody.Contains("승리 왕국:") &&
                        controller.ResultBody.Contains(human.DisplayName + " · 명성 20") &&
                        controller.ResultBody.Contains(ai.DisplayName + " · 명성 20") &&
                        !controller.ResultBody.Contains("1. ") &&
                        state.ActionTimeRemainingSeconds == 0f,
                    "Timer-driven RoundEnd did not include personal goals in a shared prestige victory.");
                int logsAfterVictory = controller.Logs.Count;
                string resultBody = controller.ResultBody;
                controller.TickActionTimer(1f);
                Require(controller.Logs.Count == logsAfterVictory &&
                        controller.ResultBody == resultBody,
                    "A repeated timer tick duplicated a terminal prestige result.");

                GuardianCliGameOperationResult snapshot = GuardianCliCommands.Snapshot(
                    controller, "prestige_victory_test", true, "snapshot");
                Require(snapshot.IsGameOver && snapshot.PrestigeVictoryTarget == 20 &&
                        snapshot.VictoryStatus == VictoryStatus.Tie.ToString() &&
                        snapshot.WinnerPlayerIds.SequenceEqual(new[] { 0, 1 }) &&
                        snapshot.ResultTitle == "공동 승리" && snapshot.ResultBody == resultBody,
                    "CLI snapshot did not expose the prestige target and terminal result.");

                int goalsBeforeResume = human.CompletedPersonalGoals;
                controller.ReturnToMenu();
                Require(!controller.HasGame && !controller.IsGameOver &&
                        string.IsNullOrEmpty(controller.ResultTitle) &&
                        string.IsNullOrEmpty(controller.ResultBody),
                    "ReturnToMenu retained a stale terminal prestige result.");
                controller.ResumeGame();
                Require(controller.IsGameOver && controller.State.Phase == GamePhase.Finished &&
                        controller.State.Config.PrestigeVictoryTarget == 20 &&
                        controller.State.FindPlayer(0).CompletedPersonalGoals == goalsBeforeResume &&
                        controller.ResultTitle == "공동 승리" &&
                        controller.ResultBody == resultBody,
                    "A v8 Finished save did not restore its prestige result idempotently. " +
                    "GameOver=" + controller.IsGameOver + ", phase=" + controller.State.Phase +
                    ", score0=" + GuardianRules.CalculateVictoryPrestige(controller.State, 0) +
                    ", score1=" + GuardianRules.CalculateVictoryPrestige(controller.State, 1) +
                    ", title=" + controller.ResultTitle + ", sameBody=" +
                    (controller.ResultBody == resultBody));

                controller.ReturnToMenu();
                string legacyFinishedJson = File.ReadAllText(testSavePath)
                    .Replace("\"SaveVersion\": 8", "\"SaveVersion\": 5");
                PrestigeSaveProbe legacyFinishedProbe =
                    JsonUtility.FromJson<PrestigeSaveProbe>(legacyFinishedJson);
                Require(legacyFinishedProbe != null && legacyFinishedProbe.SaveVersion == 5 &&
                        legacyFinishedProbe.State.Phase == GamePhase.Finished &&
                        legacyFinishedProbe.State.FindPlayer(0).Prestige == 20,
                    "The pre-v6 Finished prestige fixture was not constructed.");
                File.WriteAllText(testSavePath, legacyFinishedJson);
                controller.ResumeGame();
                upgraded = JsonUtility.FromJson<PrestigeSaveProbe>(File.ReadAllText(testSavePath));
                Require(controller.IsGameOver && controller.State.Phase == GamePhase.Finished &&
                        controller.State.FindPlayer(0).CompletedPersonalGoals == goalsBeforeResume &&
                        upgraded != null && upgraded.SaveVersion == 8 &&
                        controller.ResultBody == resultBody,
                    "A pre-v6 Finished save was not safely re-evaluated without duplicate settlement.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                SetPrivateField(controller, "isActionTimerFocusPaused", originalFocusPause);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyUnlimitedSandboxProgression(GuardianGameController controller)
        {
            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            Require(state.Config.RoundLimit == 0 && controller.MaxRounds == 0 &&
                    !controller.HasRoundLimit && !controller.InvaderSystemEnabled,
                "The sandbox did not expose unlimited rounds with the legacy system disabled.");

            state.RoundNumber = 12;
            state.Phase = GamePhase.RoundEnd;
            controller.NextPhase();
            Require(state.RoundNumber == 13 && state.Phase == GamePhase.Production &&
                    !controller.IsGameOver,
                "The sandbox did not continue beyond round 12.");
            controller.NextPhase();
            controller.NextPhase();
            controller.NextPhase();
            Require(state.RoundNumber == 13 && state.Phase == GamePhase.RoundEnd &&
                    state.Invaders.Count == 0 && state.Threat == 0 &&
                    !state.CapitalFallen && !state.CommanderDefeated,
                "The simplified phase loop created legacy runtime state.");
            controller.NextPhase();
            Require(state.RoundNumber == 14 && state.Phase == GamePhase.Production,
                "The simplified phase loop did not begin the next round.");

            state.RoundNumber = int.MaxValue;
            state.Phase = GamePhase.RoundEnd;
            controller.NextPhase();
            Require(state.RoundNumber == int.MaxValue && state.Phase == GamePhase.Production,
                "The unlimited round counter overflowed instead of saturating safely.");

            PlayerState ai = state.FindPlayer(1);
            ai.Resources = new ResourceWallet(500, 500, 500, 500, 500);
            state.RoundNumber = 100;
            for (int iteration = 0; iteration < 3; iteration++)
            {
                ai.ActionsRemaining = 20;
                InvokePrivate<object>(controller, "RunAiTurns");
            }
            Require(ai.Units.Sum(stack => Mathf.Max(0, stack.Count)) <= 12,
                "High-round AI kept recruiting units beyond the PvP attrition cap.");
        }

        private static void VerifyUnlimitedCounterPersistence(
            GuardianGameController controller)
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianUnlimitedCounter-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "unlimited-counter.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            bool originalTemporaryPersistence =
                GetPrivateField<bool>(controller, "allowTemporaryTestPersistence");
            try
            {
                Directory.CreateDirectory(testDirectory);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                StartAndConfirmGame(controller, 3);

                GameState state = controller.State;
                state.Phase = GamePhase.Production;
                state.RoundNumber = 1_000_001;
                state.MercenaryRaidOrdinal = 1_000_001;
                InvokePrivate<object>(controller, "SaveGame");
                controller.ReturnToMenu();
                controller.ResumeGame();
                Require(controller.HasGame && controller.State.RoundNumber == 1_000_001 &&
                        controller.State.MercenaryRaidOrdinal == 1_000_001,
                    "An unlimited game could not resume after its lifecycle counters passed one million.");

                controller.State.RoundNumber = int.MaxValue;
                controller.State.MercenaryRaidOrdinal = int.MaxValue;
                InvokePrivate<object>(controller, "SaveGame");
                controller.ReturnToMenu();
                controller.ResumeGame();
                Require(controller.HasGame && controller.State.RoundNumber == int.MaxValue &&
                        controller.State.MercenaryRaidOrdinal == int.MaxValue,
                    "Saturated unlimited-game counters could not survive save and resume.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                controller.ReturnToMenu();
                SetPrivateField(controller, "savePath", originalSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence",
                    originalTemporaryPersistence);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyInvaderSystemDisabledAndLegacyMigration(
            GuardianGameController controller)
        {
            GameState compatibilityState = GuardianRules.CreateInitialState(
                Array.Empty<PlayerState>(), new GameConfig());
            compatibilityState.Threat = compatibilityState.Config.MaximumThreat;
            compatibilityState.CapitalFallen = true;
            compatibilityState.CommanderDefeated = true;
            Require(!GuardianRules.EvaluateVictory(compatibilityState).IsGameOver,
                "Legacy invasion flags still ended a core game.");

            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianNoInvaders-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "legacy-invasion.json");
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            GamePhase[] legacyPhases =
            {
                GamePhase.Combat,
                GamePhase.Invader,
                GamePhase.Finished,
                GamePhase.Finished,
            };
            bool[] legacyLossWasUnsettled = { false, false, true, false };
            try
            {
                Directory.CreateDirectory(testDirectory);
                for (int fixtureIndex = 0; fixtureIndex < legacyPhases.Length; fixtureIndex++)
                {
                    SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                    GamePhase legacyPhase = legacyPhases[fixtureIndex];
                    bool lossWasUnsettled = legacyLossWasUnsettled[fixtureIndex];
                    StartAndConfirmGame(controller, 3);
                    GameState state = controller.State;
                    state.Phase = legacyPhase;
                    state.RoundNumber = 13;
                    state.Config.RoundLimit = 12;
                    state.Threat = lossWasUnsettled ? state.Config.MaximumThreat : 37;
                    state.CapitalFallen = lossWasUnsettled;
                    state.CommanderDefeated = !lossWasUnsettled;
                    PlayerState human = state.FindPlayer(0);
                    human.DefenseContribution = 99;
                    human.Resources.Food = 10;
                    human.Prestige = 0;
                    human.CompletedPersonalGoals = 0;
                    human.Units.Clear();
                    HexCoord humanHome = state.Tiles.First(tile =>
                        tile.StructureOwnerId == human.PlayerId).Coord;
                    human.Units.Add(new UnitStack(human.PlayerId, humanHome,
                        UnitType.Militia, 5));
                    TileState legacyTile = state.Tiles.First(tile => !tile.IsCapital);
                    legacyTile.IsInvaderOccupied = true;
                    legacyTile.FortressDelayRemaining = 2;
                    state.Invaders.Add(new InvaderState(77, InvaderType.Commander,
                        legacyTile.Coord, state.Config.CommanderStats.MaxHealth));
                    string stateJson = JsonUtility.ToJson(state);
                    File.WriteAllText(testSavePath, "{\"SaveVersion\":2,\"State\":" + stateJson +
                        ",\"SelectedTileIndex\":" + controller.SelectedTileIndex +
                        ",\"NextInvaderId\":88,\"LastPlayerCount\":3," +
                        "\"Logs\":[\"legacy invader combat threat\"]," +
                        "\"TradedPartnerIdsThisTradePhase\":[],\"HighestRoadCounts\":[]}");
                    SetPrivateField(controller, "savePath", testSavePath);
                    controller.ReturnToMenu();
                    SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                    controller.ResumeGame();

                    state = controller.State;
                    human = state.FindPlayer(0);
                    bool expectedSettlement = legacyPhase == GamePhase.Combat ||
                                              legacyPhase == GamePhase.Invader ||
                                              lossWasUnsettled;
                    Require(controller.HasGame && !controller.IsGameOver &&
                            state.Phase == GamePhase.RoundEnd && state.RoundNumber == 13 &&
                            state.Config.RoundLimit == 0 && controller.MaxRounds == 0 &&
                            state.Invaders.Count == 0 && state.Threat == 0 &&
                            !state.CapitalFallen && !state.CommanderDefeated &&
                            state.Players.All(player => player.DefenseContribution == 0) &&
                            state.Tiles.All(tile => !tile.IsInvaderOccupied &&
                                                    tile.FortressDelayRemaining == 0) &&
                            GetPrivateField<int>(controller, "nextInvaderId") == 1,
                        "A legacy " + legacyPhase + " save retained removed runtime state.");
                    Require(controller.Logs.Any(log => log.Contains("침략자 없는")) &&
                            controller.Logs.All(log => !log.Contains("legacy invader")),
                        "Legacy invasion logs were not replaced by the one-time migration notice.");
                    Require(human.Resources.Food == 10 &&
                            human.GetUnitCount(UnitType.Militia) == 5 &&
                            human.CompletedPersonalGoals == (expectedSettlement ? 1 : 0) &&
                            human.Prestige == (expectedSettlement
                                ? state.Config.PersonalGoalPrestige
                                : 0),
                        "Legacy " + legacyPhase +
                        (lossWasUnsettled ? " immediate-loss" : string.Empty) +
                        " settlement migration was skipped or applied at the wrong time.");

                    int foodAfterMigration = human.Resources.Food;
                    int goalsAfterMigration = human.CompletedPersonalGoals;
                    int prestigeAfterMigration = human.Prestige;
                    string migratedJson = File.ReadAllText(testSavePath);
                    SaveVersionProbe migratedProbe = JsonUtility.FromJson<SaveVersionProbe>(migratedJson);
                    Require(migratedProbe != null && migratedProbe.SaveVersion == 8 &&
                            !migratedJson.Contains("legacy invader") &&
                            controller.Logs.Count(log => log.Contains("침략자 없는")) == 1,
                        "Resume did not immediately replace the v2 save with normalized v8 data.");
                    controller.ReturnToMenu();
                    controller.ResumeGame();
                    state = controller.State;
                    human = state.FindPlayer(0);
                    Require(state.Phase == GamePhase.RoundEnd &&
                            human.Resources.Food == foodAfterMigration &&
                            human.CompletedPersonalGoals == goalsAfterMigration &&
                            human.Prestige == prestigeAfterMigration,
                        "A normalized v8 save repeated legacy round settlement on resume.");
                    Require(controller.Logs.Count(log => log.Contains("침략자 없는")) == 1,
                        "The one-time invasion migration notice was lost or duplicated for a v8 save.");
                }
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifySaveSlotAndLegacyStrategicMigration(
            GuardianGameController controller)
        {
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            int originalActiveSlot = GetPrivateField<int>(controller, "activeSaveSlot");
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianStrategicSlots-" + Guid.NewGuid().ToString("N"));
            string testSlotPath = Path.Combine(testDirectory, "slot-2.json");
            try
            {
                Directory.CreateDirectory(testDirectory);
                SetPrivateField(controller, "savePath", testSlotPath);
                SetPrivateField(controller, "activeSaveSlot", 2);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                StartAndConfirmGame(controller, 4);
                // StartNewGame resets the active slot to autosave, so re-select the isolated
                // logical slot before exercising the public current-slot operation.
                SetPrivateField(controller, "activeSaveSlot", 2);
                SetPrivateField(controller, "savePath", testSlotPath);
                Require(controller.TrySaveCurrentGame(out
                            GuardianGameController.PersistenceOperationResult saveResult) &&
                        saveResult.Success && saveResult.SlotIndex == 2 &&
                        saveResult.Operation ==
                            GuardianGameController.PersistenceOperation.Save &&
                        File.Exists(testSlotPath) && controller.ActiveSaveSlot == 2,
                    "An isolated manual save slot did not report a successful save operation.");
                SaveBoundaryProbe saved = JsonUtility.FromJson<SaveBoundaryProbe>(
                    File.ReadAllText(testSlotPath));
                Require(saved != null && saved.SaveVersion == 8 && saved.SaveSlot == 2 &&
                        saved.SavedAtUtcTicks > 0 && saved.State?.Players?.Count == 4,
                    "Manual-slot envelope metadata did not persist slot, time, version, and game summary.");

                IReadOnlyList<GuardianGameController.SaveSlotMetadata> publicSlots =
                    controller.GetSaveSlots();
                Require(publicSlots.Count == 4 &&
                        publicSlots.Select(slot => slot.SlotIndex)
                            .SequenceEqual(new[] { 0, 1, 2, 3 }) &&
                        publicSlots.Select(slot => slot.Path)
                            .Distinct(StringComparer.OrdinalIgnoreCase).Count() == 4 &&
                        !controller.TrySaveToSlot(-1, out
                            GuardianGameController.PersistenceOperationResult lowSlotFailure) &&
                        !controller.TrySaveToSlot(4, out
                            GuardianGameController.PersistenceOperationResult highSlotFailure) &&
                        !lowSlotFailure.Success && !highSlotFailure.Success,
                    "Save-slot enumeration or 0..3 boundary validation was incorrect.");

                PlayerState legacyHuman = saved.State.FindPlayer(0);
                legacyHuman.TechnologiesResearched = 5;
                legacyHuman.ResearchedTechnologies = null;
                saved.State.TerrainGenerationVersion = 0;
                foreach (TileState tile in saved.State.Tiles)
                {
                    tile.HasExplicitTerrain = false;
                    tile.Terrain = TerrainType.Plains;
                    tile.CitySpecialization = CitySpecialization.None;
                }
                saved.State.Config.MercenaryMaximumRange = 0;
                saved.State.Config.MercenaryGarrisonDefenseThreshold = 0;
                saved.State.Config.FriendlyRoadMovementCost = 0;
                saved.State.Config.ArcherMinimumKingdomAttackRange = 0;
                saved.SaveVersion = 7;
                File.WriteAllText(testSlotPath, JsonUtility.ToJson(saved, true));
                controller.ResumeGame();

                GameState migratedState = controller.State;
                PlayerState migratedHuman = migratedState.FindPlayer(0);
                SaveBoundaryProbe upgraded = JsonUtility.FromJson<SaveBoundaryProbe>(
                    File.ReadAllText(testSlotPath));
                TechnologyId[] expectedLegacyTechnologies = GuardianRules
                    .GetTechnologyDefinitions().Take(5).Select(item => item.Id).ToArray();
                Require(controller.HasGame && controller.ActiveSaveSlot == 2 &&
                        migratedHuman.ResearchedTechnologies.SequenceEqual(
                            expectedLegacyTechnologies) &&
                        migratedHuman.TechnologiesResearched == 5 &&
                        migratedState.Tiles.All(tile => tile.HasExplicitTerrain &&
                            Enum.IsDefined(typeof(TerrainType), tile.Terrain)) &&
                        migratedState.Config.MercenaryMaximumRange == 3 &&
                        migratedState.Config.MercenaryGarrisonDefenseThreshold == 4 &&
                        migratedState.Config.FriendlyRoadMovementCost == 1 &&
                        migratedState.Config.ArcherMinimumKingdomAttackRange >= 2 &&
                        upgraded != null && upgraded.SaveVersion == 8 &&
                        upgraded.SaveSlot == 2 && upgraded.State.TerrainGenerationVersion ==
                            GuardianRules.CurrentTerrainGenerationVersion &&
                        controller.LastPersistenceResult.Success &&
                        controller.LastPersistenceResult.Operation ==
                            GuardianGameController.PersistenceOperation.Load,
                    "Legacy technology/terrain/strategic settings were not migrated and re-saved in the selected slot.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                SetPrivateField(controller, "activeSaveSlot", originalActiveSlot);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyAtomicSaveReplacement()
        {
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianSmoke-" + Guid.NewGuid().ToString("N"));
            string destinationPath = Path.Combine(testDirectory, "save.json");
            try
            {
                Directory.CreateDirectory(testDirectory);
                InvokePrivateStatic("WriteAtomicTextFile", destinationPath, "first-save");
                Require(File.ReadAllText(destinationPath) == "first-save" &&
                        !File.Exists(destinationPath + ".tmp"),
                    "The first atomic save was not committed cleanly.");

                InvokePrivateStatic("WriteAtomicTextFile", destinationPath, "second-save");
                Require(File.ReadAllText(destinationPath) == "second-save" &&
                        File.ReadAllText(destinationPath + ".bak") == "first-save" &&
                        !File.Exists(destinationPath + ".tmp"),
                    "Atomic replacement did not retain the previous valid save as backup.");
            }
            finally
            {
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static void VerifyRenderPipelineValidationContract()
        {
            RenderPipelineAsset graphicsPipeline = GraphicsSettings.defaultRenderPipeline;
            var qualityPipelines = Enumerable.Range(0, QualitySettings.names.Length)
                .Select(QualitySettings.GetRenderPipelineAssetAt)
                .ToList();
            IReadOnlyList<string> validErrors =
                GuardianProjectSetup.GetRenderPipelineValidationErrorsForTests(
                    graphicsPipeline, qualityPipelines);
            Require(validErrors.Count == 0,
                "The configured Graphics/Quality/Renderer2D pipeline did not validate: " +
                string.Join(" | ", validErrors));

            var missingQuality = qualityPipelines.ToList();
            if (missingQuality.Count > 0) missingQuality[0] = null;
            IReadOnlyList<string> invalidErrors =
                GuardianProjectSetup.GetRenderPipelineValidationErrorsForTests(
                    null, missingQuality);
            Require(invalidErrors.Any(error => error.Contains("Graphics Settings")) &&
                    (missingQuality.Count == 0 ||
                     invalidErrors.Any(error => error.Contains("Quality Settings"))),
                "Render-pipeline validation did not reject detached null assignments.");

            // The regression is pure: validation receives detached assignments and never
            // mutates the project's live Graphics/Quality settings.
            Require(GraphicsSettings.defaultRenderPipeline == graphicsPipeline &&
                    Enumerable.Range(0, QualitySettings.names.Length)
                        .Select(QualitySettings.GetRenderPipelineAssetAt)
                        .SequenceEqual(qualityPipelines),
                "Render-pipeline validation changed live project settings.");
        }

        private static void VerifySaveInputBoundaries(GuardianGameController controller)
        {
            string originalSavePath = GetPrivateField<string>(controller, "savePath");
            string testDirectory = Path.Combine(Path.GetTempPath(),
                "ContinentGuardianSaveBoundary-" + Guid.NewGuid().ToString("N"));
            string testSavePath = Path.Combine(testDirectory, "save.json");
            string backupPath = testSavePath + ".bak";
            try
            {
                Directory.CreateDirectory(testDirectory);
                SetPrivateField(controller, "savePath", testSavePath);
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                controller.StartNewGame(3);
                int startingTile = controller.GetStartingTerritoryCandidateIndices().First();
                controller.SelectTile(startingTile);
                controller.ConfirmStartingTerritory();
                InvokePrivate<object>(controller, "SaveGame");
                InvokePrivate<object>(controller, "SaveGame");
                Require(File.Exists(testSavePath) && File.Exists(backupPath),
                    "Save-boundary fixture did not create a valid main/backup pair.");

                string validJson = File.ReadAllText(testSavePath);
                string invalidMapJson = MutateSavedState(validJson,
                    state => state.Tiles[0].Coord = new HexCoord(999, 999));
                string invalidRoadRangeJson = MutateSavedEnvelope(validJson, probe =>
                    probe.HighestRoadCounts = new List<SaveBoundaryRoadCountRecord>
                    {
                        new SaveBoundaryRoadCountRecord
                        {
                            PlayerId = 0,
                            HighestRoadCount = probe.State.Tiles.Count + 1,
                        },
                    });
                string invalidRoadDuplicateJson = MutateSavedEnvelope(validJson, probe =>
                    probe.HighestRoadCounts = new List<SaveBoundaryRoadCountRecord>
                    {
                        new SaveBoundaryRoadCountRecord { PlayerId = 0, HighestRoadCount = 1 },
                        new SaveBoundaryRoadCountRecord { PlayerId = 0, HighestRoadCount = 2 },
                    });
                var invalidEnumSaves = new List<string>
                {
                    MutateSavedState(validJson, state => state.Phase = (GamePhase)99),
                    MutateSavedState(validJson,
                        state => state.FindPlayer(0).Trait = (KingdomTrait)99),
                    MutateSavedState(validJson,
                        state => state.FindPlayer(0).Units[0].Type = (UnitType)99),
                    MutateSavedState(validJson, state => state.Tiles[0].Region = (RegionType)99),
                    MutateSavedState(validJson,
                        state => state.Tiles.First(tile => tile.HasResource).Resource =
                            (ResourceType)99),
                    MutateSavedState(validJson,
                        state => state.Tiles[0].Structure = (StructureType)99),
                    MutateSavedState(validJson,
                        state => state.Tiles[0].Terrain = (TerrainType)99),
                    MutateSavedState(validJson,
                        state => state.Tiles[0].CitySpecialization =
                            (CitySpecialization)99),
                    MutateSavedState(validJson, state =>
                        state.FindPlayer(0).ResearchedTechnologies =
                            new List<TechnologyId> { (TechnologyId)99 }),
                    MutateSavedState(validJson, state =>
                        state.FindPlayer(0).ResearchedTechnologies =
                            new List<TechnologyId>
                            {
                                TechnologyId.OrganizedLabor,
                                TechnologyId.OrganizedLabor,
                            }),
                    MutateSavedState(validJson, state =>
                        state.Invaders.Add(new InvaderState(999, InvaderType.Scout,
                            state.Tiles[0].Coord, 1) { Type = (InvaderType)99 })),
                    MutateSavedState(validJson, state => state.Config.NeutralMarketRatio = 0),
                    MutateSavedState(validJson, state => state.Config.MarketBuildingRatio = -1),
                    MutateSavedState(validJson, state => state.Config.ActionsPerRound = 0),
                    MutateSavedState(validJson, state => state.Config.RoadCost.Wood = -1),
                    MutateSavedState(validJson, state => state.Config.ArcherStats.Attack = -1),
                    MutateSavedState(validJson, state => state.FindPlayer(0).Resources.Food = -1),
                    MutateSavedState(validJson, state => state.FindPlayer(0).ActionsRemaining = -1),
                    MutateSavedState(validJson, state => state.FindPlayer(0).Units[0].Count = -1),
                    MutateSavedState(validJson, state => state.MercenaryRaidOrdinal = -1),
                    MutateSavedState(validJson,
                        state => state.Tiles[0].ProductionDisabledRoundsRemaining = -1),
                    MutateSavedState(validJson, state =>
                    {
                        state.Config.MinimumPlayers = 0;
                        state.Config.MaximumPlayers = 100;
                        state.Players = state.Players.Take(1).ToList();
                    }),
                    invalidMapJson,
                    invalidRoadRangeJson,
                    invalidRoadDuplicateJson,
                    MutateSavedEnvelope(validJson, probe =>
                        probe.HighestRoadCounts = new List<SaveBoundaryRoadCountRecord>
                        {
                            new SaveBoundaryRoadCountRecord
                            {
                                PlayerId = 99,
                                HighestRoadCount = 1,
                            },
                        }),
                    MutateSavedEnvelope(validJson, probe =>
                        probe.HighestRoadCounts = new List<SaveBoundaryRoadCountRecord>
                        {
                            new SaveBoundaryRoadCountRecord
                            {
                                PlayerId = 0,
                                HighestRoadCount = -1,
                            },
                        }),
                    MutateSavedState(validJson, state =>
                    {
                        TileState resourceTile = state.Tiles.First(tile => tile.HasResource);
                        resourceTile.Resource = resourceTile.Resource == ResourceType.Wood
                            ? ResourceType.Food
                            : ResourceType.Wood;
                    }),
                };
                foreach (string invalidJson in invalidEnumSaves)
                {
                    File.WriteAllText(testSavePath, invalidJson);
                    RequireDetachedReadRejectsWithoutMutation(controller, testSavePath,
                        "An invalid serialized enum/economic value was accepted or changed runtime state.");
                }

                // A bad main save must fall back to the valid backup, normalize it, and
                // immediately replace the main with a current-version save.
                File.WriteAllText(testSavePath, "{broken-json");
                File.WriteAllText(backupPath, validJson);
                var backupMetadata = (GuardianGameController.SaveSlotMetadata)
                    InvokePrivateStatic("ReadSaveSlotMetadata", 2, testSavePath, false);
                Require(backupMetadata != null && backupMetadata.Exists &&
                        !backupMetadata.IsCorrupt && backupMetadata.UsesBackup &&
                        backupMetadata.RoundNumber >= 1,
                    "A valid .bak was not exposed as a selectable recovery slot when the main save was corrupt.");
                File.WriteAllText(testSavePath, invalidMapJson);
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                controller.ReturnToMenu();
                SetPrivateField(controller, "allowTemporaryTestPersistence", true);
                string recoveryMessage = string.Empty;
                Action<string> recoveryHandler = message => recoveryMessage = message ?? string.Empty;
                controller.MessageRaised += recoveryHandler;
                try
                {
                    controller.ResumeGame();
                }
                finally
                {
                    controller.MessageRaised -= recoveryHandler;
                }
                SaveVersionProbe recoveredProbe = JsonUtility.FromJson<SaveVersionProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame && recoveredProbe?.SaveVersion == 8 &&
                        controller.State.Players.SelectMany(player => player.Units)
                            .All(stack => Enum.IsDefined(typeof(UnitType), stack.Type)) &&
                        recoveryMessage.Contains("백업") &&
                        controller.Logs.Any(log => log.Contains("백업 저장")),
                    "An invalid map schema in the main save did not recover from the valid backup.");

                string recoveredJson = File.ReadAllText(testSavePath);
                File.WriteAllText(testSavePath, invalidRoadRangeJson);
                File.WriteAllText(backupPath, recoveredJson);
                controller.ResumeGame();
                SaveBoundaryProbe roadRecoveryProbe = JsonUtility.FromJson<SaveBoundaryProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame && roadRecoveryProbe?.HighestRoadCounts != null &&
                        roadRecoveryProbe.HighestRoadCounts.All(record => record != null &&
                            record.HighestRoadCount >= 0 &&
                            record.HighestRoadCount <= roadRecoveryProbe.State.Tiles.Count) &&
                        roadRecoveryProbe.HighestRoadCounts.Select(record => record.PlayerId)
                            .Distinct().Count() == roadRecoveryProbe.HighestRoadCounts.Count,
                    "An invalid road high-water main save did not recover from valid backup.");
                recoveredJson = File.ReadAllText(testSavePath);

                GameState roadPreservedState = controller.State;
                string roadPreservedLogs = string.Join("\n", controller.Logs);
                File.WriteAllText(testSavePath, invalidRoadRangeJson);
                File.WriteAllText(backupPath, invalidRoadDuplicateJson);
                controller.ResumeGame();
                Require(ReferenceEquals(controller.State, roadPreservedState) &&
                        string.Join("\n", controller.Logs) == roadPreservedLogs,
                    "Two invalid road high-water saves partially replaced runtime state.");
                File.WriteAllText(testSavePath, recoveredJson);
                File.WriteAllText(backupPath, recoveredJson);

                string futureJson = recoveredJson.Replace("\"SaveVersion\": 8",
                    "\"SaveVersion\": 9");
                Require(!string.Equals(futureJson, recoveredJson, StringComparison.Ordinal),
                    "Future-version fixture could not rewrite the save version.");
                File.WriteAllText(testSavePath, futureJson);
                File.WriteAllText(backupPath, recoveredJson);
                controller.ResumeGame();
                SaveVersionProbe futureRecoveryProbe = JsonUtility.FromJson<SaveVersionProbe>(
                    File.ReadAllText(testSavePath));
                Require(controller.HasGame && futureRecoveryProbe?.SaveVersion == 8 &&
                        controller.Logs.Any(log => log.Contains("백업 저장")),
                    "A future-version main save was accepted or downgraded instead of using backup.");

                // If neither candidate is readable, ResumeGame must preserve every observable
                // piece of the current runtime instead of partially committing the failed main.
                GameState preservedState = controller.State;
                GamePhase preservedPhase = preservedState.Phase;
                int preservedRound = preservedState.RoundNumber;
                int preservedSelection = controller.SelectedTileIndex;
                bool preservedGameOver = controller.IsGameOver;
                string preservedTitle = controller.ResultTitle;
                string preservedLogs = string.Join("\n", controller.Logs);
                File.WriteAllText(testSavePath, MutateSavedState(recoveredJson,
                    state => state.FindPlayer(0).Trait = (KingdomTrait)99));
                File.WriteAllText(backupPath, futureJson);
                string failureMessage = string.Empty;
                Action<string> failureHandler = message => failureMessage = message ?? string.Empty;
                controller.MessageRaised += failureHandler;
                try
                {
                    controller.ResumeGame();
                }
                finally
                {
                    controller.MessageRaised -= failureHandler;
                }
                Require(ReferenceEquals(controller.State, preservedState) && controller.HasGame &&
                        controller.State.Phase == preservedPhase &&
                        controller.State.RoundNumber == preservedRound &&
                        controller.SelectedTileIndex == preservedSelection &&
                        controller.IsGameOver == preservedGameOver &&
                        controller.ResultTitle == preservedTitle &&
                        string.Join("\n", controller.Logs) == preservedLogs &&
                        failureMessage.Contains("불러오지 못"),
                    "Two invalid/future saves partially replaced the running game.");
            }
            finally
            {
                SetPrivateField(controller, "allowTemporaryTestPersistence", false);
                SetPrivateField(controller, "savePath", originalSavePath);
                if (Directory.Exists(testDirectory)) Directory.Delete(testDirectory, true);
            }
        }

        private static string MutateSavedState(string validJson, Action<GameState> mutation)
        {
            SaveBoundaryProbe probe = JsonUtility.FromJson<SaveBoundaryProbe>(validJson);
            Require(probe?.State != null, "Save-boundary fixture could not parse valid state.");
            mutation(probe.State);
            return JsonUtility.ToJson(probe, true);
        }

        private static string MutateSavedEnvelope(string validJson,
            Action<SaveBoundaryProbe> mutation)
        {
            SaveBoundaryProbe probe = JsonUtility.FromJson<SaveBoundaryProbe>(validJson);
            Require(probe?.State != null, "Save-boundary fixture could not parse valid envelope.");
            mutation(probe);
            return JsonUtility.ToJson(probe, true);
        }

        private static void VerifyNumericSaturation(GuardianGameController controller)
        {
            var wallet = new ResourceWallet(0, int.MaxValue, 0, 0, 0);
            wallet.Add(ResourceType.Food, 1);
            wallet.Add(new ResourceWallet(0, int.MaxValue, 0, 0, 0));
            Require(wallet.Food == int.MaxValue && wallet.Total == int.MaxValue,
                "ResourceWallet additions or Total wrapped past Int32.MaxValue.");

            StartAndConfirmGame(controller, 3);
            GameState state = controller.State;
            PlayerState human = state.FindPlayer(0);
            TileState foodTile = state.Tiles.First(tile => tile.HasResource &&
                tile.Resource == ResourceType.Food &&
                GuardianRules.GetTerritoryOwnerId(state, tile) < 0);
            foodTile.RoadOwnerId = 0;
            foodTile.Structure = StructureType.None;
            foodTile.StructureOwnerId = -1;
            human.Resources.Food = int.MaxValue;
            state.Phase = GamePhase.Production;
            InvokePrivate<ProductionResult>(controller, "ResolveProduction");
            Require(human.Resources.Food == int.MaxValue,
                "Production wrapped an Int32.MaxValue food wallet to zero/negative.");

            human.Prestige = int.MaxValue;
            GuardianRules.AwardPrestige(human, GameActionType.BuildSettlement, state.Config);
            Require(human.Prestige == int.MaxValue &&
                    GuardianRules.SaturatingAddCounter(int.MaxValue, 1) == int.MaxValue,
                "Prestige/counter rewards did not saturate at Int32.MaxValue.");
        }

        private static void RequireDetachedReadRejectsWithoutMutation(
            GuardianGameController controller, string path, string message)
        {
            GameState previousState = controller.State;
            string previousLogs = string.Join("\n", controller.Logs);
            bool previousGameOver = controller.IsGameOver;
            string previousTitle = controller.ResultTitle;
            bool rejected = false;
            try
            {
                InvokePrivate<object>(controller, "ReadAndNormalizeSaveEnvelope", path);
            }
            catch (TargetInvocationException exception)
            {
                rejected = exception.InnerException is InvalidDataException;
            }
            Require(rejected && ReferenceEquals(controller.State, previousState) &&
                    string.Join("\n", controller.Logs) == previousLogs &&
                    controller.IsGameOver == previousGameOver &&
                    controller.ResultTitle == previousTitle,
                message);
        }

        private static void ResetPvPBoard(GameState state)
        {
            Require(state?.Tiles != null && state.Players != null,
                "PvP fixture requires a running game.");
            state.Phase = GamePhase.Action;
            state.ActionTimeRemainingSeconds = state.Config.ActionPhaseTimeLimitSeconds;
            List<TileState> canonicalTiles = state.MapSeed == 0
                ? GuardianRules.CreateLegacyCompatibleMap(state.Config)
                : state.MapGenerationVersion == GuardianRules.LegacyBalancedMapGenerationVersion
                    ? GuardianRules.CreateLegacyBalancedRandomMap(state.Config, state.MapSeed)
                    : GuardianRules.CreateRandomMap(state.Config, state.MapSeed);
            Dictionary<HexCoord, TileState> canonicalMap = canonicalTiles
                .ToDictionary(tile => tile.Coord);
            foreach (TileState tile in state.Tiles)
            {
                Require(canonicalMap.TryGetValue(tile.Coord, out TileState canonicalTile),
                    "PvP fixture contains a noncanonical map coordinate.");
                tile.Region = canonicalTile.Region;
                tile.IsCapital = canonicalTile.IsCapital;
                tile.HasResource = canonicalTile.HasResource;
                tile.Resource = canonicalTile.Resource;
                // PvP tests below exercise the former region-only defense values unless a
                // fixture explicitly opts into the new terrain layer. This keeps random
                // terrain from changing deterministic casualty expectations.
                tile.Terrain = TerrainType.Plains;
                tile.HasExplicitTerrain = false;
                tile.RoadOwnerId = -1;
                tile.Structure = StructureType.None;
                tile.StructureOwnerId = -1;
                tile.CitySpecialization = CitySpecialization.None;
                tile.ProductionDisabledRoundsRemaining = 0;
            }
            foreach (PlayerState player in state.Players)
            {
                player.Units = new List<UnitStack>();
                player.ActionsRemaining = 5;
                player.Resources = new ResourceWallet(100, 100, 100, 100, 100);
            }
        }

        private static int FindTileIndex(GameState state, HexCoord coord)
        {
            return state?.Tiles == null ? -1 : state.Tiles.FindIndex(tile =>
                tile != null && tile.Coord == coord);
        }

        private static string KingdomAttackSignature(KingdomAttackResult result)
        {
            string attackers = string.Join(",", (result.AttackerCasualties ??
                    new List<KingdomAttackCasualty>())
                .OrderBy(item => item.PlayerId).ThenBy(item => item.Coord)
                .ThenBy(item => item.UnitType)
                .Select(item => item.PlayerId + ":" + item.Coord + ":" +
                                item.UnitType + ":" + item.Count));
            string defenders = string.Join(",", (result.DefenderCasualties ??
                    new List<KingdomAttackCasualty>())
                .OrderBy(item => item.PlayerId).ThenBy(item => item.Coord)
                .ThenBy(item => item.UnitType)
                .Select(item => item.PlayerId + ":" + item.Coord + ":" +
                                item.UnitType + ":" + item.Count));
            return result.Success + "|" + result.AttackPower + "|" + result.DefensePower +
                   "|" + result.DefenderAttackPower + "|" + result.AttackersWon + "|" +
                   result.SurvivingAttackerCount + "|" + result.SurvivingDefenderCount + "|" +
                   attackers + "|" + defenders;
        }

        private static bool HasCanonicalPvPUnits(GameState state)
        {
            if (state?.Players == null || state.Tiles == null) return false;
            foreach (PlayerState player in state.Players)
            {
                if (player?.Units == null || player.Units.Any(stack => stack == null ||
                        stack.Count <= 0 || stack.PlayerId != player.PlayerId))
                {
                    return false;
                }
                if (player.Units.GroupBy(stack => new { stack.Coord, stack.Type })
                    .Any(group => group.Count() != 1))
                {
                    return false;
                }
            }
            foreach (TileState tile in state.Tiles)
            {
                int[] owners = state.Players.Where(player => player.Units.Any(stack =>
                        stack.Coord == tile.Coord))
                    .Select(player => player.PlayerId).Distinct().ToArray();
                int territoryOwner = GuardianRules.GetTerritoryOwnerId(state, tile);
                if (owners.Length > 1 || (owners.Length == 1 && territoryOwner >= 0 &&
                                          owners[0] != territoryOwner))
                {
                    return false;
                }
            }
            return true;
        }

        private static string PvPUnitSignature(GameState state)
        {
            return string.Join("|", state.Players.OrderBy(player => player.PlayerId)
                .SelectMany(player => player.Units.OrderBy(stack => stack.Coord)
                    .ThenBy(stack => stack.Type)
                    .Select(stack => player.PlayerId + ":" + stack.Coord + ":" +
                                     stack.Type + ":" + stack.Count)));
        }

        private static void SetPlayerRoad(GameState state, HexCoord coord, int playerId)
        {
            TileState tile = state.FindTile(coord);
            Require(tile != null, "Road test tile " + coord + " is missing.");
            tile.Structure = StructureType.None;
            tile.StructureOwnerId = -1;
            tile.RoadOwnerId = playerId;
        }

        private static void ConfigureOwnedStructure(TileState tile, int playerId,
            StructureType structure)
        {
            Require(tile != null && structure != StructureType.None &&
                    structure != StructureType.Road,
                "Recruitment fixture requires a productive owned structure.");
            tile.RoadOwnerId = playerId;
            tile.StructureOwnerId = playerId;
            tile.Structure = structure;
        }

        private static void ConfigureVictoryPrestigeFixture(GameState state,
            IDictionary<int, int> scores)
        {
            Require(state?.Tiles != null && state.Players != null,
                "Victory-prestige fixture requires a complete game state.");
            foreach (TileState tile in state.Tiles)
            {
                tile.RoadOwnerId = -1;
                tile.Structure = StructureType.None;
                tile.StructureOwnerId = -1;
            }
            foreach (PlayerState player in state.Players)
            {
                int requested = scores != null && scores.TryGetValue(player.PlayerId,
                    out int score) ? Math.Max(0, score) : 0;
                player.Prestige = requested;
                player.TechnologiesResearched = 0;
                player.ResearchedTechnologies = new List<TechnologyId>();
                player.CompletedPersonalGoals = 0;
            }

            var reservedTileIndices = new HashSet<int>();
            foreach (PlayerState player in state.Players)
            {
                if (player?.Units == null) continue;
                foreach (HexCoord coord in player.Units.Where(stack => stack != null &&
                             stack.Count > 0).Select(stack => stack.Coord).Distinct())
                {
                    int index = state.Tiles.FindIndex(tile => tile != null && tile.Coord == coord);
                    if (index >= 0) reservedTileIndices.Add(index);
                }
            }

            var remainingScores = (scores ?? new Dictionary<int, int>())
                .ToDictionary(pair => pair.Key, pair => Math.Max(0, pair.Value));
            foreach (PlayerState player in state.Players.OrderBy(item => item.PlayerId))
            {
                if (!remainingScores.TryGetValue(player.PlayerId, out int remaining) ||
                    remaining <= 0 || player.Units == null) continue;
                foreach (HexCoord coord in player.Units.Where(stack => stack != null &&
                             stack.Count > 0).Select(stack => stack.Coord).Distinct())
                {
                    int index = state.Tiles.FindIndex(tile => tile != null && tile.Coord == coord);
                    if (index < 0) continue;
                    TileState tile = state.Tiles[index];
                    tile.Structure = StructureType.Settlement;
                    tile.StructureOwnerId = player.PlayerId;
                    tile.RoadOwnerId = -1;
                    remaining--;
                    if (remaining <= 0) break;
                }
                remainingScores[player.PlayerId] = remaining;
            }

            int tileIndex = 0;
            foreach (KeyValuePair<int, int> entry in (scores ??
                         new Dictionary<int, int>()).OrderBy(pair => pair.Key))
            {
                int remaining = remainingScores.TryGetValue(entry.Key, out int value)
                    ? value
                    : 0;
                for (int i = 0; i < remaining; i++)
                {
                    while (tileIndex < state.Tiles.Count &&
                           reservedTileIndices.Contains(tileIndex)) tileIndex++;
                    Require(tileIndex < state.Tiles.Count,
                        "Victory-prestige fixture exhausted map tiles.");
                    TileState tile = state.Tiles[tileIndex++];
                    tile.Structure = StructureType.Settlement;
                    tile.StructureOwnerId = entry.Key;
                    tile.RoadOwnerId = -1;
                }
            }

            foreach (KeyValuePair<int, int> entry in scores ??
                         new Dictionary<int, int>())
            {
                Require(GuardianRules.CalculateVictoryPrestige(state, entry.Key) ==
                        Math.Max(0, entry.Value),
                    "Victory-prestige fixture did not create the requested current-board score.");
            }
        }

        private static void ConfigureProductionTile(TileState tile, ResourceType resource,
            int roadOwnerId = -1, StructureType structure = StructureType.None,
            int structureOwnerId = -1, bool occupied = false)
        {
            Require(tile != null, "Production fixture tile is missing.");
            tile.HasResource = true;
            tile.Resource = resource;
            tile.RoadOwnerId = roadOwnerId;
            tile.Structure = structure;
            tile.StructureOwnerId = structureOwnerId;
            tile.IsInvaderOccupied = occupied;
        }

        private static string ProductionSignature(ProductionResult result)
        {
            Require(result != null && result.Grants != null,
                "Production preview returned no result.");
            return string.Join("|", result.Grants.Select(grant =>
                grant.PlayerId + ":" + grant.SourceTile.Q + "," + grant.SourceTile.R + ":" +
                grant.Resource + ":" + grant.Amount));
        }

        private static void RequireProductionGrant(ProductionResult result, TileState tile,
            int playerId, ResourceType resource, int amount, string label)
        {
            ProductionGrant[] grants = result.Grants
                .Where(grant => grant.SourceTile == tile.Coord)
                .ToArray();
            Require(grants.Length == 1 && grants[0].PlayerId == playerId &&
                    grants[0].Resource == resource && grants[0].Amount == amount,
                label + " did not create exactly one expected production grant.");
        }

        private static T InvokePrivate<T>(GuardianGameController controller, string methodName,
            params object[] arguments)
        {
            MethodInfo method = typeof(GuardianGameController).GetMethod(methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Require(method != null, "Missing controller method: " + methodName);
            object result = method.Invoke(controller, arguments);
            return result == null ? default(T) : (T)result;
        }

        private static object InvokePrivateStatic(string methodName, params object[] arguments)
        {
            MethodInfo method = typeof(GuardianGameController).GetMethod(methodName,
                BindingFlags.Static | BindingFlags.NonPublic);
            Require(method != null, "Missing static controller method: " + methodName);
            return method.Invoke(null, arguments);
        }

        private static T GetPrivateField<T>(GuardianGameController controller, string fieldName)
        {
            FieldInfo field = typeof(GuardianGameController).GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Require(field != null, "Missing controller field: " + fieldName);
            return (T)field.GetValue(controller);
        }

        private static void SetPrivateField<T>(GuardianGameController controller,
            string fieldName, T value)
        {
            FieldInfo field = typeof(GuardianGameController).GetField(fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Require(field != null, "Missing controller field: " + fieldName);
            field.SetValue(controller, value);
        }

        [Serializable]
        private sealed class SaveVersionProbe
        {
            public int SaveVersion;
        }

        [Serializable]
        private sealed class SaveBoundaryProbe
        {
            public int SaveVersion;
            public GameState State;
            public int SelectedTileIndex;
            public int NextInvaderId;
            public int LastPlayerCount;
            public List<string> Logs = new List<string>();
            public List<int> TradedPartnerIdsThisTradePhase = new List<int>();
            public List<SaveBoundaryRoadCountRecord> HighestRoadCounts =
                new List<SaveBoundaryRoadCountRecord>();
            public int SaveSlot;
            public long SavedAtUtcTicks;
            public GuardianGameController.AiDifficulty AiDifficulty;
            public long NextAiActionEventSequence = 1L;
        }

        [Serializable]
        private sealed class SaveBoundaryRoadCountRecord
        {
            public int PlayerId;
            public int HighestRoadCount;
        }

        [Serializable]
        private sealed class PrestigeSaveProbe
        {
            public int SaveVersion;
            public GameState State;
            public List<string> Logs = new List<string>();
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }
    }
}
