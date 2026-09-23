using System;
using System.Collections.Generic;
using System.Linq;

namespace ContinentGuardian
{
    /// <summary>
    /// Deterministic game-domain rules. This class has no Unity scene, input, time, or random dependency.
    /// </summary>
    public static class GuardianRules
    {
        public const int PrestigeVictoryTarget = 20;
        public const int KnightRecruitmentInfluenceRequirement = 3;
        public const int MilitaryRecruitmentIronDiscount = 1;
        public const int KingdomAttackActionCost = 2;

        public const int MercenaryHireIronCost = 3;
        public const int MercenaryBlockadeProductionCount = 2;
        public const int DefaultMercenaryMaximumRange = 3;
        public const int DefaultMercenaryGarrisonDefenseThreshold = 4;
        public const int DefaultMovementPointScale = 4;
        public const int DefaultOuterTerrainMovementCost = 2;
        public const int DefaultDevelopedTerrainMovementCost = 2;
        public const int DefaultCentralTerrainMovementCost = 4;
        public const int DefaultFriendlyRoadMovementCost = 1;
        public const int DefaultArcherKingdomAttackRange = 2;
        public const int CurrentTerrainGenerationVersion = 1;
        public const int DefaultMapSeed = 1;
        public const int LegacyBalancedMapGenerationVersion = 1;
        public const int ReducedKnowledgeMapGenerationVersion = 2;
        public const int CurrentMapGenerationVersion = ReducedKnowledgeMapGenerationVersion;
        public const int RadiusFourKnowledgeTileCount = 10;

        private static readonly HexCoord[] NeighborDirections =
        {
            new HexCoord(1, 0),
            new HexCoord(1, -1),
            new HexCoord(0, -1),
            new HexCoord(-1, 0),
            new HexCoord(-1, 1),
            new HexCoord(0, 1)
        };

        private static readonly ResourceType[] DevelopedResourceSequence =
        {
            ResourceType.Wood, ResourceType.Food, ResourceType.Stone,
            ResourceType.Food, ResourceType.Iron, ResourceType.Wood,
            ResourceType.Knowledge, ResourceType.Stone, ResourceType.Food,
            ResourceType.Wood, ResourceType.Iron, ResourceType.Food
        };

        private static readonly ResourceType[] OuterResourceSequence =
        {
            ResourceType.Iron, ResourceType.Knowledge, ResourceType.Wood,
            ResourceType.Stone, ResourceType.Food, ResourceType.Knowledge,
            ResourceType.Iron, ResourceType.Food
        };

        private static readonly ResourceType[] AllResourceTypes =
        {
            ResourceType.Wood, ResourceType.Food, ResourceType.Stone,
            ResourceType.Iron, ResourceType.Knowledge
        };

        private static readonly TechnologyDefinition[] TechnologyDefinitions =
        {
            CreateTechnologyDefinition(TechnologyId.OrganizedLabor,
                TechnologyBranch.Economy, 1, "조직 노동", "정착지와 도시의 생산 기반을 정비합니다."),
            CreateTechnologyDefinition(TechnologyId.TradeNetwork,
                TechnologyBranch.Economy, 2, "교역망", "시장과 도로를 연결해 교역 효율을 높입니다.",
                TechnologyId.OrganizedLabor),
            CreateTechnologyDefinition(TechnologyId.Currency,
                TechnologyBranch.Economy, 3, "화폐", "전문화 시장의 최종 교환 효율을 해금합니다.",
                TechnologyId.TradeNetwork),
            CreateTechnologyDefinition(TechnologyId.Logistics,
                TechnologyBranch.Military, 1, "군수학", "도로를 이용한 병력 운용을 개선합니다."),
            CreateTechnologyDefinition(TechnologyId.CompositeBow,
                TechnologyBranch.Military, 2, "복합궁", "궁병대가 먼 타일의 전투를 지원합니다.",
                TechnologyId.Logistics),
            CreateTechnologyDefinition(TechnologyId.Chivalry,
                TechnologyBranch.Military, 3, "기사도", "기사단 중심의 기동전을 완성합니다.",
                TechnologyId.CompositeBow),
            CreateTechnologyDefinition(TechnologyId.Masonry,
                TechnologyBranch.Defense, 1, "석조술", "도시와 요새의 방어 기반을 강화합니다."),
            CreateTechnologyDefinition(TechnologyId.Fortification,
                TechnologyBranch.Defense, 2, "축성술", "요새와 주둔군의 방어 체계를 확립합니다.",
                TechnologyId.Masonry),
            CreateTechnologyDefinition(TechnologyId.StandingGuard,
                TechnologyBranch.Defense, 3, "상비 수비대", "용병 약탈과 기습에 대응하는 수비망을 완성합니다.",
                TechnologyId.Fortification),
        };

        public static GameConfig DefaultConfig()
        {
            return new GameConfig();
        }

        public static GameState CreateInitialState(IList<PlayerState> players,
            GameConfig config = null, int mapSeed = DefaultMapSeed)
        {
            GameConfig effectiveConfig = config == null ? new GameConfig() : config.Copy();
            effectiveConfig.RoundLimit = 0;
            effectiveConfig.PrestigeVictoryTarget = PrestigeVictoryTarget;
            NormalizeRecruitmentConfig(effectiveConfig);
            NormalizeStrategicConfig(effectiveConfig);
            GameState state = new GameState();
            state.Config = effectiveConfig;
            state.RoundNumber = 1;
            state.Phase = GamePhase.Setup;
            state.ActivePlayerId = -1;
            state.Threat = 0;
            state.MapSeed = mapSeed;
            state.MapGenerationVersion = CurrentMapGenerationVersion;
            state.TerrainGenerationVersion = CurrentTerrainGenerationVersion;
            state.Tiles = CreateRandomMap(effectiveConfig, mapSeed);
            state.Players = new List<PlayerState>();
            state.Invaders = new List<InvaderState>();

            if (players != null)
            {
                for (int i = 0; i < players.Count; i++)
                {
                    PlayerState player = players[i];
                    if (player == null)
                    {
                        continue;
                    }

                    EnsurePlayerCollections(player);
                    player.ActionsRemaining = effectiveConfig.ActionsPerRound;
                    state.Players.Add(player);
                }
            }

            if (state.Players.Count > 0)
            {
                state.ActivePlayerId = state.Players[0].PlayerId;
            }

            return state;
        }

        public static ResourceWallet GetStructureCost(StructureType type, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            switch (type)
            {
                case StructureType.None: return new ResourceWallet();
                case StructureType.Road: return CopyWallet(effectiveConfig.RoadCost);
                case StructureType.Settlement: return CopyWallet(effectiveConfig.SettlementCost);
                case StructureType.City: return CopyWallet(effectiveConfig.CityCost);
                case StructureType.Fortress: return CopyWallet(effectiveConfig.FortressCost);
                default: throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public static ResourceWallet GetUnitCost(UnitType type, GameConfig config = null)
        {
            switch (type)
            {
                case UnitType.Militia: return new ResourceWallet(0, 2, 0, 1, 0);
                case UnitType.Archer: return new ResourceWallet(1, 2, 0, 1, 0);
                case UnitType.Knight: return new ResourceWallet(0, 2, 0, 3, 1);
                default: throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public static ResourceWallet GetUnitCost(UnitType type, PlayerState player, GameConfig config = null)
        {
            return GetUnitCost(type, player, null, config);
        }

        public static ResourceWallet GetUnitCost(UnitType type, PlayerState player,
            TileState recruitmentTile, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            ResourceWallet cost = GetUnitCost(type, effectiveConfig);
            int ironDiscount = player != null && player.Trait == KingdomTrait.Military
                ? MilitaryRecruitmentIronDiscount
                : 0;
            if (recruitmentTile != null && recruitmentTile.Structure == StructureType.City &&
                recruitmentTile.StructureOwnerId == player?.PlayerId &&
                recruitmentTile.CitySpecialization == CitySpecialization.Barracks)
            {
                ironDiscount = SafePowerSum(ironDiscount,
                    PositiveOrDefault(effectiveConfig.BarracksRecruitmentIronDiscount, 1));
            }
            cost.Iron = Math.Max(0, cost.Iron - ironDiscount);
            return cost;
        }

        public static void NormalizeRecruitmentConfig(GameConfig config)
        {
            if (config == null) return;
            config.MilitiaCost = GetUnitCost(UnitType.Militia);
            config.ArcherCost = GetUnitCost(UnitType.Archer);
            config.KnightCost = GetUnitCost(UnitType.Knight);
            config.MilitaryIronDiscount = MilitaryRecruitmentIronDiscount;
        }

        /// <summary>
        /// Restores non-zero defaults for fields missing from legacy JSON while preserving
        /// intentional positive custom values.
        /// </summary>
        public static void NormalizeStrategicConfig(GameConfig config)
        {
            if (config == null) return;
            config.MercenaryMaximumRange = PositiveOrDefault(config.MercenaryMaximumRange,
                DefaultMercenaryMaximumRange);
            config.MercenaryGarrisonDefenseThreshold = PositiveOrDefault(
                config.MercenaryGarrisonDefenseThreshold,
                DefaultMercenaryGarrisonDefenseThreshold);
            config.MovementPointScale = Math.Max(DefaultMovementPointScale,
                config.MovementPointScale);
            config.OuterTerrainMovementCost = PositiveOrDefault(
                config.OuterTerrainMovementCost, DefaultOuterTerrainMovementCost);
            config.DevelopedTerrainMovementCost = PositiveOrDefault(
                config.DevelopedTerrainMovementCost, DefaultDevelopedTerrainMovementCost);
            config.CentralTerrainMovementCost = PositiveOrDefault(
                config.CentralTerrainMovementCost, DefaultCentralTerrainMovementCost);
            config.FriendlyRoadMovementCost = PositiveOrDefault(
                config.FriendlyRoadMovementCost, DefaultFriendlyRoadMovementCost);
            config.ArcherMinimumKingdomAttackRange = PositiveOrDefault(
                config.ArcherMinimumKingdomAttackRange, DefaultArcherKingdomAttackRange);
            config.PlainsTerrainMovementCost = PositiveOrDefault(
                config.PlainsTerrainMovementCost, 2);
            config.ForestTerrainMovementCost = PositiveOrDefault(
                config.ForestTerrainMovementCost, 3);
            config.HillsTerrainMovementCost = PositiveOrDefault(
                config.HillsTerrainMovementCost, 4);
            config.MarshTerrainMovementCost = PositiveOrDefault(
                config.MarshTerrainMovementCost, 4);
            config.CoastTerrainMovementCost = PositiveOrDefault(
                config.CoastTerrainMovementCost, 2);
            config.PlainsTerrainDefenseBonus = Math.Max(0,
                config.PlainsTerrainDefenseBonus);
            config.ForestTerrainDefenseBonus = config.ForestTerrainDefenseBonus > 0
                ? config.ForestTerrainDefenseBonus
                : 1;
            config.HillsTerrainDefenseBonus = config.HillsTerrainDefenseBonus > 0
                ? config.HillsTerrainDefenseBonus
                : 2;
            config.MarshTerrainDefenseBonus = config.MarshTerrainDefenseBonus > 0
                ? config.MarshTerrainDefenseBonus
                : 1;
            config.CoastTerrainDefenseBonus = Math.Max(0,
                config.CoastTerrainDefenseBonus);
            config.BarracksRecruitmentIronDiscount = PositiveOrDefault(
                config.BarracksRecruitmentIronDiscount, 1);
            config.AcademyResearchKnowledgeDiscount = PositiveOrDefault(
                config.AcademyResearchKnowledgeDiscount, 1);
            if (config.ArcherStats == null) config.ArcherStats = new UnitStats(3, 1, 1,
                DefaultArcherKingdomAttackRange, 0);
            config.ArcherStats.Range = Math.Max(config.ArcherStats.Range,
                config.ArcherMinimumKingdomAttackRange);
        }

        public static bool IsRecruitmentConfigCanonical(GameConfig config)
        {
            return config != null &&
                   Equals(config.MilitiaCost, GetUnitCost(UnitType.Militia)) &&
                   Equals(config.ArcherCost, GetUnitCost(UnitType.Archer)) &&
                   Equals(config.KnightCost, GetUnitCost(UnitType.Knight)) &&
                   config.MilitaryIronDiscount == MilitaryRecruitmentIronDiscount;
        }

        public static bool CanRecruit(GameState state, int playerId, int tileIndex,
            UnitType unitType, out string failureReason)
        {
            failureReason = string.Empty;
            if (state == null || state.Players == null || state.Tiles == null)
            {
                failureReason = "게임 상태가 준비되지 않았습니다.";
                return false;
            }
            if (state.Phase != GamePhase.Action)
            {
                failureReason = "모집은 행동 단계에서만 가능합니다.";
                return false;
            }
            PlayerState player = state.FindPlayer(playerId);
            if (player == null)
            {
                failureReason = "모집할 왕국을 찾을 수 없습니다.";
                return false;
            }
            if (player.ActionsRemaining <= 0)
            {
                failureReason = "남은 행동력이 없습니다.";
                return false;
            }
            if (tileIndex < 0 || tileIndex >= state.Tiles.Count || state.Tiles[tileIndex] == null)
            {
                failureReason = "모집할 타일을 선택하세요.";
                return false;
            }
            if (!Enum.IsDefined(typeof(UnitType), unitType))
            {
                failureReason = "지원하지 않는 병종입니다.";
                return false;
            }

            TileState tile = state.Tiles[tileIndex];
            bool ownsStructure = tile.StructureOwnerId == playerId;
            if (ownsStructure && tile.Structure == StructureType.Fortress)
            {
                failureReason = "요새에서는 병력을 모집할 수 없습니다.";
                return false;
            }
            if (unitType == UnitType.Knight)
            {
                if (!ownsStructure || tile.Structure != StructureType.City)
                {
                    failureReason = "기사단은 자신의 도시에서만 모집할 수 있습니다.";
                    return false;
                }
                if (player.Influence < KnightRecruitmentInfluenceRequirement)
                {
                    failureReason = "기사단 모집에는 영향력 3 이상이 필요합니다.";
                    return false;
                }
            }
            else if (!ownsStructure ||
                     (tile.Structure != StructureType.Settlement &&
                      tile.Structure != StructureType.City))
            {
                failureReason = "민병대와 궁병대는 자신의 정착지 또는 도시에서만 모집할 수 있습니다.";
                return false;
            }

            long existingCount = player.Units == null ? 0L : player.Units
                .Where(stack => stack != null && stack.Coord == tile.Coord &&
                                stack.Type == unitType && stack.Count > 0)
                .Sum(stack => (long)stack.Count);
            if (existingCount >= int.MaxValue)
            {
                failureReason = "이 타일의 해당 병력 수가 상한에 도달했습니다.";
                return false;
            }

            ResourceWallet cost = GetUnitCost(unitType, player, tile, state.Config);
            if (player.Resources == null || !player.Resources.CanAfford(cost))
            {
                failureReason = "모집 비용이 부족합니다.";
                return false;
            }
            return true;
        }

        public static bool RecruitUnit(GameState state, int playerId, int tileIndex,
            UnitType unitType, out string failureReason)
        {
            if (!CanRecruit(state, playerId, tileIndex, unitType, out failureReason))
            {
                return false;
            }

            PlayerState player = state.FindPlayer(playerId);
            TileState tile = state.Tiles[tileIndex];
            ResourceWallet cost = GetUnitCost(unitType, player, tile, state.Config);
            if (!player.Resources.TrySpend(cost))
            {
                failureReason = "모집 비용이 부족합니다.";
                return false;
            }

            player.Units = player.Units ?? new List<UnitStack>();
            player.Units.Add(new UnitStack(player.PlayerId, tile.Coord, unitType, 1));
            player.ActionsRemaining--;
            CanonicalizePlayerUnitStacks(player);
            return true;
        }

        public static bool CanSpecializeCity(GameState state, int playerId, int tileIndex,
            CitySpecialization specialization, out string failureReason)
        {
            failureReason = string.Empty;
            if (state == null || state.Phase != GamePhase.Action)
            {
                failureReason = "도시 전문화는 행동 단계에서만 가능합니다.";
                return false;
            }
            PlayerState player = state.FindPlayer(playerId);
            if (player == null || player.ActionsRemaining <= 0)
            {
                failureReason = player == null ? "왕국을 찾을 수 없습니다." : "남은 행동력이 없습니다.";
                return false;
            }
            if (state.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count ||
                state.Tiles[tileIndex] == null)
            {
                failureReason = "전문화할 도시를 선택하세요.";
                return false;
            }
            if (!Enum.IsDefined(typeof(CitySpecialization), specialization) ||
                specialization == CitySpecialization.None)
            {
                failureReason = "시장, 병영, 학술원 중 하나를 선택하세요.";
                return false;
            }
            TileState tile = state.Tiles[tileIndex];
            if (tile.Structure != StructureType.City || tile.StructureOwnerId != playerId)
            {
                failureReason = "자신의 도시만 전문화할 수 있습니다.";
                return false;
            }
            if (tile.CitySpecialization != CitySpecialization.None)
            {
                failureReason = "이미 전문화된 도시입니다.";
                return false;
            }
            return true;
        }

        public static bool SpecializeCity(GameState state, int playerId, int tileIndex,
            CitySpecialization specialization, out string failureReason)
        {
            if (!CanSpecializeCity(state, playerId, tileIndex, specialization,
                    out failureReason))
            {
                return false;
            }
            state.Tiles[tileIndex].CitySpecialization = specialization;
            state.FindPlayer(playerId).ActionsRemaining--;
            return true;
        }

        public static int GetMarketRatio(PlayerState player, TileState city,
            GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            if (city != null && city.Structure == StructureType.City &&
                city.StructureOwnerId == player?.PlayerId &&
                city.CitySpecialization == CitySpecialization.Market)
            {
                return PositiveOrDefault(effectiveConfig.SpecializedMarketRatio, 2);
            }
            if (HasTechnologyEffect(player, TechnologyId.Currency))
            {
                return PositiveOrDefault(effectiveConfig.SpecializedMarketRatio, 2);
            }
            return HasTechnologyEffect(player, TechnologyId.TradeNetwork) ||
                   (player != null && player.TechnologiesResearched >= 3)
                ? PositiveOrDefault(effectiveConfig.MarketBuildingRatio, 3)
                : PositiveOrDefault(effectiveConfig.NeutralMarketRatio, 4);
        }

        public static int GetMarketRatio(GameState state, int playerId)
        {
            PlayerState player = state?.FindPlayer(playerId);
            TileState market = GetOwnedCityOrNull(state, playerId, -1,
                CitySpecialization.Market);
            return GetMarketRatio(player, market, state?.Config);
        }

        public static ResourceWallet GetTechnologyCost(GameConfig config = null)
        {
            return CopyWallet(ConfigOrDefault(config).TechnologyCost);
        }

        public static ResourceWallet GetTechnologyCost(PlayerState player, GameConfig config = null)
        {
            return GetTechnologyCost(player, null, config);
        }

        public static ResourceWallet GetTechnologyCost(PlayerState player, TileState researchCity,
            GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            ResourceWallet cost = GetTechnologyCost(effectiveConfig);
            int discount = player != null && player.Trait == KingdomTrait.Scholarship
                ? Math.Max(0, effectiveConfig.ScholarshipKnowledgeDiscount)
                : 0;
            if (researchCity != null && researchCity.Structure == StructureType.City &&
                researchCity.StructureOwnerId == player?.PlayerId &&
                researchCity.CitySpecialization == CitySpecialization.Academy)
            {
                discount = SafePowerSum(discount,
                    PositiveOrDefault(effectiveConfig.AcademyResearchKnowledgeDiscount, 1));
            }
            cost.Knowledge = Math.Max(0, cost.Knowledge - discount);
            return cost;
        }

        public static TechnologyDefinition GetTechnologyDefinition(TechnologyId technologyId)
        {
            for (int i = 0; i < TechnologyDefinitions.Length; i++)
            {
                if (TechnologyDefinitions[i].Id == technologyId)
                {
                    return TechnologyDefinitions[i].Copy();
                }
            }
            return null;
        }

        public static List<TechnologyDefinition> GetTechnologyDefinitions()
        {
            return TechnologyDefinitions.Select(definition => definition.Copy()).ToList();
        }

        public static List<TechnologyDefinition> GetTechnologyDefinitions(
            TechnologyBranch branch)
        {
            return TechnologyDefinitions
                .Where(definition => definition.Branch == branch)
                .OrderBy(definition => definition.Tier)
                .Select(definition => definition.Copy())
                .ToList();
        }

        public static bool HasResearchedTechnology(PlayerState player,
            TechnologyId technologyId)
        {
            if (player == null) return false;
            if (player.ResearchedTechnologies != null &&
                player.ResearchedTechnologies.Contains(technologyId))
            {
                return true;
            }
            if (player.ResearchedTechnologies != null &&
                player.ResearchedTechnologies.Count > 0)
            {
                return false;
            }
            int legacyOrdinal = Array.FindIndex(TechnologyDefinitions,
                definition => definition.Id == technologyId);
            return legacyOrdinal >= 0 && legacyOrdinal < player.TechnologiesResearched;
        }

        public static bool HasTechnologyEffect(PlayerState player,
            TechnologyId technologyId)
        {
            return HasResearchedTechnology(player, technologyId);
        }

        /// <summary>
        /// Converts the former linear count to the deterministic economy, military, defense
        /// ordering used by the exact list. Call once while loading a save. It is idempotent.
        /// </summary>
        public static void NormalizeTechnologyProgress(PlayerState player)
        {
            if (player == null) return;
            if (player.ResearchedTechnologies == null)
            {
                player.ResearchedTechnologies = new List<TechnologyId>();
            }
            int legacyCount = Math.Min(Math.Max(0, player.TechnologiesResearched),
                TechnologyDefinitions.Length);
            if (player.ResearchedTechnologies.Count == 0 && legacyCount > 0)
            {
                for (int i = 0; i < legacyCount; i++)
                {
                    player.ResearchedTechnologies.Add(TechnologyDefinitions[i].Id);
                }
            }
            player.ResearchedTechnologies = player.ResearchedTechnologies
                .Where(item => GetTechnologyDefinition(item) != null)
                .Distinct()
                .OrderBy(item => item)
                .ToList();
            player.TechnologiesResearched = Math.Max(player.TechnologiesResearched,
                player.ResearchedTechnologies.Count);
        }

        public static bool CanResearchTechnology(GameState state, int playerId,
            TechnologyId technologyId, out string failureReason)
        {
            return CanResearchTechnology(state, playerId, technologyId, -1,
                out failureReason);
        }

        public static bool CanResearchTechnology(GameState state, int playerId,
            TechnologyId technologyId, int academyTileIndex, out string failureReason)
        {
            failureReason = string.Empty;
            if (state == null || state.Phase != GamePhase.Action)
            {
                failureReason = "기술 연구는 행동 단계에서만 가능합니다.";
                return false;
            }
            PlayerState player = state.FindPlayer(playerId);
            if (player == null || player.ActionsRemaining <= 0)
            {
                failureReason = player == null ? "왕국을 찾을 수 없습니다." : "남은 행동력이 없습니다.";
                return false;
            }
            TechnologyDefinition definition = GetTechnologyDefinition(technologyId);
            if (definition == null)
            {
                failureReason = "지원하지 않는 기술입니다.";
                return false;
            }
            if (HasResearchedTechnology(player, technologyId))
            {
                failureReason = "이미 연구한 기술입니다.";
                return false;
            }
            if (Math.Max(0, player.TechnologiesResearched) >= TechnologyDefinitions.Length)
            {
                failureReason = "모든 기술을 연구했습니다.";
                return false;
            }
            bool legacyProgressCanSatisfyPrerequisite =
                (player.ResearchedTechnologies == null ||
                 player.ResearchedTechnologies.Count == 0) &&
                player.TechnologiesResearched >= definition.Tier - 1;
            if (definition.HasPrerequisite &&
                !HasResearchedTechnology(player, definition.Prerequisite) &&
                !legacyProgressCanSatisfyPrerequisite)
            {
                TechnologyDefinition prerequisite = GetTechnologyDefinition(
                    definition.Prerequisite);
                failureReason = "선행 기술 " + (prerequisite?.DisplayName ?? string.Empty) +
                                " 연구가 필요합니다.";
                return false;
            }

            TileState academy = GetOwnedCityOrNull(state, playerId, academyTileIndex,
                CitySpecialization.Academy);
            ResourceWallet cost = GetTechnologyCost(player, academy, state.Config);
            if (player.Resources == null || !player.Resources.CanAfford(cost))
            {
                failureReason = "기술 연구 비용이 부족합니다.";
                return false;
            }
            return true;
        }

        public static bool ResearchTechnology(GameState state, int playerId,
            TechnologyId technologyId, out string failureReason)
        {
            return ResearchTechnology(state, playerId, technologyId, -1,
                out failureReason);
        }

        public static bool ResearchTechnology(GameState state, int playerId,
            TechnologyId technologyId, int academyTileIndex, out string failureReason)
        {
            if (!CanResearchTechnology(state, playerId, technologyId, academyTileIndex,
                    out failureReason))
            {
                return false;
            }
            PlayerState player = state.FindPlayer(playerId);
            TileState academy = GetOwnedCityOrNull(state, playerId, academyTileIndex,
                CitySpecialization.Academy);
            ResourceWallet cost = GetTechnologyCost(player, academy, state.Config);
            if (!player.Resources.TrySpend(cost))
            {
                failureReason = "기술 연구 비용이 부족합니다.";
                return false;
            }
            if (player.ResearchedTechnologies == null)
            {
                player.ResearchedTechnologies = new List<TechnologyId>();
            }
            NormalizeTechnologyProgress(player);
            player.ResearchedTechnologies.Add(technologyId);
            player.ResearchedTechnologies = player.ResearchedTechnologies.Distinct()
                .OrderBy(item => item)
                .ToList();
            player.TechnologiesResearched = SaturatingAddCounter(
                player.TechnologiesResearched, 1);
            player.Prestige = SaturatingAddCounter(player.Prestige,
                Math.Max(0, ConfigOrDefault(state.Config).TechnologyPrestige));
            player.ActionsRemaining--;
            return true;
        }

        public static ResourceWallet GetActionCost(GameActionType action, PlayerState player = null,
            GameConfig config = null)
        {
            switch (action)
            {
                case GameActionType.BuildRoad:
                    return GetStructureCost(StructureType.Road, config);
                case GameActionType.BuildSettlement:
                    return GetStructureCost(StructureType.Settlement, config);
                case GameActionType.UpgradeCity:
                    return GetStructureCost(StructureType.City, config);
                case GameActionType.BuildFortress:
                    return GetStructureCost(StructureType.Fortress, config);
                case GameActionType.RecruitMilitia:
                    return GetUnitCost(UnitType.Militia, player, config);
                case GameActionType.RecruitArcher:
                    return GetUnitCost(UnitType.Archer, player, config);
                case GameActionType.RecruitKnight:
                    return GetUnitCost(UnitType.Knight, player, config);
                case GameActionType.ResearchTechnology:
                    return GetTechnologyCost(player, config);
                case GameActionType.HireMercenaries:
                    return new ResourceWallet(0, 0, 0, MercenaryHireIronCost, 0);
                case GameActionType.AttackKingdom:
                    return new ResourceWallet();
                default:
                    return new ResourceWallet();
            }
        }

        public static bool CanAfford(ResourceWallet wallet, ResourceWallet cost)
        {
            return wallet != null && wallet.CanAfford(cost);
        }

        public static bool CanAfford(PlayerState player, ResourceWallet cost)
        {
            return player != null && CanAfford(player.Resources, cost);
        }

        public static bool TryPay(ResourceWallet wallet, ResourceWallet cost)
        {
            return wallet != null && wallet.TrySpend(cost);
        }

        public static bool TryPay(PlayerState player, ResourceWallet cost)
        {
            return player != null && TryPay(player.Resources, cost);
        }

        public static List<HexCoord> GetNeighbors(HexCoord coord)
        {
            List<HexCoord> neighbors = new List<HexCoord>(NeighborDirections.Length);
            for (int i = 0; i < NeighborDirections.Length; i++)
            {
                neighbors.Add(coord + NeighborDirections[i]);
            }

            return neighbors;
        }

        public static int Distance(HexCoord a, HexCoord b)
        {
            int dq = Math.Abs(a.Q - b.Q);
            int dr = Math.Abs(a.R - b.R);
            int ds = Math.Abs(a.S - b.S);
            return Math.Max(dq, Math.Max(dr, ds));
        }

        public static bool IsWithinRadius(HexCoord coord, int radius)
        {
            return Distance(new HexCoord(0, 0), coord) <= Math.Max(0, radius);
        }

        public static List<TileState> CreateFixedMap(int radius)
        {
            GameConfig config = new GameConfig();
            config.MapRadius = radius;
            return CreateRandomMap(config, DefaultMapSeed);
        }

        public static List<TileState> CreateFixedMap(GameConfig config = null)
        {
            return CreateRandomMap(config, DefaultMapSeed);
        }

        /// <summary>
        /// Creates a capital-free resource map. Geometry is fixed, while resource positions are
        /// deterministically shuffled from the supplied seed so saves can reproduce and validate
        /// the exact layout. Radius-four maps use 10 knowledge tiles while the outer starting
        /// ring remains evenly distributed across all five resource types.
        /// </summary>
        public static List<TileState> CreateRandomMap(GameConfig config, int mapSeed)
        {
            return CreateResourceMap(config, mapSeed, true);
        }

        /// <summary>
        /// Reconstructs the original evenly distributed seeded map used before knowledge was
        /// reduced on radius-four boards. Existing saves keep this layout exactly.
        /// </summary>
        public static List<TileState> CreateLegacyBalancedRandomMap(
            GameConfig config, int mapSeed)
        {
            return CreateResourceMap(config, mapSeed, false);
        }

        private static List<TileState> CreateResourceMap(
            GameConfig config, int mapSeed, bool reduceRadiusFourKnowledge)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            int radius = effectiveConfig.MapRadius == 4 ? 4 : 3;
            List<HexCoord> coordinates = CreateMapCoordinates(radius);
            int outerTileCount = coordinates.Count(coord =>
                Distance(new HexCoord(0, 0), coord) == radius);
            uint randomState = CreateMapRandomState(mapSeed);
            uint terrainRandomState = CreateMapRandomState(unchecked(mapSeed ^
                (int)0x6D2B79F5u));
            var resourceOrder = AllResourceTypes.ToList();
            Shuffle(resourceOrder, ref randomState);

            Dictionary<ResourceType, int> totalCounts = CreateBalancedResourceCounts(
                coordinates.Count, resourceOrder);
            if (reduceRadiusFourKnowledge && radius == 4)
            {
                ReduceKnowledgeAndRedistribute(
                    totalCounts, RadiusFourKnowledgeTileCount, resourceOrder);
            }
            Dictionary<ResourceType, int> outerCounts = CreateBalancedResourceCounts(
                outerTileCount, resourceOrder);
            var outerResources = new List<ResourceType>(outerTileCount);
            var innerResources = new List<ResourceType>(coordinates.Count - outerTileCount);
            for (int resourceIndex = 0; resourceIndex < AllResourceTypes.Length; resourceIndex++)
            {
                ResourceType resource = AllResourceTypes[resourceIndex];
                for (int count = 0; count < outerCounts[resource]; count++)
                {
                    outerResources.Add(resource);
                }
                for (int count = outerCounts[resource]; count < totalCounts[resource]; count++)
                {
                    innerResources.Add(resource);
                }
            }

            Shuffle(outerResources, ref randomState);
            Shuffle(innerResources, ref randomState);
            List<TileState> tiles = new List<TileState>(coordinates.Count);
            int outerIndex = 0;
            int innerIndex = 0;

            for (int i = 0; i < coordinates.Count; i++)
            {
                HexCoord coord = coordinates[i];
                int distance = Distance(new HexCoord(0, 0), coord);
                RegionType region = distance == 0
                    ? RegionType.Central
                    : (distance == radius ? RegionType.Outer : RegionType.Developed);
                TileState tile = new TileState(coord, region)
                {
                    Terrain = CreateRandomTerrain(region, ref terrainRandomState),
                    HasExplicitTerrain = true,
                    HasResource = true,
                    IsCapital = false,
                    Resource = region == RegionType.Outer
                        ? outerResources[outerIndex++]
                        : innerResources[innerIndex++],
                    ProductionNumber = 0,
                };

                tiles.Add(tile);
            }

            return tiles;
        }

        /// <summary>
        /// Reconstructs the former fixed capital map for strict pre-v8 save validation only.
        /// New games must use CreateRandomMap.
        /// </summary>
        public static List<TileState> CreateLegacyCapitalMap(GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            int radius = effectiveConfig.MapRadius == 4 ? 4 : 3;
            List<HexCoord> coordinates = CreateMapCoordinates(radius);
            var tiles = new List<TileState>(coordinates.Count);
            int developedIndex = 0;
            int outerIndex = 0;

            for (int i = 0; i < coordinates.Count; i++)
            {
                HexCoord coord = coordinates[i];
                int distance = Distance(new HexCoord(0, 0), coord);
                RegionType region = distance == 0
                    ? RegionType.Central
                    : (distance == radius ? RegionType.Outer : RegionType.Developed);
                var tile = new TileState(coord, region) { ProductionNumber = 0 };
                if (region == RegionType.Central)
                {
                    tile.IsCapital = true;
                    tile.HasResource = false;
                }
                else
                {
                    tile.HasResource = true;
                    tile.Resource = region == RegionType.Outer
                        ? OuterResourceSequence[outerIndex++ % OuterResourceSequence.Length]
                        : DevelopedResourceSequence[developedIndex++ % DevelopedResourceSequence.Length];
                }
                tiles.Add(tile);
            }

            return tiles;
        }

        /// <summary>
        /// Converts the former fixed map to its stable, capital-free v8 representation without
        /// changing any of the original 36 resource tiles.
        /// </summary>
        public static List<TileState> CreateLegacyCompatibleMap(GameConfig config = null)
        {
            List<TileState> tiles = CreateLegacyCapitalMap(config);
            TileState center = tiles.Single(tile => tile.IsCapital);
            ResourceType replacement = AllResourceTypes
                .OrderBy(resource => tiles.Count(tile => tile.HasResource &&
                                                        tile.Resource == resource))
                .ThenBy(resource => (int)resource)
                .First();
            center.IsCapital = false;
            center.HasResource = true;
            center.Resource = replacement;
            center.ProductionNumber = 0;
            return tiles;
        }

        /// <summary>
        /// Upgrades saves that predate independent terrain. Existing explicit terrain is never
        /// rerolled; missing values are inferred deterministically from region, resource, and
        /// coordinates so repeated loads produce identical maps.
        /// </summary>
        public static void NormalizeTerrainData(GameState state)
        {
            if (state?.Tiles == null) return;
            for (int i = 0; i < state.Tiles.Count; i++)
            {
                TileState tile = state.Tiles[i];
                if (tile == null) continue;
                if (!tile.HasExplicitTerrain ||
                    !Enum.IsDefined(typeof(TerrainType), tile.Terrain))
                {
                    tile.Terrain = InferLegacyTerrain(tile);
                    tile.HasExplicitTerrain = true;
                }
            }
            state.TerrainGenerationVersion = CurrentTerrainGenerationVersion;
        }

        public static TerrainType InferLegacyTerrain(TileState tile)
        {
            if (tile == null) return TerrainType.Plains;
            uint hash = 2166136261u;
            hash = MixMercenaryHash(hash, tile.Coord.Q);
            hash = MixMercenaryHash(hash, tile.Coord.R);
            hash = MixMercenaryHash(hash, (int)tile.Region);
            hash = MixMercenaryHash(hash, tile.HasResource ? (int)tile.Resource + 1 : 0);
            return GetTerrainFromRoll(tile.Region, (int)(hash % 100u));
        }

        public static ProductionResult PreviewProduction(GameState state)
        {
            ProductionResult result = new ProductionResult();
            result.ProductionNumber = 0;

            if (state == null || state.Tiles == null || state.Players == null)
            {
                return result;
            }

            GameConfig config = ConfigOrDefault(state.Config);

            for (int sourceIndex = 0; sourceIndex < state.Tiles.Count; sourceIndex++)
            {
                TileState source = state.Tiles[sourceIndex];
                if (!TryGetTileProduction(state, source, config, out int ownerId,
                        out int amount))
                {
                    continue;
                }

                ProductionGrant grant = new ProductionGrant();
                grant.PlayerId = ownerId;
                grant.SourceTile = source.Coord;
                grant.Resource = source.Resource;
                grant.Amount = amount;
                result.Grants.Add(grant);
                result.TotalProduced.Add(source.Resource, amount);
            }

            result.Grants.Sort(CompareProductionGrants);
            return result;
        }

        // Kept for source compatibility with callers and saves from the numbered-production build.
        // The number is intentionally ignored by the territory-production rules.
        public static ProductionResult PreviewProduction(GameState state, int ignoredProductionNumber)
        {
            return PreviewProduction(state);
        }

        public static ProductionResult ResolveProduction(GameState state)
        {
            ProductionResult result = PreviewProduction(state);
            if (state == null)
            {
                return result;
            }

            state.ProductionNumber = 0;
            for (int i = 0; i < result.Grants.Count; i++)
            {
                ProductionGrant grant = result.Grants[i];
                PlayerState player = state.FindPlayer(grant.PlayerId);
                if (player == null)
                {
                    continue;
                }

                if (player.Resources == null)
                {
                    player.Resources = new ResourceWallet();
                }

                player.Resources.Add(grant.Resource, grant.Amount);
            }

            if (state.Tiles != null)
            {
                for (int i = 0; i < state.Tiles.Count; i++)
                {
                    TileState tile = state.Tiles[i];
                    if (tile != null && tile.ProductionDisabledRoundsRemaining > 0)
                    {
                        tile.ProductionDisabledRoundsRemaining--;
                    }
                }
            }

            return result;
        }

        // Kept for source compatibility. Numbered production no longer filters owned tiles.
        public static ProductionResult ResolveProduction(GameState state, int ignoredProductionNumber)
        {
            return ResolveProduction(state);
        }

        public static int GetTerritoryOwnerId(GameState state, TileState tile)
        {
            if (state == null || tile == null) return -1;
            bool hasProductiveStructure = tile.Structure == StructureType.Settlement ||
                                          tile.Structure == StructureType.City ||
                                          tile.Structure == StructureType.Fortress;
            if (hasProductiveStructure && tile.StructureOwnerId >= 0 &&
                state.FindPlayer(tile.StructureOwnerId) != null)
            {
                return tile.StructureOwnerId;
            }

            return tile.RoadOwnerId >= 0 && state.FindPlayer(tile.RoadOwnerId) != null
                ? tile.RoadOwnerId
                : -1;
        }

        /// <summary>
        /// Returns the resource amount this tile would produce on the next production resolution.
        /// This is the same O(1) calculation used by PreviewProduction, so presentation code can
        /// show exact trait, city, ownership, and blockade effects without building the
        /// complete production grant list once per tile.
        /// </summary>
        public static int GetTileProductionAmount(GameState state, TileState tile)
        {
            return TryGetTileProduction(state, tile, ConfigOrDefault(state?.Config),
                out _, out int amount)
                ? amount
                : 0;
        }

        public static bool IsMercenaryRaidTarget(GameState state, int attackerPlayerId,
            int tileIndex)
        {
            if (state?.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count ||
                state.FindPlayer(attackerPlayerId) == null)
            {
                return false;
            }

            TileState tile = state.Tiles[tileIndex];
            if (tile == null || !tile.HasResource) return false;
            int ownerId = GetTerritoryOwnerId(state, tile);
            if (ownerId < 0 || ownerId == attackerPlayerId) return false;
            int maximumRange = PositiveOrDefault(state.Config == null
                    ? 0
                    : state.Config.MercenaryMaximumRange,
                DefaultMercenaryMaximumRange);
            int distance = GetMercenaryRaidDistance(state, attackerPlayerId, tileIndex);
            return distance >= 0 && distance <= maximumRange &&
                   !IsMercenaryRaidProtected(state, tileIndex, out _, out _);
        }

        public static int GetMercenaryRaidDistance(GameState state, int attackerPlayerId,
            int tileIndex)
        {
            if (state?.Tiles == null || state.FindPlayer(attackerPlayerId) == null ||
                tileIndex < 0 || tileIndex >= state.Tiles.Count ||
                state.Tiles[tileIndex] == null)
            {
                return -1;
            }

            HexCoord target = state.Tiles[tileIndex].Coord;
            int minimum = int.MaxValue;
            for (int i = 0; i < state.Tiles.Count; i++)
            {
                TileState source = state.Tiles[i];
                if (source != null && GetTerritoryOwnerId(state, source) == attackerPlayerId)
                {
                    minimum = Math.Min(minimum, Distance(source.Coord, target));
                }
            }
            PlayerState attacker = state.FindPlayer(attackerPlayerId);
            if (attacker?.Units != null)
            {
                for (int i = 0; i < attacker.Units.Count; i++)
                {
                    UnitStack stack = attacker.Units[i];
                    if (stack != null && stack.Count > 0)
                    {
                        minimum = Math.Min(minimum, Distance(stack.Coord, target));
                    }
                }
            }
            return minimum == int.MaxValue ? -1 : minimum;
        }

        public static int GetMercenaryGarrisonDefensePower(GameState state, int tileIndex)
        {
            if (state?.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count ||
                state.Tiles[tileIndex] == null)
            {
                return 0;
            }
            TileState target = state.Tiles[tileIndex];
            int ownerId = GetTerritoryOwnerId(state, target);
            int defense = ownerId < 0 ? 0 : GetPlayerUnitPowerAt(state, ownerId,
                target.Coord, false);
            PlayerState owner = state.FindPlayer(ownerId);
            if (HasResearchedTechnology(owner, TechnologyId.StandingGuard))
            {
                defense = SafePowerSum(defense, 2);
            }
            return defense;
        }

        public static bool IsMercenaryRaidProtected(GameState state, int tileIndex,
            out bool blockedByFortress, out bool blockedByGarrison)
        {
            blockedByFortress = false;
            blockedByGarrison = false;
            if (state?.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count ||
                state.Tiles[tileIndex] == null)
            {
                return false;
            }
            TileState target = state.Tiles[tileIndex];
            blockedByFortress = target.Structure == StructureType.Fortress &&
                                 target.StructureOwnerId >= 0;
            int threshold = PositiveOrDefault(
                state.Config == null ? 0 : state.Config.MercenaryGarrisonDefenseThreshold,
                DefaultMercenaryGarrisonDefenseThreshold);
            blockedByGarrison = GetMercenaryGarrisonDefensePower(state, tileIndex) >= threshold;
            return blockedByFortress || blockedByGarrison;
        }

        public static bool CanHireMercenaries(GameState state, int attackerPlayerId,
            int tileIndex, out string failureReason)
        {
            failureReason = string.Empty;
            if (state == null || state.Phase != GamePhase.Action)
            {
                failureReason = "용병 고용은 행동 단계에서만 가능합니다.";
                return false;
            }

            PlayerState attacker = state.FindPlayer(attackerPlayerId);
            if (attacker == null)
            {
                failureReason = "공격할 왕국을 찾을 수 없습니다.";
                return false;
            }
            if (attacker.ActionsRemaining <= 0)
            {
                failureReason = "이번 라운드의 행동을 모두 사용했습니다.";
                return false;
            }
            if (state.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count)
            {
                failureReason = "공격할 상대 영지 타일을 선택하세요.";
                return false;
            }

            TileState target = state.Tiles[tileIndex];
            if (target == null || !target.HasResource)
            {
                failureReason = "생산 가능한 상대 영지 타일을 선택하세요.";
                return false;
            }

            int ownerId = GetTerritoryOwnerId(state, target);
            if (ownerId < 0)
            {
                failureReason = "미소유 타일에는 용병을 보낼 수 없습니다.";
                return false;
            }
            if (ownerId == attackerPlayerId)
            {
                failureReason = "자신의 영지에는 용병을 보낼 수 없습니다.";
                return false;
            }

            int raidDistance = GetMercenaryRaidDistance(state, attackerPlayerId, tileIndex);
            int maximumRange = PositiveOrDefault(state.Config == null
                    ? 0
                    : state.Config.MercenaryMaximumRange,
                DefaultMercenaryMaximumRange);
            if (raidDistance < 0 || raidDistance > maximumRange)
            {
                failureReason = "용병은 내 영토나 병력에서 " + maximumRange +
                                "칸 이내의 타일만 약탈할 수 있습니다.";
                return false;
            }

            if (IsMercenaryRaidProtected(state, tileIndex, out bool fortress,
                    out bool garrison))
            {
                failureReason = fortress
                    ? "요새가 용병의 침투를 차단합니다."
                    : "주둔군의 방어력이 높아 용병이 침투할 수 없습니다.";
                return false;
            }

            int ironCost = MercenaryHireIronCost;
            if (attacker.Resources == null || attacker.Resources.Iron < ironCost)
            {
                failureReason = "용병 고용 비용이 부족합니다. 철 " + ironCost;
                return false;
            }
            return true;
        }

        public static MercenaryRaidResult HireMercenaries(GameState state, int attackerPlayerId,
            int tileIndex)
        {
            var result = new MercenaryRaidResult
            {
                AttackerPlayerId = attackerPlayerId,
            };
            if (state?.Tiles != null && tileIndex >= 0 && tileIndex < state.Tiles.Count &&
                state.Tiles[tileIndex] != null)
            {
                result.TargetTile = state.Tiles[tileIndex].Coord;
                result.RaidDistance = GetMercenaryRaidDistance(state, attackerPlayerId,
                    tileIndex);
                result.GarrisonDefensePower = GetMercenaryGarrisonDefensePower(state,
                    tileIndex);
                IsMercenaryRaidProtected(state, tileIndex, out result.BlockedByFortress,
                    out result.BlockedByGarrison);
            }
            if (!CanHireMercenaries(state, attackerPlayerId, tileIndex,
                    out string failureReason))
            {
                result.FailureReason = failureReason;
                return result;
            }

            TileState target = state.Tiles[tileIndex];
            int victimPlayerId = GetTerritoryOwnerId(state, target);
            PlayerState attacker = state.FindPlayer(attackerPlayerId);
            PlayerState victim = state.FindPlayer(victimPlayerId);
            int ironCost = MercenaryHireIronCost;
            int blockadeCount = MercenaryBlockadeProductionCount;
            int raidOrdinal = Math.Max(0, state.MercenaryRaidOrdinal);

            attacker.Resources.Add(ResourceType.Iron, -ironCost);
            attacker.ActionsRemaining--;
            target.ProductionDisabledRoundsRemaining = Math.Max(
                target.ProductionDisabledRoundsRemaining, blockadeCount);
            state.MercenaryRaidOrdinal = raidOrdinal == int.MaxValue ? 0 : raidOrdinal + 1;

            result.Success = true;
            result.VictimPlayerId = victimPlayerId;
            result.TargetTile = target.Coord;
            result.IronSpent = ironCost;
            result.ProductionDisabledRoundsRemaining =
                target.ProductionDisabledRoundsRemaining;
            result.RaidOrdinal = raidOrdinal;

            if (victim?.Resources == null) return result;
            var availableResources = new List<ResourceType>();
            for (int i = 0; i < AllResourceTypes.Length; i++)
            {
                ResourceType resource = AllResourceTypes[i];
                if (victim.Resources.Get(resource) > 0) availableResources.Add(resource);
            }
            if (availableResources.Count == 0) return result;

            uint hash = 2166136261u;
            hash = MixMercenaryHash(hash, state.RoundNumber);
            hash = MixMercenaryHash(hash, attackerPlayerId);
            hash = MixMercenaryHash(hash, victimPlayerId);
            hash = MixMercenaryHash(hash, target.Coord.Q);
            hash = MixMercenaryHash(hash, target.Coord.R);
            hash = MixMercenaryHash(hash, raidOrdinal);
            ResourceType stolenResource = availableResources[(int)(hash %
                (uint)availableResources.Count)];
            victim.Resources.Add(stolenResource, -1);
            attacker.Resources.Add(stolenResource, 1);
            result.ResourceStolen = true;
            result.StolenResource = stolenResource;
            result.AmountStolen = 1;
            return result;
        }

        public static bool IsHostileTile(GameState state, int playerId, int tileIndex)
        {
            if (state?.Tiles == null || tileIndex < 0 || tileIndex >= state.Tiles.Count ||
                state.FindPlayer(playerId) == null)
            {
                return false;
            }

            TileState tile = state.Tiles[tileIndex];
            if (tile == null) return false;
            int ownerId = GetTerritoryOwnerId(state, tile);
            if (ownerId >= 0 && ownerId != playerId) return true;

            if (state.Players == null) return false;
            for (int playerIndex = 0; playerIndex < state.Players.Count; playerIndex++)
            {
                PlayerState player = state.Players[playerIndex];
                if (player == null || player.PlayerId == playerId || player.Units == null)
                {
                    continue;
                }

                for (int unitIndex = 0; unitIndex < player.Units.Count; unitIndex++)
                {
                    UnitStack stack = player.Units[unitIndex];
                    if (stack != null && stack.Count > 0 && stack.Coord == tile.Coord)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public static bool CanMoveStackTo(GameState state, int playerId, UnitType unitType,
            int sourceTileIndex, int targetTileIndex)
        {
            if (state?.Tiles == null || sourceTileIndex < 0 ||
                sourceTileIndex >= state.Tiles.Count || targetTileIndex < 0 ||
                targetTileIndex >= state.Tiles.Count || sourceTileIndex == targetTileIndex ||
                state.Tiles[sourceTileIndex] == null || state.Tiles[targetTileIndex] == null ||
                IsHostileTile(state, playerId, targetTileIndex))
            {
                return false;
            }

            int baseRange = Math.Max(0, GetUnitStats(unitType, state.Config).Movement);
            int hexDistance = Distance(state.Tiles[sourceTileIndex].Coord,
                state.Tiles[targetTileIndex].Coord);
            if (hexDistance <= baseRange)
            {
                if (!CanReachWithinSteps(state, playerId, sourceTileIndex, targetTileIndex,
                        baseRange, false))
                {
                    return false;
                }
            }
            else
            {
                int roadExtension = 1;
                if (HasTechnologyEffect(state.FindPlayer(playerId),
                        TechnologyId.TradeNetwork))
                {
                    roadExtension++;
                }
                int maximumRoadDistance = SafePowerSum(baseRange, roadExtension);
                if (hexDistance > maximumRoadDistance ||
                    !HasContinuousFriendlyRoadPath(state, playerId, sourceTileIndex,
                        targetTileIndex, maximumRoadDistance))
                {
                    return false;
                }
            }

            int movementPoints = GetUnitMovementPoints(state, playerId, unitType,
                sourceTileIndex);
            int cost = GetMinimumMovementPointCost(state, playerId, sourceTileIndex,
                targetTileIndex, false);
            bool adjacent = Distance(state.Tiles[sourceTileIndex].Coord,
                state.Tiles[targetTileIndex].Coord) == 1;
            return cost > 0 && (adjacent || cost <= movementPoints);
        }

        public static int GetUnitMovementPoints(UnitType unitType, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            int scale = PositiveOrDefault(effectiveConfig.MovementPointScale,
                DefaultMovementPointScale);
            return SafePowerProduct(Math.Max(0, GetUnitStats(unitType, effectiveConfig).Movement),
                scale);
        }

        public static int GetUnitMovementPoints(GameState state, int playerId,
            UnitType unitType, int sourceTileIndex)
        {
            int points = GetUnitMovementPoints(unitType, state?.Config);
            PlayerState player = state?.FindPlayer(playerId);
            if (HasTechnologyEffect(player, TechnologyId.Logistics))
            {
                points = SafePowerSum(points, 1);
            }
            if (HasTechnologyEffect(player, TechnologyId.TradeNetwork) &&
                state?.Tiles != null && sourceTileIndex >= 0 &&
                sourceTileIndex < state.Tiles.Count && state.Tiles[sourceTileIndex] != null &&
                state.Tiles[sourceTileIndex].RoadOwnerId == playerId)
            {
                points = SafePowerSum(points, 1);
            }
            return points;
        }

        public static int GetTerrainMovementCost(TileState tile, GameConfig config = null)
        {
            if (tile == null) return int.MaxValue;
            GameConfig effectiveConfig = ConfigOrDefault(config);
            if (tile.HasExplicitTerrain)
            {
                return GetTerrainMovementCost(tile.Terrain, effectiveConfig);
            }
            switch (tile.Region)
            {
                case RegionType.Developed:
                    return PositiveOrDefault(effectiveConfig.DevelopedTerrainMovementCost,
                        DefaultDevelopedTerrainMovementCost);
                case RegionType.Central:
                    return PositiveOrDefault(effectiveConfig.CentralTerrainMovementCost,
                        DefaultCentralTerrainMovementCost);
                default:
                    return PositiveOrDefault(effectiveConfig.OuterTerrainMovementCost,
                        DefaultOuterTerrainMovementCost);
            }
        }

        public static int GetTerrainMovementCost(TerrainType terrain,
            GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            switch (terrain)
            {
                case TerrainType.Forest:
                    return PositiveOrDefault(effectiveConfig.ForestTerrainMovementCost, 3);
                case TerrainType.Hills:
                    return PositiveOrDefault(effectiveConfig.HillsTerrainMovementCost, 4);
                case TerrainType.Marsh:
                    return PositiveOrDefault(effectiveConfig.MarshTerrainMovementCost, 4);
                case TerrainType.Coast:
                    return PositiveOrDefault(effectiveConfig.CoastTerrainMovementCost, 2);
                default:
                    return PositiveOrDefault(effectiveConfig.PlainsTerrainMovementCost, 2);
            }
        }

        public static string GetTerrainDisplayName(TerrainType terrain)
        {
            switch (terrain)
            {
                case TerrainType.Forest: return "숲";
                case TerrainType.Hills: return "구릉";
                case TerrainType.Marsh: return "습지";
                case TerrainType.Coast: return "해안";
                default: return "평원";
            }
        }

        public static int GetMovementStepCost(GameState state, int playerId,
            TileState source, TileState target)
        {
            if (state == null || source == null || target == null ||
                Distance(source.Coord, target.Coord) != 1)
            {
                return int.MaxValue;
            }
            GameConfig config = ConfigOrDefault(state.Config);
            bool continuousFriendlyRoad = source.RoadOwnerId == playerId &&
                                          target.RoadOwnerId == playerId;
            return continuousFriendlyRoad
                ? PositiveOrDefault(config.FriendlyRoadMovementCost,
                    DefaultFriendlyRoadMovementCost)
                : GetTerrainMovementCost(target, config);
        }

        public static int GetMinimumMovementPointCost(GameState state, int playerId,
            int sourceTileIndex, int targetTileIndex, bool allowHostileTarget = false)
        {
            if (state?.Tiles == null || state.FindPlayer(playerId) == null ||
                sourceTileIndex < 0 || sourceTileIndex >= state.Tiles.Count ||
                targetTileIndex < 0 || targetTileIndex >= state.Tiles.Count ||
                sourceTileIndex == targetTileIndex || state.Tiles[sourceTileIndex] == null ||
                state.Tiles[targetTileIndex] == null)
            {
                return -1;
            }
            var queue = new Queue<int>();
            var costs = new Dictionary<int, int>();
            queue.Enqueue(sourceTileIndex);
            costs[sourceTileIndex] = 0;
            while (queue.Count > 0)
            {
                int currentIndex = queue.Dequeue();
                TileState current = state.Tiles[currentIndex];
                for (int candidateIndex = 0; candidateIndex < state.Tiles.Count;
                     candidateIndex++)
                {
                    TileState candidate = state.Tiles[candidateIndex];
                    if (candidate == null || Distance(current.Coord, candidate.Coord) != 1)
                    {
                        continue;
                    }
                    bool isTarget = candidateIndex == targetTileIndex;
                    if (IsHostileTile(state, playerId, candidateIndex) &&
                        !(allowHostileTarget && isTarget))
                    {
                        continue;
                    }
                    int stepCost = GetMovementStepCost(state, playerId, current, candidate);
                    if (stepCost == int.MaxValue) continue;
                    long candidateCostLong = (long)costs[currentIndex] + stepCost;
                    int candidateCost = candidateCostLong >= int.MaxValue
                        ? int.MaxValue
                        : (int)candidateCostLong;
                    if (costs.TryGetValue(candidateIndex, out int previousCost) &&
                        previousCost <= candidateCost)
                    {
                        continue;
                    }
                    costs[candidateIndex] = candidateCost;
                    queue.Enqueue(candidateIndex);
                }
            }
            return costs.TryGetValue(targetTileIndex, out int result) ? result : -1;
        }

        private static bool CanReachWithinSteps(GameState state, int playerId,
            int sourceTileIndex, int targetTileIndex, int maximumSteps,
            bool allowHostileTarget)
        {
            if (state?.Tiles == null || maximumSteps <= 0 || sourceTileIndex < 0 ||
                sourceTileIndex >= state.Tiles.Count || targetTileIndex < 0 ||
                targetTileIndex >= state.Tiles.Count || state.Tiles[sourceTileIndex] == null ||
                state.Tiles[targetTileIndex] == null)
            {
                return false;
            }
            var queue = new Queue<int>();
            var steps = new Dictionary<int, int>();
            queue.Enqueue(sourceTileIndex);
            steps[sourceTileIndex] = 0;
            while (queue.Count > 0)
            {
                int currentIndex = queue.Dequeue();
                int nextStep = steps[currentIndex] + 1;
                if (nextStep > maximumSteps) continue;
                HexCoord current = state.Tiles[currentIndex].Coord;
                for (int candidateIndex = 0; candidateIndex < state.Tiles.Count;
                     candidateIndex++)
                {
                    TileState candidate = state.Tiles[candidateIndex];
                    if (candidate == null || steps.ContainsKey(candidateIndex) ||
                        Distance(current, candidate.Coord) != 1)
                    {
                        continue;
                    }
                    bool isTarget = candidateIndex == targetTileIndex;
                    if (IsHostileTile(state, playerId, candidateIndex) &&
                        !(allowHostileTarget && isTarget))
                    {
                        continue;
                    }
                    if (isTarget) return true;
                    steps[candidateIndex] = nextStep;
                    queue.Enqueue(candidateIndex);
                }
            }
            return false;
        }

        public static bool HasContinuousFriendlyRoadPath(GameState state, int playerId,
            int sourceTileIndex, int targetTileIndex, int maximumSteps)
        {
            if (state?.Tiles == null || maximumSteps <= 0 || sourceTileIndex < 0 ||
                sourceTileIndex >= state.Tiles.Count || targetTileIndex < 0 ||
                targetTileIndex >= state.Tiles.Count || state.Tiles[sourceTileIndex] == null ||
                state.Tiles[targetTileIndex] == null ||
                state.Tiles[sourceTileIndex].RoadOwnerId != playerId ||
                state.Tiles[targetTileIndex].RoadOwnerId != playerId)
            {
                return false;
            }
            var queue = new Queue<int>();
            var steps = new Dictionary<int, int>();
            queue.Enqueue(sourceTileIndex);
            steps[sourceTileIndex] = 0;
            while (queue.Count > 0)
            {
                int currentIndex = queue.Dequeue();
                int nextStep = steps[currentIndex] + 1;
                if (nextStep > maximumSteps) continue;
                HexCoord current = state.Tiles[currentIndex].Coord;
                for (int candidateIndex = 0; candidateIndex < state.Tiles.Count;
                     candidateIndex++)
                {
                    TileState candidate = state.Tiles[candidateIndex];
                    if (candidate == null || candidate.RoadOwnerId != playerId ||
                        steps.ContainsKey(candidateIndex) ||
                        Distance(current, candidate.Coord) != 1)
                    {
                        continue;
                    }
                    if (candidateIndex == targetTileIndex) return true;
                    steps[candidateIndex] = nextStep;
                    queue.Enqueue(candidateIndex);
                }
            }
            return false;
        }

        public static bool IsKingdomAttackSource(GameState state, int attackerPlayerId,
            int sourceTileIndex)
        {
            if (state?.Tiles == null || sourceTileIndex < 0 ||
                sourceTileIndex >= state.Tiles.Count)
            {
                return false;
            }

            PlayerState attacker = state.FindPlayer(attackerPlayerId);
            TileState source = state.Tiles[sourceTileIndex];
            if (attacker == null || source == null || attacker.Units == null)
            {
                return false;
            }

            int sourceOwnerId = GetTerritoryOwnerId(state, source);
            if (sourceOwnerId >= 0 && sourceOwnerId != attackerPlayerId)
            {
                return false;
            }

            if (IsHostileUnitAt(state, attackerPlayerId, source.Coord))
            {
                return false;
            }

            for (int i = 0; i < attacker.Units.Count; i++)
            {
                UnitStack stack = attacker.Units[i];
                if (stack != null && stack.Count > 0 && stack.Coord == source.Coord)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsKingdomAttackTarget(GameState state, int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex)
        {
            return IsKingdomAttackTarget(state, attackerPlayerId, sourceTileIndex,
                targetTileIndex, null);
        }

        public static bool IsKingdomAttackTarget(GameState state, int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex, KingdomAttackSelection selection)
        {
            if (!IsKingdomAttackSource(state, attackerPlayerId, sourceTileIndex) ||
                state?.Tiles == null || targetTileIndex < 0 ||
                targetTileIndex >= state.Tiles.Count || targetTileIndex == sourceTileIndex ||
                !IsHostileTile(state, attackerPlayerId, targetTileIndex))
            {
                return false;
            }

            return ValidateKingdomAttackSelection(state, attackerPlayerId, sourceTileIndex,
                       targetTileIndex, selection, out _) &&
                   GetKingdomAttackParticipants(state, attackerPlayerId, sourceTileIndex,
                       targetTileIndex, selection).Count > 0;
        }

        public static bool CanAttackKingdom(GameState state, int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex, out string failureReason)
        {
            return CanAttackKingdom(state, attackerPlayerId, sourceTileIndex,
                targetTileIndex, null, out failureReason);
        }

        public static bool CanAttackKingdom(GameState state, int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex, KingdomAttackSelection selection,
            out string failureReason)
        {
            failureReason = string.Empty;
            if (state == null || state.Phase != GamePhase.Action)
            {
                failureReason = "왕국 공격은 행동 단계에서만 가능합니다.";
                return false;
            }

            PlayerState attacker = state.FindPlayer(attackerPlayerId);
            if (attacker == null)
            {
                failureReason = "공격할 왕국을 찾을 수 없습니다.";
                return false;
            }
            if (attacker.ActionsRemaining < KingdomAttackActionCost)
            {
                failureReason = "왕국 공격에는 행동 2회가 필요합니다.";
                return false;
            }
            if (!IsKingdomAttackSource(state, attackerPlayerId, sourceTileIndex))
            {
                failureReason = "내 병력이 있는 안전한 출발 타일을 선택하세요.";
                return false;
            }
            if (!IsKingdomAttackTarget(state, attackerPlayerId, sourceTileIndex,
                    targetTileIndex, selection))
            {
                if (!ValidateKingdomAttackSelection(state, attackerPlayerId, sourceTileIndex,
                        targetTileIndex, selection, out failureReason))
                {
                    return false;
                }
                failureReason = "참가 병력이 닿을 수 있는 상대 영지나 상대 병력 타일을 선택하세요.";
                return false;
            }

            return true;
        }

        public static KingdomAttackResult PreviewKingdomAttack(GameState state,
            int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex)
        {
            return PreviewKingdomAttack(state, attackerPlayerId, sourceTileIndex,
                targetTileIndex, null);
        }

        public static KingdomAttackResult PreviewKingdomAttack(GameState state,
            int attackerPlayerId, int sourceTileIndex, int targetTileIndex,
            KingdomAttackSelection selection)
        {
            var result = new KingdomAttackResult
            {
                AttackerPlayerId = attackerPlayerId,
            };
            if (!CanAttackKingdom(state, attackerPlayerId, sourceTileIndex, targetTileIndex,
                    selection, out string failureReason))
            {
                result.FailureReason = failureReason;
                return result;
            }

            TileState source = state.Tiles[sourceTileIndex];
            TileState target = state.Tiles[targetTileIndex];
            List<KingdomBattleStack> attackers = GetKingdomAttackParticipants(state,
                attackerPlayerId, sourceTileIndex, targetTileIndex, selection);
            List<KingdomBattleStack> defenders = GetKingdomDefenders(state, attackerPlayerId,
                target.Coord);

            result.Success = true;
            result.SourceTile = source.Coord;
            result.TargetTile = target.Coord;
            result.AttackPower = GetBattleAttackPower(attackers, state.Config);
            result.RangedAttackPower = GetRangedBattleAttackPower(attackers, state.Config);
            result.AttackerCommitments = CreateAttackCommitments(attackers);
            result.DefenderAttackPower = GetBattleAttackPower(defenders, state.Config);
            int unitDefensePower = GetBattleDefensePower(defenders, state.Config);
            int targetOwnerId = GetTerritoryOwnerId(state, target);
            result.DefendingTerritoryOwnerId = targetOwnerId;
            for (int i = 0; i < defenders.Count; i++)
            {
                int defenderPlayerId = defenders[i].Player.PlayerId;
                if (!result.DefenderPlayerIds.Contains(defenderPlayerId))
                {
                    result.DefenderPlayerIds.Add(defenderPlayerId);
                }
            }
            result.DefenderPlayerIds.Sort();
            result.StructureDefenseBonus = targetOwnerId >= 0 &&
                                             targetOwnerId != attackerPlayerId
                ? GetStructureDefenseBonus(state, target)
                : 0;
            result.TerrainDefenseBonus = GetTerrainDefenseBonus(state, target);
            result.DefensePower = SafePowerSum(unitDefensePower,
                result.StructureDefenseBonus, result.TerrainDefenseBonus);
            result.AttackersWon = result.AttackPower > result.DefensePower;
            CalculateKingdomBattleCasualties(attackers, result.DefenderAttackPower, false,
                state.Config, result.AttackerCasualties);
            CalculateKingdomBattleCasualties(defenders, result.AttackPower,
                result.AttackersWon, state.Config, result.DefenderCasualties);
            result.SurvivingAttackerCount = Math.Max(0,
                CountLivingBattleUnits(attackers) - CountKingdomCasualties(
                    result.AttackerCasualties));
            result.SurvivingDefenderCount = Math.Max(0,
                CountLivingBattleUnits(defenders) - CountKingdomCasualties(
                    result.DefenderCasualties));
            result.AttackersAdvanced = result.AttackersWon &&
                                       CountSurvivingAdvancingUnits(attackers,
                                           result.AttackerCasualties) > 0;
            // Ranged-only survivors can win the exchange but cannot occupy the target. Keep
            // preview/result flags identical to the state mutation performed by AttackKingdom.
            result.TerritoryCaptured = result.AttackersAdvanced &&
                                       targetOwnerId >= 0 &&
                                       targetOwnerId != attackerPlayerId;
            return result;
        }

        public static KingdomAttackResult AttackKingdom(GameState state, int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex)
        {
            return AttackKingdom(state, attackerPlayerId, sourceTileIndex, targetTileIndex,
                null);
        }

        public static KingdomAttackResult AttackKingdom(GameState state, int attackerPlayerId,
            int sourceTileIndex, int targetTileIndex, KingdomAttackSelection selection)
        {
            KingdomAttackResult result = PreviewKingdomAttack(state, attackerPlayerId,
                sourceTileIndex, targetTileIndex, selection);
            if (!result.Success) return result;

            PlayerState attacker = state.FindPlayer(attackerPlayerId);
            TileState target = state.Tiles[targetTileIndex];
            List<KingdomBattleStack> committedAttackers = GetKingdomAttackParticipants(state,
                attackerPlayerId, sourceTileIndex, targetTileIndex, selection);
            attacker.ActionsRemaining -= KingdomAttackActionCost;
            ApplyKingdomCasualties(state, result.AttackerCasualties);
            ApplyKingdomCasualties(state, result.DefenderCasualties);
            RemoveEmptyKingdomStacks(state);

            if (result.AttackersWon && result.AttackersAdvanced)
            {
                AdvanceSurvivingAttackers(state, committedAttackers,
                    result.AttackerCasualties, target.Coord);

                int previousStructureOwnerId = target.StructureOwnerId;
                if (target.RoadOwnerId >= 0)
                {
                    target.RoadOwnerId = attackerPlayerId;
                }
                if (target.Structure == StructureType.Settlement ||
                    target.Structure == StructureType.City ||
                    target.Structure == StructureType.Fortress)
                {
                    target.StructureOwnerId = attackerPlayerId;
                }
                else if (target.Structure == StructureType.None)
                {
                    target.StructureOwnerId = -1;
                }

                if (result.TerritoryCaptured)
                {
                    result.PrestigeTransferred = TransferCapturedStructurePrestige(state,
                        previousStructureOwnerId, attackerPlayerId, target);
                }

            }

            result.AttackerPrestigeAfter = Math.Max(0, attacker.Prestige);
            PlayerState previousOwner = state.FindPlayer(result.DefendingTerritoryOwnerId);
            result.DefenderPrestigeAfter = previousOwner == null
                ? 0
                : Math.Max(0, previousOwner.Prestige);

            // Keep the serialized unit state independent from the input list order. Movement,
            // migration, and old saves may contain duplicate stacks for the same unit/hex.
            // Canonicalizing every participant after the atomic result also makes failed attacks
            // deterministic, where surviving defenders otherwise retained arbitrary splits.
            if (state.Players != null)
            {
                for (int playerIndex = 0; playerIndex < state.Players.Count; playerIndex++)
                {
                    CanonicalizePlayerUnitStacks(state.Players[playerIndex]);
                }
            }
            return result;
        }

        public static void CanonicalizePlayerUnitStacks(PlayerState player)
        {
            if (player == null)
            {
                return;
            }

            var totals = new Dictionary<UnitStackKey, int>();
            if (player.Units != null)
            {
                for (int i = 0; i < player.Units.Count; i++)
                {
                    UnitStack stack = player.Units[i];
                    if (stack == null || stack.Count <= 0)
                    {
                        continue;
                    }

                    var key = new UnitStackKey(stack.Coord, stack.Type);
                    totals.TryGetValue(key, out int previous);
                    totals[key] = SafePowerSum(previous, stack.Count);
                }
            }

            player.Units = totals
                .OrderBy(pair => pair.Key.Coord)
                .ThenBy(pair => pair.Key.Type)
                .Select(pair => new UnitStack(player.PlayerId, pair.Key.Coord,
                    pair.Key.Type, pair.Value))
                .ToList();
        }

        public static int GetUnitAttackPowerAt(GameState state, int playerId, HexCoord coord)
        {
            return GetPlayerUnitPowerAt(state, playerId, coord, true);
        }

        public static int GetUnitDefensePowerAt(GameState state, int playerId, HexCoord coord)
        {
            return GetPlayerUnitPowerAt(state, playerId, coord, false);
        }

        public static int GetStructureDefenseBonus(TileState tile)
        {
            if (tile == null) return 0;
            switch (tile.Structure)
            {
                case StructureType.Settlement: return 1;
                case StructureType.City: return 2;
                case StructureType.Fortress: return 4;
                default: return 0;
            }
        }

        public static int GetStructureDefenseBonus(GameState state, TileState tile)
        {
            int bonus = GetStructureDefenseBonus(tile);
            int ownerId = GetTerritoryOwnerId(state, tile);
            if (bonus > 0 && HasTechnologyEffect(state?.FindPlayer(ownerId),
                    TechnologyId.Masonry))
            {
                bonus = SafePowerSum(bonus, 1);
            }
            return bonus;
        }

        public static int GetPrestigeAward(GameActionType action, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            switch (action)
            {
                case GameActionType.BuildSettlement: return effectiveConfig.SettlementPrestige;
                case GameActionType.UpgradeCity: return effectiveConfig.CityUpgradePrestige;
                case GameActionType.BuildFortress: return effectiveConfig.FortressPrestige;
                case GameActionType.ResearchTechnology: return effectiveConfig.TechnologyPrestige;
                default: return 0;
            }
        }

        public static int GetInvaderDefeatPrestige(InvaderType type, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            return type == InvaderType.Commander
                ? Math.Max(0, effectiveConfig.CommanderDefeatPrestige)
                : Math.Max(0, effectiveConfig.InvaderDefeatPrestige);
        }

        public static int AwardPrestige(PlayerState player, GameActionType action, GameConfig config = null)
        {
            if (player == null)
            {
                return 0;
            }

            int award = Math.Max(0, GetPrestigeAward(action, config));
            player.Prestige = SaturatingAddCounter(player.Prestige, award);
            return award;
        }

        public static int GetStructurePrestigeValue(StructureType structure,
            GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            switch (structure)
            {
                case StructureType.Settlement:
                    return Math.Max(0, effectiveConfig.SettlementPrestige);
                case StructureType.City:
                    return SafePowerSum(Math.Max(0, effectiveConfig.SettlementPrestige),
                        Math.Max(0, effectiveConfig.CityUpgradePrestige));
                case StructureType.Fortress:
                    return Math.Max(0, effectiveConfig.FortressPrestige);
                default:
                    return 0;
            }
        }

        /// <summary>
        /// Conservatively transfers the prestige represented by a captured structure. The
        /// previous owner can never go below zero and malformed legacy saves cannot create
        /// prestige because only points actually held by the defender are transferred.
        /// AttackKingdom calls this automatically before returning a successful capture.
        /// </summary>
        public static int TransferCapturedStructurePrestige(GameState state,
            int previousOwnerId, int newOwnerId, TileState capturedTile)
        {
            if (state == null || capturedTile == null || previousOwnerId < 0 ||
                newOwnerId < 0 || previousOwnerId == newOwnerId)
            {
                return 0;
            }
            PlayerState previousOwner = state.FindPlayer(previousOwnerId);
            PlayerState newOwner = state.FindPlayer(newOwnerId);
            if (previousOwner == null || newOwner == null) return 0;
            int structureValue = GetStructurePrestigeValue(capturedTile.Structure,
                state.Config);
            int transferred = Math.Min(Math.Max(0, previousOwner.Prestige), structureValue);
            if (transferred <= 0) return 0;
            previousOwner.Prestige = Math.Max(0, previousOwner.Prestige - transferred);
            newOwner.Prestige = SaturatingAddCounter(newOwner.Prestige, transferred);
            return transferred;
        }

        public static int SaturatingAddCounter(int current, long addition)
        {
            long total = Math.Max(0, current) + Math.Max(0L, addition);
            return total >= int.MaxValue ? int.MaxValue : (int)total;
        }

        /// <summary>
        /// Returns the prestige that currently counts toward victory.  Territory-derived
        /// prestige is rebuilt from the board every time, so a settlement, city, fortress,
        /// or road milestone stops counting as soon as it is lost.  Research and completed
        /// personal goals are permanent achievements and therefore remain after conquest.
        /// PlayerState.Prestige is retained as an audit/history counter for old saves and
        /// action-result messages; it is deliberately not used as the victory total.
        /// </summary>
        public static int CalculateVictoryPrestige(GameState state, int playerId)
        {
            if (state == null)
            {
                return 0;
            }

            GameConfig config = ConfigOrDefault(state.Config);
            int score = 0;
            if (state.Tiles != null)
            {
                for (int i = 0; i < state.Tiles.Count; i++)
                {
                    TileState tile = state.Tiles[i];
                    if (tile == null || tile.StructureOwnerId != playerId)
                    {
                        continue;
                    }

                    switch (tile.Structure)
                    {
                        case StructureType.Settlement:
                        case StructureType.City:
                        case StructureType.Fortress:
                            score = SafePowerSum(score,
                                GetStructurePrestigeValue(tile.Structure, config));
                            break;
                    }
                }

                int ownedRoads = state.Tiles.Count(tile =>
                    tile != null && tile.RoadOwnerId == playerId);
                int roadMilestones = ownedRoads / 4;
                score = SafePowerSum(score, SafePowerProduct(roadMilestones,
                    Math.Max(0, config.MajorRoadPrestige)));
            }

            PlayerState player = state.FindPlayer(playerId);
            if (player != null)
            {
                score = SafePowerSum(score, SafePowerProduct(
                    Math.Max(0, player.TechnologiesResearched),
                    Math.Max(0, config.TechnologyPrestige)));
                score = SafePowerSum(score, SafePowerProduct(
                    Math.Max(0, player.CompletedPersonalGoals),
                    Math.Max(0, config.PersonalGoalPrestige)));
            }

            return score;
        }

        // Compatibility name used by existing presentation and automation callers.
        public static int CalculateBoardPrestige(GameState state, int playerId)
        {
            return CalculateVictoryPrestige(state, playerId);
        }

        public static UnitStats GetUnitStats(UnitType type, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            UnitStats result;
            switch (type)
            {
                case UnitType.Militia:
                    result = effectiveConfig.MilitiaStats == null
                        ? new UnitStats()
                        : effectiveConfig.MilitiaStats.Copy();
                    break;
                case UnitType.Archer:
                    result = effectiveConfig.ArcherStats == null
                        ? new UnitStats()
                        : effectiveConfig.ArcherStats.Copy();
                    break;
                case UnitType.Knight:
                    result = effectiveConfig.KnightStats == null
                        ? new UnitStats()
                        : effectiveConfig.KnightStats.Copy();
                    break;
                default:
                    throw new ArgumentOutOfRangeException("type", type, null);
            }

            // Food upkeep was removed from the active rules. The serialized field remains only
            // so older saves and custom configs can still be read without changing their shape.
            result.FoodUpkeep = 0;
            return result;
        }

        public static int GetUnitUpkeep(UnitStack stack, GameConfig config = null)
        {
            return 0;
        }

        public static int GetTotalUpkeep(PlayerState player, GameConfig config = null)
        {
            return 0;
        }

        public static bool TryPayUpkeep(PlayerState player, GameConfig config = null)
        {
            return player != null;
        }

        public static InvaderStats GetInvaderStats(InvaderType type, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            switch (type)
            {
                case InvaderType.Scout:
                    return effectiveConfig.ScoutStats == null
                        ? new InvaderStats()
                        : effectiveConfig.ScoutStats.Copy();
                case InvaderType.Infantry:
                    return effectiveConfig.InfantryStats == null
                        ? new InvaderStats()
                        : effectiveConfig.InfantryStats.Copy();
                case InvaderType.Siege:
                    return effectiveConfig.SiegeStats == null
                        ? new InvaderStats()
                        : effectiveConfig.SiegeStats.Copy();
                case InvaderType.Commander:
                    return effectiveConfig.CommanderStats == null
                        ? new InvaderStats()
                        : effectiveConfig.CommanderStats.Copy();
                default:
                    throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public static ThreatBand GetThreatBand(int threat, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            if (threat >= effectiveConfig.MaximumThreat)
            {
                return ThreatBand.Defeat;
            }

            if (threat >= effectiveConfig.EmpoweredCommanderThreat)
            {
                return ThreatBand.EmpoweredCommander;
            }

            if (threat >= effectiveConfig.ProductionShortageThreat)
            {
                return ThreatBand.ProductionShortage;
            }

            if (threat >= effectiveConfig.ReinforcedThreat)
            {
                return ThreatBand.ReinforcedInvasion;
            }

            return ThreatBand.BasicInvasion;
        }

        public static int ClampThreat(int threat, GameConfig config = null)
        {
            return Clamp(threat, 0, Math.Max(0, ConfigOrDefault(config).MaximumThreat));
        }

        public static int GetThreatAfterInvaderSpawn(int currentThreat, InvaderType type,
            GameConfig config = null)
        {
            InvaderStats stats = GetInvaderStats(type, config);
            return ClampThreat(currentThreat + Math.Max(0, stats.ThreatOnSpawn), config);
        }

        public static int GetThreatAfterInvaderDefeat(int currentThreat, InvaderType type,
            GameConfig config = null)
        {
            InvaderStats stats = GetInvaderStats(type, config);
            return ClampThreat(currentThreat - Math.Max(0, stats.ThreatReductionOnDefeat), config);
        }

        /// <summary>
        /// Calculates combat without changing the supplied game state. Call ApplyCombatResult to commit it.
        /// Units on the target tile defend; adjacent archers add ranged attack but not defense.
        /// </summary>
        public static CombatResult ResolveCombat(GameState state, HexCoord location)
        {
            CombatResult empty = new CombatResult();
            empty.Location = location;
            if (state == null)
            {
                return empty;
            }

            List<UnitStack> participants = new List<UnitStack>();
            if (state.Players != null)
            {
                for (int playerIndex = 0; playerIndex < state.Players.Count; playerIndex++)
                {
                    PlayerState player = state.Players[playerIndex];
                    if (player == null || player.Units == null)
                    {
                        continue;
                    }

                    for (int unitIndex = 0; unitIndex < player.Units.Count; unitIndex++)
                    {
                        UnitStack stack = player.Units[unitIndex];
                        if (stack == null || stack.Count <= 0)
                        {
                            continue;
                        }

                        bool local = stack.Coord == location;
                        bool archerSupport = stack.Type == UnitType.Archer &&
                                             Distance(stack.Coord, location) == 1;
                        if (local || archerSupport)
                        {
                            participants.Add(stack);
                        }
                    }
                }
            }

            List<InvaderState> invaders = new List<InvaderState>();
            if (state.Invaders != null)
            {
                for (int i = 0; i < state.Invaders.Count; i++)
                {
                    InvaderState invader = state.Invaders[i];
                    if (invader != null && invader.Coord == location && !invader.IsDefeated &&
                        invader.CurrentHealth > 0)
                    {
                        invaders.Add(invader);
                    }
                }
            }

            return ResolveCombat(location, participants, invaders, state.FindTile(location),
                state.Players, state.Threat, state.Config);
        }

        public static CombatResult ResolveCombat(HexCoord location, IList<UnitStack> defenders,
            IList<InvaderState> invaders, TileState tile, IList<PlayerState> players,
            int currentThreat, GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            CombatResult result = new CombatResult();
            result.Location = location;

            List<CombatContribution> contributions = BuildContributions(
                location, defenders, effectiveConfig, result);
            result.Contributions = contributions;

            int fortressOwner = -1;
            if (tile != null && tile.Structure == StructureType.Fortress)
            {
                fortressOwner = tile.StructureOwnerId;
                result.FortressBonus = Math.Max(0, effectiveConfig.FortressDefenseBonus);
                PlayerState owner = FindPlayer(players, fortressOwner);
                if (owner != null && owner.Trait == KingdomTrait.Fortress)
                {
                    result.FortressBonus += Math.Max(0, effectiveConfig.FortressTraitDefenseBonus);
                }
            }

            result.TerrainBonus = GetTerrainDefenseBonus(tile, effectiveConfig);
            result.DefenderDefense += result.FortressBonus + result.TerrainBonus;

            List<InvaderState> orderedInvaders = CopyAndSortLivingInvaders(invaders, location);
            bool hasCommander = false;
            for (int i = 0; i < orderedInvaders.Count; i++)
            {
                if (orderedInvaders[i].Type == InvaderType.Commander)
                {
                    hasCommander = true;
                    break;
                }
            }

            ThreatBand threatBand = GetThreatBand(currentThreat, effectiveConfig);
            for (int i = 0; i < orderedInvaders.Count; i++)
            {
                InvaderState invader = orderedInvaders[i];
                InvaderStats stats = GetInvaderStats(invader.Type, effectiveConfig);
                int attack = Math.Max(0, stats.Attack);
                int defense = Math.Max(0, stats.Defense);
                if (hasCommander && invader.Type != InvaderType.Commander)
                {
                    attack += Math.Max(0, effectiveConfig.CommanderAuraAttackBonus);
                    defense += Math.Max(0, effectiveConfig.CommanderAuraDefenseBonus);
                }

                if (invader.Type == InvaderType.Commander &&
                    threatBand == ThreatBand.EmpoweredCommander)
                {
                    attack += Math.Max(0, effectiveConfig.EmpoweredCommanderAttackBonus);
                    defense += Math.Max(0, effectiveConfig.EmpoweredCommanderDefenseBonus);
                }

                result.InvaderAttack += attack;
                result.InvaderDefense += defense;
            }

            if (orderedInvaders.Count == 0)
            {
                result.DefendersWon = true;
                return result;
            }

            int invaderDamage = result.DefenderAttack <= 0
                ? 0
                : Math.Max(1, result.DefenderAttack - (result.InvaderDefense / 2));
            int remainingDamage = invaderDamage;
            for (int i = 0; i < orderedInvaders.Count; i++)
            {
                InvaderState invader = orderedInvaders[i];
                int health = Math.Max(0, invader.CurrentHealth);
                int appliedDamage = Math.Min(health, remainingDamage);
                int remainingHealth = health - appliedDamage;
                remainingDamage -= appliedDamage;

                InvaderOutcome outcome = new InvaderOutcome();
                outcome.InvaderId = invader.InvaderId;
                outcome.DamageTaken = appliedDamage;
                outcome.RemainingHealth = remainingHealth;
                outcome.Defeated = remainingHealth <= 0;
                result.InvaderOutcomes.Add(outcome);
                result.RemainingInvaderHealth += remainingHealth;

                if (outcome.Defeated)
                {
                    result.DefeatedInvaderIds.Add(invader.InvaderId);
                    InvaderStats stats = GetInvaderStats(invader.Type, effectiveConfig);
                    result.ThreatReduction += Math.Max(0, stats.ThreatReductionOnDefeat);
                }
            }

            result.DefendersWon = result.RemainingInvaderHealth <= 0;

            int damageToDefenders = result.InvaderAttack <= 0
                ? 0
                : Math.Max(0, result.InvaderAttack - (result.DefenderDefense / 2));
            CalculateUnitLosses(location, defenders, damageToDefenders, effectiveConfig, result);
            AddFortressContribution(fortressOwner, result);
            AwardCombatPrestige(orderedInvaders, result, effectiveConfig);
            result.Contributions.Sort(CompareContributions);
            return result;
        }

        public static void ApplyCombatResult(GameState state, CombatResult result)
        {
            if (state == null || result == null)
            {
                return;
            }

            ApplyInvaderOutcomes(state, result);
            ApplyUnitLosses(state, result);
            ApplyContributions(state, result);
            state.Threat = ClampThreat(state.Threat - Math.Max(0, result.ThreatReduction), state.Config);

            if (result.DefeatedInvaderIds != null)
            {
                for (int i = 0; i < result.DefeatedInvaderIds.Count; i++)
                {
                    InvaderState defeated = FindInvader(state.Invaders, result.DefeatedInvaderIds[i]);
                    if (defeated != null && defeated.Type == InvaderType.Commander)
                    {
                        state.CommanderDefeated = true;
                    }
                }
            }

            TileState tile = state.FindTile(result.Location);
            if (tile != null)
            {
                tile.IsInvaderOccupied = HasLivingInvaderAt(state.Invaders, result.Location);
            }
        }

        public static CombatResult ResolveAndApplyCombat(GameState state, HexCoord location)
        {
            CombatResult result = ResolveCombat(state, location);
            ApplyCombatResult(state, result);
            return result;
        }

        public static List<PlayerRanking> GetRankings(GameState state)
        {
            List<PlayerRanking> rankings = new List<PlayerRanking>();
            if (state == null || state.Players == null)
            {
                return rankings;
            }

            for (int i = 0; i < state.Players.Count; i++)
            {
                PlayerState player = state.Players[i];
                if (player == null)
                {
                    continue;
                }

                PlayerRanking ranking = new PlayerRanking();
                ranking.PlayerId = player.PlayerId;
                ranking.DisplayName = player.DisplayName ?? string.Empty;
                int victoryPrestige = CalculateVictoryPrestige(state, player.PlayerId);
                ranking.Prestige = victoryPrestige;
                ranking.BoardPrestige = victoryPrestige;
                ranking.DefenseContribution = 0;
                ranking.CityCount = CountCities(state.Tiles, player.PlayerId);
                ranking.CompletedPersonalGoals = player.CompletedPersonalGoals;
                ranking.RemainingResourceCount = player.Resources == null ? 0 : player.Resources.Total;
                rankings.Add(ranking);
            }

            rankings.Sort(CompareRankings);
            for (int i = 0; i < rankings.Count; i++)
            {
                bool tiedWithPrevious = i > 0 && HasSameRankingScore(rankings[i - 1], rankings[i]);
                rankings[i].Rank = tiedWithPrevious ? rankings[i - 1].Rank : i + 1;
                bool tiedWithNext = i + 1 < rankings.Count &&
                                    HasSameRankingScore(rankings[i], rankings[i + 1]);
                rankings[i].IsTied = tiedWithPrevious || tiedWithNext;
            }

            return rankings;
        }

        public static VictoryResult EvaluateVictory(GameState state)
        {
            VictoryResult result = new VictoryResult();
            result.Status = VictoryStatus.InProgress;
            result.IsGameOver = false;
            result.Rankings = GetRankings(state);

            if (state == null)
            {
                result.Reason = "Game state is missing.";
                return result;
            }

            if (state.Phase != GamePhase.RoundEnd && state.Phase != GamePhase.Finished)
            {
                result.Reason = "Prestige victory is resolved after RoundEnd settlement.";
                return result;
            }

            int highestPrestige = result.Rankings.Count == 0
                ? 0
                : result.Rankings.Max(ranking => ranking.Prestige);
            if (highestPrestige < PrestigeVictoryTarget)
            {
                result.Reason = "No player has reached the prestige victory target.";
                return result;
            }

            result.WinnerPlayerIds = result.Rankings
                .Where(ranking => ranking.Prestige == highestPrestige)
                .Select(ranking => ranking.PlayerId)
                .OrderBy(playerId => playerId)
                .ToList();
            result.Status = result.WinnerPlayerIds.Count == 1
                ? VictoryStatus.IndividualVictory
                : VictoryStatus.Tie;
            result.IsGameOver = true;
            result.Reason = result.WinnerPlayerIds.Count == 1
                ? "One player reached the prestige target with the highest prestige."
                : "Multiple players share the highest prestige at or above the victory target.";
            return result;
        }

        private static GameConfig ConfigOrDefault(GameConfig config)
        {
            return config ?? new GameConfig();
        }

        private static int PositiveOrDefault(int value, int fallback)
        {
            return value > 0 ? value : Math.Max(1, fallback);
        }

        private static TechnologyDefinition CreateTechnologyDefinition(TechnologyId id,
            TechnologyBranch branch, int tier, string displayName, string description)
        {
            return new TechnologyDefinition
            {
                Id = id,
                Branch = branch,
                Tier = Math.Max(1, tier),
                DisplayName = displayName ?? string.Empty,
                Description = description ?? string.Empty,
                HasPrerequisite = false,
            };
        }

        private static TechnologyDefinition CreateTechnologyDefinition(TechnologyId id,
            TechnologyBranch branch, int tier, string displayName, string description,
            TechnologyId prerequisite)
        {
            TechnologyDefinition definition = CreateTechnologyDefinition(id, branch, tier,
                displayName, description);
            definition.HasPrerequisite = true;
            definition.Prerequisite = prerequisite;
            return definition;
        }

        private static TileState GetOwnedCityOrNull(GameState state, int playerId,
            int tileIndex, CitySpecialization requiredSpecialization)
        {
            if (state?.Tiles == null)
            {
                return null;
            }
            if (tileIndex < 0)
            {
                for (int i = 0; i < state.Tiles.Count; i++)
                {
                    TileState candidate = state.Tiles[i];
                    if (candidate != null && candidate.Structure == StructureType.City &&
                        candidate.StructureOwnerId == playerId &&
                        (requiredSpecialization == CitySpecialization.None ||
                         candidate.CitySpecialization == requiredSpecialization))
                    {
                        return candidate;
                    }
                }
                return null;
            }
            if (tileIndex >= state.Tiles.Count) return null;
            TileState tile = state.Tiles[tileIndex];
            return tile != null && tile.Structure == StructureType.City &&
                   tile.StructureOwnerId == playerId &&
                   (requiredSpecialization == CitySpecialization.None ||
                    tile.CitySpecialization == requiredSpecialization)
                ? tile
                : null;
        }

        private static uint MixMercenaryHash(uint hash, int value)
        {
            unchecked
            {
                hash ^= (uint)value;
                return hash * 16777619u;
            }
        }

        private static ResourceWallet CopyWallet(ResourceWallet wallet)
        {
            return wallet == null ? new ResourceWallet() : wallet.Copy();
        }

        private static void EnsurePlayerCollections(PlayerState player)
        {
            if (player.Resources == null)
            {
                player.Resources = new ResourceWallet();
            }

            if (player.Units == null)
            {
                player.Units = new List<UnitStack>();
            }

            if (player.ResearchedTechnologies == null)
            {
                player.ResearchedTechnologies = new List<TechnologyId>();
            }
        }

        private static TerrainType CreateRandomTerrain(RegionType region,
            ref uint randomState)
        {
            int roll = (int)(NextMapRandom(ref randomState) % 100u);
            return GetTerrainFromRoll(region, roll);
        }

        private static TerrainType GetTerrainFromRoll(RegionType region, int roll)
        {
            roll = Clamp(roll, 0, 99);
            switch (region)
            {
                case RegionType.Outer:
                    if (roll < 35) return TerrainType.Coast;
                    if (roll < 60) return TerrainType.Plains;
                    if (roll < 77) return TerrainType.Forest;
                    if (roll < 90) return TerrainType.Hills;
                    return TerrainType.Marsh;
                case RegionType.Central:
                    if (roll < 45) return TerrainType.Hills;
                    if (roll < 70) return TerrainType.Plains;
                    if (roll < 90) return TerrainType.Forest;
                    return TerrainType.Marsh;
                default:
                    if (roll < 35) return TerrainType.Plains;
                    if (roll < 62) return TerrainType.Forest;
                    if (roll < 84) return TerrainType.Hills;
                    if (roll < 96) return TerrainType.Marsh;
                    return TerrainType.Coast;
            }
        }

        private static List<HexCoord> CreateMapCoordinates(int radius)
        {
            var coordinates = new List<HexCoord>();
            for (int q = -radius; q <= radius; q++)
            {
                int minimumR = Math.Max(-radius, -q - radius);
                int maximumR = Math.Min(radius, -q + radius);
                for (int r = minimumR; r <= maximumR; r++)
                {
                    coordinates.Add(new HexCoord(q, r));
                }
            }
            coordinates.Sort(CompareMapCoordinates);
            return coordinates;
        }

        private static Dictionary<ResourceType, int> CreateBalancedResourceCounts(
            int tileCount, IList<ResourceType> resourceOrder)
        {
            int baseCount = tileCount / AllResourceTypes.Length;
            int remainder = tileCount % AllResourceTypes.Length;
            var counts = AllResourceTypes.ToDictionary(resource => resource,
                resource => baseCount);
            for (int i = 0; i < remainder; i++)
            {
                counts[resourceOrder[i]]++;
            }
            return counts;
        }

        private static void ReduceKnowledgeAndRedistribute(
            IDictionary<ResourceType, int> counts,
            int targetKnowledgeCount,
            IList<ResourceType> resourceOrder)
        {
            if (counts == null || !counts.TryGetValue(ResourceType.Knowledge,
                    out int currentKnowledgeCount))
            {
                return;
            }

            int excess = Math.Max(0, currentKnowledgeCount - targetKnowledgeCount);
            counts[ResourceType.Knowledge] = currentKnowledgeCount - excess;
            for (int i = 0; i < excess; i++)
            {
                ResourceType recipient = resourceOrder
                    .Where(resource => resource != ResourceType.Knowledge)
                    .OrderBy(resource => counts[resource])
                    .ThenBy(resource => resourceOrder.IndexOf(resource))
                    .First();
                counts[recipient]++;
            }
        }

        private static uint CreateMapRandomState(int mapSeed)
        {
            uint state = unchecked((uint)mapSeed) ^ 0xA341316Cu;
            return state == 0u ? 0xC8013EA4u : state;
        }

        private static uint NextMapRandom(ref uint state)
        {
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return state;
        }

        private static void Shuffle<T>(IList<T> values, ref uint state)
        {
            for (int i = values.Count - 1; i > 0; i--)
            {
                int swapIndex = (int)(NextMapRandom(ref state) % (uint)(i + 1));
                if (swapIndex == i) continue;
                T value = values[i];
                values[i] = values[swapIndex];
                values[swapIndex] = value;
            }
        }

        private static int CompareMapCoordinates(HexCoord left, HexCoord right)
        {
            int distanceComparison = Distance(new HexCoord(0, 0), left).CompareTo(
                Distance(new HexCoord(0, 0), right));
            return distanceComparison != 0 ? distanceComparison : left.CompareTo(right);
        }

        private static int CompareProductionGrants(ProductionGrant left, ProductionGrant right)
        {
            int playerComparison = left.PlayerId.CompareTo(right.PlayerId);
            if (playerComparison != 0)
            {
                return playerComparison;
            }

            int tileComparison = left.SourceTile.CompareTo(right.SourceTile);
            return tileComparison != 0 ? tileComparison : left.Resource.CompareTo(right.Resource);
        }

        private static bool TryGetTileProduction(GameState state, TileState tile,
            GameConfig config, out int ownerId, out int amount)
        {
            ownerId = -1;
            amount = 0;
            if (state == null || tile == null || !tile.HasResource ||
                tile.ProductionDisabledRoundsRemaining > 0)
            {
                return false;
            }

            ownerId = GetTerritoryOwnerId(state, tile);
            PlayerState owner = state.FindPlayer(ownerId);
            if (owner == null)
            {
                ownerId = -1;
                return false;
            }

            bool ownerHasProductiveStructure = tile.StructureOwnerId == ownerId &&
                                                (tile.Structure == StructureType.Settlement ||
                                                 tile.Structure == StructureType.City ||
                                                 tile.Structure == StructureType.Fortress);
            int baseAmount = ownerHasProductiveStructure && tile.Structure == StructureType.City
                ? Math.Max(1, config.CityProduction)
                : Math.Max(1, config.SettlementProduction);
            if (ownerHasProductiveStructure && tile.Structure == StructureType.City &&
                HasTechnologyEffect(owner, TechnologyId.OrganizedLabor))
            {
                baseAmount = SafePowerSum(baseAmount, 1);
            }
            amount = baseAmount + GetTraitProductionBonus(owner.Trait, tile.Resource,
                config ?? ConfigOrDefault(null));
            if (amount > 0)
            {
                return true;
            }

            amount = 0;
            return false;
        }

        private static int GetTraitProductionBonus(KingdomTrait trait, ResourceType resource,
            GameConfig config)
        {
            if (trait == KingdomTrait.Mining &&
                (resource == ResourceType.Iron || resource == ResourceType.Stone))
            {
                return Math.Max(0, config.MiningProductionBonus);
            }

            if (trait == KingdomTrait.Agriculture && resource == ResourceType.Food)
            {
                return Math.Max(0, config.AgricultureProductionBonus);
            }

            return 0;
        }

        private static List<CombatContribution> BuildContributions(HexCoord location,
            IList<UnitStack> defenders, GameConfig config, CombatResult result)
        {
            List<CombatContribution> contributions = new List<CombatContribution>();
            if (defenders == null)
            {
                return contributions;
            }

            for (int i = 0; i < defenders.Count; i++)
            {
                UnitStack stack = defenders[i];
                if (stack == null || stack.Count <= 0)
                {
                    continue;
                }

                bool local = stack.Coord == location;
                bool supportingArcher = stack.Type == UnitType.Archer &&
                                        Distance(stack.Coord, location) == 1;
                if (!local && !supportingArcher)
                {
                    continue;
                }

                UnitStats stats = GetUnitStats(stack.Type, config);
                int attack = Math.Max(0, stack.Count) * Math.Max(0, stats.Attack);
                int defense = local
                    ? Math.Max(0, stack.Count) * Math.Max(0, stats.Defense)
                    : 0;
                result.DefenderAttack += attack;
                result.DefenderDefense += defense;

                CombatContribution contribution = FindContribution(contributions, stack.PlayerId);
                if (contribution == null)
                {
                    contribution = new CombatContribution();
                    contribution.PlayerId = stack.PlayerId;
                    contributions.Add(contribution);
                }

                contribution.AttackContribution += attack;
                contribution.DefenseContribution += defense;
                contribution.UnitsCommitted += Math.Max(0, stack.Count);
            }

            return contributions;
        }

        private static CombatContribution FindContribution(List<CombatContribution> contributions,
            int playerId)
        {
            for (int i = 0; i < contributions.Count; i++)
            {
                if (contributions[i].PlayerId == playerId)
                {
                    return contributions[i];
                }
            }

            return null;
        }

        private static bool IsHostileUnitAt(GameState state, int playerId, HexCoord coord)
        {
            if (state?.Players == null) return false;
            for (int playerIndex = 0; playerIndex < state.Players.Count; playerIndex++)
            {
                PlayerState player = state.Players[playerIndex];
                if (player == null || player.PlayerId == playerId || player.Units == null)
                {
                    continue;
                }

                for (int unitIndex = 0; unitIndex < player.Units.Count; unitIndex++)
                {
                    UnitStack stack = player.Units[unitIndex];
                    if (stack != null && stack.Count > 0 && stack.Coord == coord)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static List<KingdomBattleStack> GetKingdomAttackParticipants(GameState state,
            int attackerPlayerId, int sourceTileIndex, int targetTileIndex,
            KingdomAttackSelection selection = null)
        {
            var result = new List<KingdomBattleStack>();
            PlayerState attacker = state?.FindPlayer(attackerPlayerId);
            if (attacker?.Units == null || state.Tiles == null || sourceTileIndex < 0 ||
                sourceTileIndex >= state.Tiles.Count || targetTileIndex < 0 ||
                targetTileIndex >= state.Tiles.Count || state.Tiles[sourceTileIndex] == null ||
                state.Tiles[targetTileIndex] == null)
            {
                return result;
            }

            HexCoord source = state.Tiles[sourceTileIndex].Coord;
            HexCoord target = state.Tiles[targetTileIndex].Coord;
            int distance = Distance(source, target);
            foreach (UnitType unitType in Enum.GetValues(typeof(UnitType)))
            {
                int available = 0;
                for (int i = 0; i < attacker.Units.Count; i++)
                {
                    UnitStack stack = attacker.Units[i];
                    if (stack != null && stack.Count > 0 && stack.Coord == source &&
                        stack.Type == unitType)
                    {
                        available = SafePowerSum(available, stack.Count);
                    }
                }
                if (available <= 0) continue;

                UnitStats stats = GetUnitStats(unitType, state.Config);
                bool rangedSupport = unitType == UnitType.Archer && distance > 0 &&
                                     distance <= GetKingdomAttackRange(state,
                                         attackerPlayerId, unitType);
                bool canAdvance = unitType != UnitType.Archer && distance > 0 &&
                                  CanReachTile(state, attackerPlayerId, sourceTileIndex,
                                      targetTileIndex, Math.Max(0, stats.Movement), true);
                if (!rangedSupport && !canAdvance) continue;

                int committed = selection == null ? available : selection.Get(unitType);
                committed = Math.Min(available, Math.Max(0, committed));
                if (committed <= 0) continue;
                result.Add(new KingdomBattleStack(attacker,
                    new UnitStack(attackerPlayerId, source, unitType, committed),
                    rangedSupport, canAdvance));
            }

            return result;
        }

        public static int GetKingdomAttackRange(UnitType unitType, GameConfig config = null)
        {
            if (unitType != UnitType.Archer) return 0;
            GameConfig effectiveConfig = ConfigOrDefault(config);
            return Math.Max(Math.Max(0, GetUnitStats(unitType, effectiveConfig).Range),
                PositiveOrDefault(effectiveConfig.ArcherMinimumKingdomAttackRange,
                    DefaultArcherKingdomAttackRange));
        }

        public static int GetKingdomAttackRange(GameState state, int playerId,
            UnitType unitType)
        {
            int range = GetKingdomAttackRange(unitType, state?.Config);
            if (unitType == UnitType.Archer && HasTechnologyEffect(
                    state?.FindPlayer(playerId), TechnologyId.CompositeBow))
            {
                range = SafePowerSum(range, 1);
            }
            return range;
        }

        private static bool ValidateKingdomAttackSelection(GameState state,
            int attackerPlayerId, int sourceTileIndex, int targetTileIndex,
            KingdomAttackSelection selection, out string failureReason)
        {
            failureReason = string.Empty;
            if (selection == null) return true;
            if (selection.MilitiaCount < 0 || selection.ArcherCount < 0 ||
                selection.KnightCount < 0)
            {
                failureReason = "공격 병력 수는 0 이상이어야 합니다.";
                return false;
            }
            if (selection.TotalCount <= 0)
            {
                failureReason = "공격에 참가할 병력을 한 명 이상 선택하세요.";
                return false;
            }
            List<KingdomBattleStack> available = GetKingdomAttackParticipants(state,
                attackerPlayerId, sourceTileIndex, targetTileIndex, null);
            foreach (UnitType unitType in Enum.GetValues(typeof(UnitType)))
            {
                int eligible = available
                    .Where(item => item.Stack.Type == unitType)
                    .Sum(item => Math.Max(0, item.Stack.Count));
                if (selection.Get(unitType) > eligible)
                {
                    failureReason = unitType + " 병력을 선택한 수만큼 전투에 투입할 수 없습니다.";
                    return false;
                }
            }
            return true;
        }

        private static bool CanReachTile(GameState state, int playerId, int sourceTileIndex,
            int targetTileIndex, int maximumDistance, bool allowHostileTarget)
        {
            if (maximumDistance <= 0) return false;
            if (!CanReachWithinSteps(state, playerId, sourceTileIndex, targetTileIndex,
                    maximumDistance, allowHostileTarget))
            {
                return false;
            }
            int scale = PositiveOrDefault(state?.Config == null
                    ? 0
                    : state.Config.MovementPointScale,
                DefaultMovementPointScale);
            int budget = SafePowerProduct(maximumDistance, scale);
            PlayerState player = state?.FindPlayer(playerId);
            if (HasTechnologyEffect(player, TechnologyId.Logistics))
            {
                budget = SafePowerSum(budget, 1);
            }
            if (HasTechnologyEffect(player, TechnologyId.TradeNetwork) &&
                state?.Tiles != null && sourceTileIndex >= 0 &&
                sourceTileIndex < state.Tiles.Count && state.Tiles[sourceTileIndex] != null &&
                state.Tiles[sourceTileIndex].RoadOwnerId == playerId)
            {
                budget = SafePowerSum(budget, 1);
            }
            int cost = GetMinimumMovementPointCost(state, playerId, sourceTileIndex,
                targetTileIndex, allowHostileTarget);
            bool adjacent = state?.Tiles != null && sourceTileIndex >= 0 &&
                            sourceTileIndex < state.Tiles.Count && targetTileIndex >= 0 &&
                            targetTileIndex < state.Tiles.Count &&
                            state.Tiles[sourceTileIndex] != null &&
                            state.Tiles[targetTileIndex] != null &&
                            Distance(state.Tiles[sourceTileIndex].Coord,
                                state.Tiles[targetTileIndex].Coord) == 1;
            return cost > 0 && (adjacent || cost <= budget);
        }

        private static List<KingdomBattleStack> GetKingdomDefenders(GameState state,
            int attackerPlayerId, HexCoord target)
        {
            var result = new List<KingdomBattleStack>();
            if (state?.Players == null) return result;
            for (int playerIndex = 0; playerIndex < state.Players.Count; playerIndex++)
            {
                PlayerState player = state.Players[playerIndex];
                if (player == null || player.PlayerId == attackerPlayerId || player.Units == null)
                {
                    continue;
                }

                for (int unitIndex = 0; unitIndex < player.Units.Count; unitIndex++)
                {
                    UnitStack stack = player.Units[unitIndex];
                    if (stack != null && stack.Count > 0 && stack.Coord == target)
                    {
                        result.Add(new KingdomBattleStack(player, stack));
                    }
                }
            }

            return result;
        }

        private static int GetBattleAttackPower(List<KingdomBattleStack> stacks,
            GameConfig config)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                KingdomBattleStack item = stacks[i];
                UnitStats stats = GetUnitStats(item.Stack.Type, config);
                int attack = Math.Max(0, stats.Attack);
                if (item.Stack.Type == UnitType.Knight &&
                    HasTechnologyEffect(item.Player, TechnologyId.Chivalry))
                {
                    attack = SafePowerSum(attack, 1);
                }
                total = SafePowerSum(total,
                    SafePowerProduct(attack, item.Stack.Count));
            }
            return total;
        }

        private static int GetRangedBattleAttackPower(List<KingdomBattleStack> stacks,
            GameConfig config)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                KingdomBattleStack item = stacks[i];
                if (!item.IsRangedSupport) continue;
                UnitStats stats = GetUnitStats(item.Stack.Type, config);
                total = SafePowerSum(total,
                    SafePowerProduct(stats.Attack, item.Stack.Count));
            }
            return total;
        }

        private static List<KingdomAttackCommitment> CreateAttackCommitments(
            List<KingdomBattleStack> stacks)
        {
            var result = new List<KingdomAttackCommitment>();
            for (int i = 0; i < stacks.Count; i++)
            {
                KingdomBattleStack item = stacks[i];
                result.Add(new KingdomAttackCommitment
                {
                    UnitType = item.Stack.Type,
                    Count = Math.Max(0, item.Stack.Count),
                    IsRangedSupport = item.IsRangedSupport,
                    CanAdvanceOnVictory = item.CanAdvanceOnVictory,
                });
            }
            result.Sort((left, right) => left.UnitType.CompareTo(right.UnitType));
            return result;
        }

        private static int GetBattleDefensePower(List<KingdomBattleStack> stacks,
            GameConfig config)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                KingdomBattleStack item = stacks[i];
                UnitStats stats = GetUnitStats(item.Stack.Type, config);
                total = SafePowerSum(total,
                    SafePowerProduct(stats.Defense, item.Stack.Count));
            }
            return total;
        }

        private static void CalculateKingdomBattleCasualties(List<KingdomBattleStack> stacks,
            int incomingPower, bool eliminateAll, GameConfig config,
            List<KingdomAttackCasualty> casualtyRecords)
        {
            var ordered = new List<KingdomBattleStack>(stacks);
            ordered.Sort((left, right) =>
            {
                int comparison = left.Stack.Type.CompareTo(right.Stack.Type);
                if (comparison != 0) return comparison;
                comparison = left.Player.PlayerId.CompareTo(right.Player.PlayerId);
                if (comparison != 0) return comparison;
                return left.Stack.Coord.CompareTo(right.Stack.Coord);
            });

            int remainingPower = Math.Max(0, incomingPower);
            for (int i = 0; i < ordered.Count; i++)
            {
                KingdomBattleStack item = ordered[i];
                int living = Math.Max(0, item.Stack.Count);
                if (living == 0) continue;
                int casualties;
                if (eliminateAll)
                {
                    casualties = living;
                }
                else
                {
                    int durability = Math.Max(1,
                        GetUnitStats(item.Stack.Type, config).Defense + 1);
                    casualties = Math.Min(living, remainingPower / durability);
                    if (casualties <= 0) break;
                    remainingPower -= casualties * durability;
                }

                AddKingdomCasualty(casualtyRecords, item.Player.PlayerId,
                    item.Stack.Type, item.Stack.Coord, casualties);
            }
        }

        private static void AddKingdomCasualty(List<KingdomAttackCasualty> records,
            int playerId, UnitType unitType, HexCoord coord, int count)
        {
            if (count <= 0) return;
            for (int i = 0; i < records.Count; i++)
            {
                KingdomAttackCasualty record = records[i];
                if (record.PlayerId == playerId && record.UnitType == unitType &&
                    record.Coord == coord)
                {
                    record.Count += count;
                    return;
                }
            }

            records.Add(new KingdomAttackCasualty
            {
                PlayerId = playerId,
                UnitType = unitType,
                Count = count,
                Coord = coord,
            });
        }

        private static int CountKingdomCasualties(List<KingdomAttackCasualty> records)
        {
            int total = 0;
            for (int i = 0; i < records.Count; i++)
            {
                total = SafePowerSum(total, Math.Max(0, records[i].Count));
            }
            return total;
        }

        private static void ApplyKingdomCasualties(GameState state,
            List<KingdomAttackCasualty> records)
        {
            for (int recordIndex = 0; recordIndex < records.Count; recordIndex++)
            {
                KingdomAttackCasualty record = records[recordIndex];
                PlayerState player = state.FindPlayer(record.PlayerId);
                if (player?.Units == null) continue;
                int remaining = Math.Max(0, record.Count);
                for (int stackIndex = 0; stackIndex < player.Units.Count && remaining > 0;
                     stackIndex++)
                {
                    UnitStack stack = player.Units[stackIndex];
                    if (stack == null || stack.Count <= 0 || stack.Type != record.UnitType ||
                        stack.Coord != record.Coord)
                    {
                        continue;
                    }

                    int applied = Math.Min(stack.Count, remaining);
                    stack.Count -= applied;
                    remaining -= applied;
                }
            }
        }

        private static int CountLivingBattleUnits(List<KingdomBattleStack> stacks)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                total = SafePowerSum(total, Math.Max(0, stacks[i].Stack.Count));
            }
            return total;
        }

        private static int CountSurvivingAdvancingUnits(List<KingdomBattleStack> stacks,
            List<KingdomAttackCasualty> casualties)
        {
            int total = 0;
            for (int i = 0; i < stacks.Count; i++)
            {
                KingdomBattleStack item = stacks[i];
                if (!item.CanAdvanceOnVictory) continue;
                int losses = GetKingdomCasualtyCount(casualties, item.Player.PlayerId,
                    item.Stack.Type, item.Stack.Coord);
                total = SafePowerSum(total, Math.Max(0, item.Stack.Count - losses));
            }
            return total;
        }

        private static int GetKingdomCasualtyCount(List<KingdomAttackCasualty> records,
            int playerId, UnitType unitType, HexCoord coord)
        {
            if (records == null) return 0;
            int total = 0;
            for (int i = 0; i < records.Count; i++)
            {
                KingdomAttackCasualty record = records[i];
                if (record != null && record.PlayerId == playerId &&
                    record.UnitType == unitType && record.Coord == coord)
                {
                    total = SafePowerSum(total, Math.Max(0, record.Count));
                }
            }
            return total;
        }

        private static void AdvanceSurvivingAttackers(GameState state,
            List<KingdomBattleStack> committed, List<KingdomAttackCasualty> casualties,
            HexCoord target)
        {
            if (state == null || committed == null) return;
            for (int i = 0; i < committed.Count; i++)
            {
                KingdomBattleStack item = committed[i];
                if (!item.CanAdvanceOnVictory) continue;
                int losses = GetKingdomCasualtyCount(casualties, item.Player.PlayerId,
                    item.Stack.Type, item.Stack.Coord);
                int remainingToMove = Math.Max(0, item.Stack.Count - losses);
                PlayerState player = state.FindPlayer(item.Player.PlayerId);
                if (remainingToMove <= 0 || player?.Units == null) continue;
                int moved = 0;
                for (int stackIndex = 0; stackIndex < player.Units.Count &&
                     remainingToMove > 0; stackIndex++)
                {
                    UnitStack sourceStack = player.Units[stackIndex];
                    if (sourceStack == null || sourceStack.Count <= 0 ||
                        sourceStack.Type != item.Stack.Type ||
                        sourceStack.Coord != item.Stack.Coord)
                    {
                        continue;
                    }
                    int count = Math.Min(sourceStack.Count, remainingToMove);
                    sourceStack.Count -= count;
                    remainingToMove -= count;
                    moved = SafePowerSum(moved, count);
                }
                if (moved > 0)
                {
                    player.Units.Add(new UnitStack(player.PlayerId, target,
                        item.Stack.Type, moved));
                }
            }
            RemoveEmptyKingdomStacks(state);
        }

        private static void RemoveEmptyKingdomStacks(GameState state)
        {
            if (state?.Players == null) return;
            for (int i = 0; i < state.Players.Count; i++)
            {
                PlayerState player = state.Players[i];
                player?.Units?.RemoveAll(stack => stack == null || stack.Count <= 0);
            }
        }

        private static int GetPlayerUnitPowerAt(GameState state, int playerId, HexCoord coord,
            bool attack)
        {
            PlayerState player = state?.FindPlayer(playerId);
            if (player?.Units == null) return 0;
            int total = 0;
            for (int i = 0; i < player.Units.Count; i++)
            {
                UnitStack stack = player.Units[i];
                if (stack == null || stack.Count <= 0 || stack.Coord != coord) continue;
                UnitStats stats = GetUnitStats(stack.Type, state.Config);
                int value = attack ? stats.Attack : stats.Defense;
                if (attack && stack.Type == UnitType.Knight &&
                    HasTechnologyEffect(player, TechnologyId.Chivalry))
                {
                    value = SafePowerSum(value, 1);
                }
                total = SafePowerSum(total, SafePowerProduct(
                    value, stack.Count));
            }
            return total;
        }

        private static int SafePowerProduct(int value, int count)
        {
            long product = (long)Math.Max(0, value) * Math.Max(0, count);
            return product >= int.MaxValue ? int.MaxValue : (int)product;
        }

        private static int SafePowerSum(params int[] values)
        {
            long total = 0;
            for (int i = 0; i < values.Length; i++)
            {
                total += Math.Max(0, values[i]);
                if (total >= int.MaxValue) return int.MaxValue;
            }
            return (int)total;
        }

        public static int GetTerrainDefenseBonus(TileState tile, GameConfig config)
        {
            if (tile == null)
            {
                return 0;
            }
            GameConfig effectiveConfig = ConfigOrDefault(config);

            if (tile.HasExplicitTerrain)
            {
                return GetTerrainDefenseBonus(tile.Terrain, effectiveConfig);
            }

            switch (tile.Region)
            {
                case RegionType.Developed:
                    return Math.Max(0, effectiveConfig.DevelopedTerrainDefenseBonus);
                case RegionType.Central:
                    return Math.Max(0, effectiveConfig.CentralTerrainDefenseBonus);
                default:
                    return 0;
            }
        }

        public static int GetTerrainDefenseBonus(TerrainType terrain,
            GameConfig config = null)
        {
            GameConfig effectiveConfig = ConfigOrDefault(config);
            switch (terrain)
            {
                case TerrainType.Forest:
                    return Math.Max(0, effectiveConfig.ForestTerrainDefenseBonus);
                case TerrainType.Hills:
                    return Math.Max(0, effectiveConfig.HillsTerrainDefenseBonus);
                case TerrainType.Marsh:
                    return Math.Max(0, effectiveConfig.MarshTerrainDefenseBonus);
                case TerrainType.Coast:
                    return Math.Max(0, effectiveConfig.CoastTerrainDefenseBonus);
                default:
                    return Math.Max(0, effectiveConfig.PlainsTerrainDefenseBonus);
            }
        }

        public static int GetTerrainDefenseBonus(GameState state, TileState tile)
        {
            int bonus = GetTerrainDefenseBonus(tile, state?.Config);
            int ownerId = GetTerritoryOwnerId(state, tile);
            if (ownerId >= 0 && HasTechnologyEffect(state?.FindPlayer(ownerId),
                    TechnologyId.Fortification))
            {
                bonus = SafePowerSum(bonus, 1);
            }
            return bonus;
        }

        private sealed class KingdomBattleStack
        {
            public readonly PlayerState Player;
            public readonly UnitStack Stack;
            public readonly bool IsRangedSupport;
            public readonly bool CanAdvanceOnVictory;

            public KingdomBattleStack(PlayerState player, UnitStack stack)
                : this(player, stack, false, false)
            {
            }

            public KingdomBattleStack(PlayerState player, UnitStack stack,
                bool isRangedSupport, bool canAdvanceOnVictory)
            {
                Player = player;
                Stack = stack;
                IsRangedSupport = isRangedSupport;
                CanAdvanceOnVictory = canAdvanceOnVictory;
            }
        }

        private readonly struct UnitStackKey : IEquatable<UnitStackKey>
        {
            public readonly HexCoord Coord;
            public readonly UnitType Type;

            public UnitStackKey(HexCoord coord, UnitType type)
            {
                Coord = coord;
                Type = type;
            }

            public bool Equals(UnitStackKey other)
            {
                return Coord == other.Coord && Type == other.Type;
            }

            public override bool Equals(object obj)
            {
                return obj is UnitStackKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (Coord.GetHashCode() * 397) ^ (int)Type;
                }
            }
        }

        private static PlayerState FindPlayer(IList<PlayerState> players, int playerId)
        {
            if (players == null)
            {
                return null;
            }

            for (int i = 0; i < players.Count; i++)
            {
                PlayerState player = players[i];
                if (player != null && player.PlayerId == playerId)
                {
                    return player;
                }
            }

            return null;
        }

        private static List<InvaderState> CopyAndSortLivingInvaders(IList<InvaderState> invaders,
            HexCoord location)
        {
            List<InvaderState> result = new List<InvaderState>();
            if (invaders == null)
            {
                return result;
            }

            for (int i = 0; i < invaders.Count; i++)
            {
                InvaderState invader = invaders[i];
                if (invader != null && invader.Coord == location && !invader.IsDefeated &&
                    invader.CurrentHealth > 0)
                {
                    result.Add(invader);
                }
            }

            result.Sort(CompareInvadersForDamage);
            return result;
        }

        private static int CompareInvadersForDamage(InvaderState left, InvaderState right)
        {
            // Regular troops absorb damage before the boss; otherwise IDs provide stable ordering.
            int leftCommander = left.Type == InvaderType.Commander ? 1 : 0;
            int rightCommander = right.Type == InvaderType.Commander ? 1 : 0;
            int commanderComparison = leftCommander.CompareTo(rightCommander);
            if (commanderComparison != 0)
            {
                return commanderComparison;
            }

            int typeComparison = left.Type.CompareTo(right.Type);
            return typeComparison != 0 ? typeComparison : left.InvaderId.CompareTo(right.InvaderId);
        }

        private static void CalculateUnitLosses(HexCoord location, IList<UnitStack> defenders,
            int damage, GameConfig config, CombatResult result)
        {
            if (damage <= 0 || defenders == null)
            {
                return;
            }

            List<UnitStack> ordered = new List<UnitStack>();
            for (int i = 0; i < defenders.Count; i++)
            {
                UnitStack stack = defenders[i];
                if (stack != null && stack.Count > 0 && stack.Coord == location)
                {
                    ordered.Add(stack);
                }
            }

            ordered.Sort(CompareUnitStacksForLoss);
            int remainingDamage = damage;
            for (int i = 0; i < ordered.Count && remainingDamage > 0; i++)
            {
                UnitStack stack = ordered[i];
                UnitStats stats = GetUnitStats(stack.Type, config);
                int durability = Math.Max(1, stats.Defense + 1);
                int losses = Math.Min(stack.Count, (remainingDamage + durability - 1) / durability);
                if (losses <= 0)
                {
                    continue;
                }

                UnitLoss loss = FindUnitLoss(result.UnitLosses, stack.PlayerId, stack.Type);
                if (loss == null)
                {
                    loss = new UnitLoss();
                    loss.PlayerId = stack.PlayerId;
                    loss.Type = stack.Type;
                    result.UnitLosses.Add(loss);
                }

                loss.Count += losses;
                remainingDamage -= losses * durability;
                CombatContribution contribution = FindContribution(result.Contributions,
                    stack.PlayerId);
                if (contribution != null)
                {
                    contribution.UnitsLost += losses;
                }
            }
        }

        private static int CompareUnitStacksForLoss(UnitStack left, UnitStack right)
        {
            int typeComparison = left.Type.CompareTo(right.Type);
            return typeComparison != 0 ? typeComparison : left.PlayerId.CompareTo(right.PlayerId);
        }

        private static UnitLoss FindUnitLoss(List<UnitLoss> losses, int playerId, UnitType type)
        {
            for (int i = 0; i < losses.Count; i++)
            {
                UnitLoss loss = losses[i];
                if (loss.PlayerId == playerId && loss.Type == type)
                {
                    return loss;
                }
            }

            return null;
        }

        private static void AwardCombatPrestige(List<InvaderState> invaders,
            CombatResult result, GameConfig config)
        {
            if (result.DefeatedInvaderIds == null || result.DefeatedInvaderIds.Count == 0 ||
                result.Contributions.Count == 0)
            {
                return;
            }

            int prestigePool = 0;
            for (int i = 0; i < result.DefeatedInvaderIds.Count; i++)
            {
                InvaderState invader = FindInvader(invaders, result.DefeatedInvaderIds[i]);
                if (invader != null)
                {
                    prestigePool += GetInvaderDefeatPrestige(invader.Type, config);
                }
            }

            int totalContribution = 0;
            for (int i = 0; i < result.Contributions.Count; i++)
            {
                CombatContribution contribution = result.Contributions[i];
                totalContribution += contribution.AttackContribution + contribution.DefenseContribution;
            }

            int minimum = Math.Max(0, config.MinimumCombatParticipationPrestige);
            for (int i = 0; i < result.Contributions.Count; i++)
            {
                CombatContribution contribution = result.Contributions[i];
                int weighted = contribution.AttackContribution + contribution.DefenseContribution;
                int proportional = totalContribution <= 0
                    ? 0
                    : (prestigePool * weighted) / totalContribution;
                contribution.PrestigeAwarded = Math.Max(minimum, proportional);
            }
        }

        private static void AddFortressContribution(int fortressOwner, CombatResult result)
        {
            if (fortressOwner < 0 || result.FortressBonus <= 0)
            {
                return;
            }

            CombatContribution contribution = FindContribution(result.Contributions, fortressOwner);
            if (contribution == null)
            {
                contribution = new CombatContribution();
                contribution.PlayerId = fortressOwner;
                result.Contributions.Add(contribution);
            }

            contribution.DefenseContribution += result.FortressBonus;
        }

        private static int CompareContributions(CombatContribution left, CombatContribution right)
        {
            return left.PlayerId.CompareTo(right.PlayerId);
        }

        private static void ApplyInvaderOutcomes(GameState state, CombatResult result)
        {
            if (state.Invaders == null || result.InvaderOutcomes == null)
            {
                return;
            }

            for (int i = 0; i < result.InvaderOutcomes.Count; i++)
            {
                InvaderOutcome outcome = result.InvaderOutcomes[i];
                InvaderState invader = FindInvader(state.Invaders, outcome.InvaderId);
                if (invader == null)
                {
                    continue;
                }

                invader.CurrentHealth = Math.Max(0, outcome.RemainingHealth);
                invader.IsDefeated = outcome.Defeated || invader.CurrentHealth == 0;
            }
        }

        private static void ApplyUnitLosses(GameState state, CombatResult result)
        {
            if (state.Players == null || result.UnitLosses == null)
            {
                return;
            }

            for (int i = 0; i < result.UnitLosses.Count; i++)
            {
                UnitLoss loss = result.UnitLosses[i];
                PlayerState player = state.FindPlayer(loss.PlayerId);
                if (player == null || player.Units == null)
                {
                    continue;
                }

                int remainingLosses = Math.Max(0, loss.Count);
                for (int stackIndex = 0; stackIndex < player.Units.Count && remainingLosses > 0;
                     stackIndex++)
                {
                    UnitStack stack = player.Units[stackIndex];
                    if (stack == null || stack.Type != loss.Type || stack.Coord != result.Location ||
                        stack.Count <= 0)
                    {
                        continue;
                    }

                    int applied = Math.Min(stack.Count, remainingLosses);
                    stack.Count -= applied;
                    remainingLosses -= applied;
                }
            }
        }

        private static void ApplyContributions(GameState state, CombatResult result)
        {
            if (result.Contributions == null)
            {
                return;
            }

            for (int i = 0; i < result.Contributions.Count; i++)
            {
                CombatContribution contribution = result.Contributions[i];
                PlayerState player = state.FindPlayer(contribution.PlayerId);
                if (player == null)
                {
                    continue;
                }

                player.DefenseContribution = SaturatingAddCounter(
                    player.DefenseContribution,
                    (long)Math.Max(0, contribution.AttackContribution) +
                    Math.Max(0, contribution.DefenseContribution));
                player.Prestige = SaturatingAddCounter(player.Prestige,
                    contribution.PrestigeAwarded);
                if (contribution.UnitsCommitted > 0)
                {
                    player.Influence = SaturatingAddCounter(player.Influence,
                        ConfigOrDefault(state.Config).DefenseParticipationInfluence);
                }
            }
        }

        private static InvaderState FindInvader(IList<InvaderState> invaders, int invaderId)
        {
            if (invaders == null)
            {
                return null;
            }

            for (int i = 0; i < invaders.Count; i++)
            {
                InvaderState invader = invaders[i];
                if (invader != null && invader.InvaderId == invaderId)
                {
                    return invader;
                }
            }

            return null;
        }

        private static bool HasLivingInvaderAt(IList<InvaderState> invaders, HexCoord coord)
        {
            if (invaders == null)
            {
                return false;
            }

            for (int i = 0; i < invaders.Count; i++)
            {
                InvaderState invader = invaders[i];
                if (invader != null && invader.Coord == coord && !invader.IsDefeated &&
                    invader.CurrentHealth > 0)
                {
                    return true;
                }
            }

            return false;
        }

        private static int CountCities(IList<TileState> tiles, int playerId)
        {
            if (tiles == null)
            {
                return 0;
            }

            int count = 0;
            for (int i = 0; i < tiles.Count; i++)
            {
                TileState tile = tiles[i];
                if (tile != null && tile.StructureOwnerId == playerId &&
                    tile.Structure == StructureType.City)
                {
                    count++;
                }
            }

            return count;
        }

        private static int CompareRankings(PlayerRanking left, PlayerRanking right)
        {
            int comparison = right.Prestige.CompareTo(left.Prestige);
            if (comparison != 0) return comparison;
            comparison = right.CityCount.CompareTo(left.CityCount);
            if (comparison != 0) return comparison;
            comparison = right.CompletedPersonalGoals.CompareTo(left.CompletedPersonalGoals);
            if (comparison != 0) return comparison;
            comparison = right.RemainingResourceCount.CompareTo(left.RemainingResourceCount);
            return comparison != 0 ? comparison : left.PlayerId.CompareTo(right.PlayerId);
        }

        private static bool HasSameRankingScore(PlayerRanking left, PlayerRanking right)
        {
            return left.Prestige == right.Prestige &&
                   left.CityCount == right.CityCount &&
                   left.CompletedPersonalGoals == right.CompletedPersonalGoals &&
                   left.RemainingResourceCount == right.RemainingResourceCount;
        }

        private static VictoryResult SharedDefeat(VictoryResult result, string reason)
        {
            result.Status = VictoryStatus.SharedDefeat;
            result.IsGameOver = true;
            result.Reason = reason;
            return result;
        }

        private static int Clamp(int value, int minimum, int maximum)
        {
            if (value < minimum) return minimum;
            if (value > maximum) return maximum;
            return value;
        }
    }
}
