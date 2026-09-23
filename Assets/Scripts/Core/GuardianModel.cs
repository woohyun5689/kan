using System;
using System.Collections.Generic;

namespace ContinentGuardian
{
    public enum ResourceType
    {
        Wood,
        Food,
        Stone,
        Iron,
        Knowledge
    }

    public enum RegionType
    {
        Outer,
        Developed,
        Central
    }

    /// <summary>
    /// Physical terrain is independent from a tile's resource and strategic map region.
    /// Plains remains zero so legacy JSON has a safe enum value before normalization.
    /// </summary>
    public enum TerrainType
    {
        Plains = 0,
        Forest = 1,
        Hills = 2,
        Marsh = 3,
        Coast = 4
    }

    public enum StructureType
    {
        None,
        Road,
        Settlement,
        City,
        Fortress
    }

    public enum UnitType
    {
        Militia,
        Archer,
        Knight
    }

    public enum InvaderType
    {
        Scout,
        Infantry,
        Siege,
        Commander
    }

    public enum KingdomTrait
    {
        Commerce,
        Mining,
        Agriculture,
        Military,
        Scholarship,
        Fortress
    }

    /// <summary>
    /// The three long-term development paths. Explicit numeric values keep JSON saves stable
    /// if presentation ordering changes later.
    /// </summary>
    public enum TechnologyBranch
    {
        Economy = 0,
        Military = 1,
        Defense = 2
    }

    /// <summary>
    /// Nine technologies arranged as three ordered, three-tier branches.
    /// </summary>
    public enum TechnologyId
    {
        OrganizedLabor = 0,
        TradeNetwork = 1,
        Currency = 2,
        Logistics = 3,
        CompositeBow = 4,
        Chivalry = 5,
        Masonry = 6,
        Fortification = 7,
        StandingGuard = 8
    }

    public enum CitySpecialization
    {
        None = 0,
        Market = 1,
        Barracks = 2,
        Academy = 3
    }

    public enum GamePhase
    {
        Setup = 0,
        Production = 1,
        Trade = 2,
        Action = 3,
        // Numeric legacy slots are retained so v1/v2 JSON remains migratable.
        Combat = 4,
        Invader = 5,
        RoundEnd = 6,
        Finished = 7
    }

    public enum GameActionType
    {
        None,
        BuildRoad,
        BuildSettlement,
        UpgradeCity,
        BuildFortress,
        RecruitMilitia,
        RecruitArcher,
        RecruitKnight,
        MoveUnits,
        ResearchTechnology,
        UseSpecialCard,
        EndActions,
        HireMercenaries,
        AttackKingdom
    }

    public enum ThreatBand
    {
        BasicInvasion,
        ReinforcedInvasion,
        ProductionShortage,
        EmpoweredCommander,
        Defeat
    }

    public enum VictoryStatus
    {
        InProgress,
        SharedDefeat,
        IndividualVictory,
        Tie
    }

    [Serializable]
    public sealed class ResourceWallet : IEquatable<ResourceWallet>
    {
        public int Wood;
        public int Food;
        public int Stone;
        public int Iron;
        public int Knowledge;

        public ResourceWallet()
        {
        }

        public ResourceWallet(int wood, int food, int stone, int iron, int knowledge)
        {
            Wood = Math.Max(0, wood);
            Food = Math.Max(0, food);
            Stone = Math.Max(0, stone);
            Iron = Math.Max(0, iron);
            Knowledge = Math.Max(0, knowledge);
        }

        public int Total
        {
            get
            {
                long total = (long)Math.Max(0, Wood) + Math.Max(0, Food) +
                             Math.Max(0, Stone) + Math.Max(0, Iron) +
                             Math.Max(0, Knowledge);
                return total >= int.MaxValue ? int.MaxValue : (int)total;
            }
        }

        public bool IsEmpty
        {
            get { return Total == 0; }
        }

        public int this[ResourceType type]
        {
            get { return Get(type); }
            set { Set(type, value); }
        }

        public int Get(ResourceType type)
        {
            switch (type)
            {
                case ResourceType.Wood: return Wood;
                case ResourceType.Food: return Food;
                case ResourceType.Stone: return Stone;
                case ResourceType.Iron: return Iron;
                case ResourceType.Knowledge: return Knowledge;
                default: throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public void Set(ResourceType type, int amount)
        {
            amount = Math.Max(0, amount);
            switch (type)
            {
                case ResourceType.Wood: Wood = amount; break;
                case ResourceType.Food: Food = amount; break;
                case ResourceType.Stone: Stone = amount; break;
                case ResourceType.Iron: Iron = amount; break;
                case ResourceType.Knowledge: Knowledge = amount; break;
                default: throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public void Add(ResourceType type, int amount)
        {
            long total = (long)Get(type) + amount;
            Set(type, total <= 0 ? 0 : total >= int.MaxValue ? int.MaxValue : (int)total);
        }

        public void Add(ResourceWallet other)
        {
            if (other == null)
            {
                return;
            }

            Wood = SaturatingResourceSum(Wood, other.Wood);
            Food = SaturatingResourceSum(Food, other.Food);
            Stone = SaturatingResourceSum(Stone, other.Stone);
            Iron = SaturatingResourceSum(Iron, other.Iron);
            Knowledge = SaturatingResourceSum(Knowledge, other.Knowledge);
        }

        private static int SaturatingResourceSum(int current, int addition)
        {
            long total = (long)Math.Max(0, current) + Math.Max(0, addition);
            return total >= int.MaxValue ? int.MaxValue : (int)total;
        }

        public bool CanAfford(ResourceWallet cost)
        {
            return cost != null &&
                   Wood >= cost.Wood &&
                   Food >= cost.Food &&
                   Stone >= cost.Stone &&
                   Iron >= cost.Iron &&
                   Knowledge >= cost.Knowledge;
        }

        public bool TrySpend(ResourceWallet cost)
        {
            if (!CanAfford(cost))
            {
                return false;
            }

            Wood -= cost.Wood;
            Food -= cost.Food;
            Stone -= cost.Stone;
            Iron -= cost.Iron;
            Knowledge -= cost.Knowledge;
            return true;
        }

        public ResourceWallet Copy()
        {
            return new ResourceWallet(Wood, Food, Stone, Iron, Knowledge);
        }

        public void Clear()
        {
            Wood = 0;
            Food = 0;
            Stone = 0;
            Iron = 0;
            Knowledge = 0;
        }

        public bool Equals(ResourceWallet other)
        {
            return other != null && Wood == other.Wood && Food == other.Food &&
                   Stone == other.Stone && Iron == other.Iron && Knowledge == other.Knowledge;
        }

        public override bool Equals(object obj)
        {
            return Equals(obj as ResourceWallet);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Wood;
                hash = (hash * 397) ^ Food;
                hash = (hash * 397) ^ Stone;
                hash = (hash * 397) ^ Iron;
                hash = (hash * 397) ^ Knowledge;
                return hash;
            }
        }

        public override string ToString()
        {
            return string.Format("Wood {0}, Food {1}, Stone {2}, Iron {3}, Knowledge {4}",
                Wood, Food, Stone, Iron, Knowledge);
        }
    }

    [Serializable]
    public struct HexCoord : IEquatable<HexCoord>, IComparable<HexCoord>
    {
        public int Q;
        public int R;

        public int S
        {
            get { return -Q - R; }
        }

        public HexCoord(int q, int r)
        {
            Q = q;
            R = r;
        }

        public bool Equals(HexCoord other)
        {
            return Q == other.Q && R == other.R;
        }

        public override bool Equals(object obj)
        {
            return obj is HexCoord && Equals((HexCoord)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Q * 397) ^ R;
            }
        }

        public int CompareTo(HexCoord other)
        {
            int qComparison = Q.CompareTo(other.Q);
            return qComparison != 0 ? qComparison : R.CompareTo(other.R);
        }

        public override string ToString()
        {
            return string.Format("({0}, {1})", Q, R);
        }

        public static HexCoord operator +(HexCoord left, HexCoord right)
        {
            return new HexCoord(left.Q + right.Q, left.R + right.R);
        }

        public static bool operator ==(HexCoord left, HexCoord right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(HexCoord left, HexCoord right)
        {
            return !left.Equals(right);
        }
    }

    [Serializable]
    public sealed class TileState
    {
        public HexCoord Coord;
        public RegionType Region;
        public TerrainType Terrain = TerrainType.Plains;
        // Distinguishes an intentional plains tile from a legacy save missing Terrain.
        public bool HasExplicitTerrain;
        public bool HasResource;
        public ResourceType Resource;
        public int ProductionNumber;
        // Retained only so save files from the former capital rules can be migrated.
        public bool IsCapital;
        public bool IsInvaderOccupied;
        public int RoadOwnerId = -1;
        public StructureType Structure = StructureType.None;
        public int StructureOwnerId = -1;
        // Missing fields in legacy JSON deserialize to None, so old saves remain playable.
        public CitySpecialization CitySpecialization = CitySpecialization.None;
        public int FortressDelayRemaining;
        public int ProductionDisabledRoundsRemaining;

        public bool HasRoad
        {
            get { return RoadOwnerId >= 0; }
        }

        public bool HasStructure
        {
            get { return Structure != StructureType.None && Structure != StructureType.Road; }
        }

        public TileState()
        {
        }

        public TileState(HexCoord coord, RegionType region)
        {
            Coord = coord;
            Region = region;
            HasResource = false;
            ProductionNumber = 0;
            IsCapital = false;
        }
    }

    [Serializable]
    public sealed class UnitStack
    {
        public int PlayerId = -1;
        public HexCoord Coord;
        public UnitType Type;
        public int Count;

        public bool HasUnits
        {
            get { return Count > 0; }
        }

        public UnitStack()
        {
        }

        public UnitStack(int playerId, HexCoord coord, UnitType type, int count)
        {
            PlayerId = playerId;
            Coord = coord;
            Type = type;
            Count = Math.Max(0, count);
        }
    }

    [Serializable]
    public sealed class InvaderState
    {
        public int InvaderId;
        public InvaderType Type;
        public HexCoord Coord;
        public int CurrentHealth;
        public bool HasDelayedMovement;
        public bool IsDefeated;

        public InvaderState()
        {
        }

        public InvaderState(int invaderId, InvaderType type, HexCoord coord, int currentHealth)
        {
            InvaderId = invaderId;
            Type = type;
            Coord = coord;
            CurrentHealth = Math.Max(0, currentHealth);
            IsDefeated = CurrentHealth == 0;
        }
    }

    [Serializable]
    public sealed class PlayerState
    {
        public int PlayerId = -1;
        public string DisplayName = string.Empty;
        public KingdomTrait Trait;
        public ResourceWallet Resources = new ResourceWallet();
        public int Influence;
        public int Prestige;
        public int DefenseContribution;
        public int CompletedPersonalGoals;
        public int SuccessfulTrades;
        public int TechnologiesResearched;
        // TechnologiesResearched remains the legacy/summary counter. New games additionally
        // record exact choices here so a branched tree can be presented and validated.
        public List<TechnologyId> ResearchedTechnologies = new List<TechnologyId>();
        public int ActionsRemaining;
        public bool IsConnected = true;
        public List<UnitStack> Units = new List<UnitStack>();

        public PlayerState()
        {
        }

        public PlayerState(int playerId, string displayName, KingdomTrait trait)
        {
            PlayerId = playerId;
            DisplayName = displayName ?? string.Empty;
            Trait = trait;
        }

        public int GetUnitCount(UnitType type)
        {
            int total = 0;
            if (Units == null)
            {
                return total;
            }

            for (int i = 0; i < Units.Count; i++)
            {
                UnitStack stack = Units[i];
                if (stack != null && stack.Type == type && stack.Count > 0)
                {
                    total += stack.Count;
                }
            }

            return total;
        }
    }

    [Serializable]
    public sealed class GameState
    {
        public GameConfig Config = new GameConfig();
        public int RoundNumber = 1;
        public GamePhase Phase = GamePhase.Setup;
        public int ActivePlayerId = -1;
        public int ProductionNumber;
        // Zero is reserved for maps migrated from the former fixed capital layout.
        public int MapSeed;
        // Zero means an older save that predates explicit map-generation versioning.
        public int MapGenerationVersion;
        // Zero denotes a save created before terrain and resources were separated.
        public int TerrainGenerationVersion;
        public float ActionTimeRemainingSeconds;
        public int MercenaryRaidOrdinal;
        public int Threat;
        public bool CapitalFallen;
        public bool CommanderDefeated;
        public List<PlayerState> Players = new List<PlayerState>();
        public List<TileState> Tiles = new List<TileState>();
        public List<InvaderState> Invaders = new List<InvaderState>();

        public TileState FindTile(HexCoord coord)
        {
            if (Tiles == null)
            {
                return null;
            }

            for (int i = 0; i < Tiles.Count; i++)
            {
                TileState tile = Tiles[i];
                if (tile != null && tile.Coord == coord)
                {
                    return tile;
                }
            }

            return null;
        }

        public PlayerState FindPlayer(int playerId)
        {
            if (Players == null)
            {
                return null;
            }

            for (int i = 0; i < Players.Count; i++)
            {
                PlayerState player = Players[i];
                if (player != null && player.PlayerId == playerId)
                {
                    return player;
                }
            }

            return null;
        }
    }

    [Serializable]
    public sealed class UnitStats
    {
        public int Attack;
        public int Defense;
        public int Movement;
        public int Range;
        public int FoodUpkeep;

        public UnitStats()
        {
        }

        public UnitStats(int attack, int defense, int movement, int range, int foodUpkeep)
        {
            Attack = attack;
            Defense = defense;
            Movement = movement;
            Range = range;
            FoodUpkeep = foodUpkeep;
        }

        public UnitStats Copy()
        {
            return new UnitStats(Attack, Defense, Movement, Range, FoodUpkeep);
        }
    }

    [Serializable]
    public sealed class InvaderStats
    {
        public int Attack;
        public int Defense;
        public int MaxHealth;
        public int Movement;
        public int ThreatOnSpawn;
        public int ThreatReductionOnDefeat;

        public InvaderStats()
        {
        }

        public InvaderStats(int attack, int defense, int maxHealth, int movement,
            int threatOnSpawn, int threatReductionOnDefeat)
        {
            Attack = attack;
            Defense = defense;
            MaxHealth = maxHealth;
            Movement = movement;
            ThreatOnSpawn = threatOnSpawn;
            ThreatReductionOnDefeat = threatReductionOnDefeat;
        }

        public InvaderStats Copy()
        {
            return new InvaderStats(Attack, Defense, MaxHealth, Movement,
                ThreatOnSpawn, ThreatReductionOnDefeat);
        }
    }

    [Serializable]
    public sealed class GameConfig
    {
        public int MapRadius = 4;
        // Serialized for compatibility with older saves. Runtime games are unlimited;
        // zero is the canonical value and positive legacy values are ignored on load.
        public int RoundLimit = 0;
        // Serialized so saved games and automation can describe the rule, but runtime
        // normalization always restores the fixed prestige victory target.
        public int PrestigeVictoryTarget = 20;
        public int ActionsPerRound = 2;
        public float ActionPhaseTimeLimitSeconds = 60f;
        public int MinimumPlayers = 3;
        public int MaximumPlayers = 4;
        public int TradeSeconds = 45;
        public int MaximumThreat = 100;
        public int ReinforcedThreat = 25;
        public int ProductionShortageThreat = 50;
        public int EmpoweredCommanderThreat = 75;
        public int ProductionRollMinimum = 2;
        public int ProductionRollMaximum = 12;
        public int SettlementProduction = 1;
        public int CityProduction = 2;
        public int ShortageProductionPenalty = 1;
        public int NeutralMarketRatio = 4;
        public int MarketBuildingRatio = 3;
        public int SpecializedMarketRatio = 2;

        public ResourceWallet RoadCost = new ResourceWallet(2, 0, 1, 0, 0);
        public ResourceWallet SettlementCost = new ResourceWallet(2, 1, 1, 0, 0);
        public ResourceWallet CityCost = new ResourceWallet(0, 0, 3, 0, 2);
        public ResourceWallet FortressCost = new ResourceWallet(1, 0, 3, 2, 0);
        public ResourceWallet MilitiaCost = new ResourceWallet(0, 2, 0, 1, 0);
        public ResourceWallet ArcherCost = new ResourceWallet(1, 2, 0, 1, 0);
        public ResourceWallet KnightCost = new ResourceWallet(0, 2, 0, 3, 1);
        public ResourceWallet TechnologyCost = new ResourceWallet(0, 0, 0, 0, 3);
        public int MercenaryIronCost = 3;
        public int MercenaryProductionBlockadeCount = 2;
        public int MercenaryMaximumRange = 3;
        public int MercenaryGarrisonDefenseThreshold = 4;

        // Movement uses small integer points: ordinary outer ground costs two, difficult
        // inner ground costs more, and a continuous friendly road costs one.
        public int MovementPointScale = 4;
        public int OuterTerrainMovementCost = 2;
        public int DevelopedTerrainMovementCost = 2;
        public int CentralTerrainMovementCost = 4;
        public int FriendlyRoadMovementCost = 1;
        public int ArcherMinimumKingdomAttackRange = 2;

        public int PlainsTerrainMovementCost = 2;
        public int ForestTerrainMovementCost = 3;
        public int HillsTerrainMovementCost = 4;
        public int MarshTerrainMovementCost = 4;
        public int CoastTerrainMovementCost = 2;
        public int PlainsTerrainDefenseBonus = 0;
        public int ForestTerrainDefenseBonus = 1;
        public int HillsTerrainDefenseBonus = 2;
        public int MarshTerrainDefenseBonus = 1;
        public int CoastTerrainDefenseBonus = 0;

        public int BarracksRecruitmentIronDiscount = 1;
        public int AcademyResearchKnowledgeDiscount = 1;

        public UnitStats MilitiaStats = new UnitStats(2, 2, 1, 0, 0);
        public UnitStats ArcherStats = new UnitStats(3, 1, 1, 2, 0);
        public UnitStats KnightStats = new UnitStats(5, 3, 2, 0, 0);
        public InvaderStats ScoutStats = new InvaderStats(2, 1, 2, 2, 2, 2);
        public InvaderStats InfantryStats = new InvaderStats(3, 3, 4, 1, 4, 4);
        public InvaderStats SiegeStats = new InvaderStats(5, 2, 5, 1, 6, 6);
        public InvaderStats CommanderStats = new InvaderStats(6, 5, 8, 1, 12, 12);

        public int SettlementPrestige = 1;
        public int CityUpgradePrestige = 2;
        public int FortressPrestige = 1;
        public int TechnologyPrestige = 1;
        public int MajorRoadPrestige = 1;
        public int InvaderDefeatPrestige = 1;
        public int CommanderDefeatPrestige = 3;
        public int PersonalGoalPrestige = 2;
        public int MinimumCombatParticipationPrestige = 1;
        public int FortressDefenseBonus = 4;
        public int DevelopedTerrainDefenseBonus = 1;
        public int CentralTerrainDefenseBonus = 2;
        public int CommanderAuraAttackBonus = 1;
        public int CommanderAuraDefenseBonus = 1;
        public int EmpoweredCommanderAttackBonus = 2;
        public int EmpoweredCommanderDefenseBonus = 2;
        public int MiningProductionBonus = 1;
        public int AgricultureProductionBonus = 1;
        public int AgricultureUpkeepDiscountPercent = 25;
        public int MilitaryIronDiscount = 1;
        public int ScholarshipKnowledgeDiscount = 1;
        public int FortressTraitDefenseBonus = 2;
        public int CommerceTradeInfluence = 1;
        public int DefenseParticipationInfluence = 1;

        public GameConfig Copy()
        {
            GameConfig copy = (GameConfig)MemberwiseClone();
            copy.RoadCost = RoadCost == null ? new ResourceWallet() : RoadCost.Copy();
            copy.SettlementCost = SettlementCost == null ? new ResourceWallet() : SettlementCost.Copy();
            copy.CityCost = CityCost == null ? new ResourceWallet() : CityCost.Copy();
            copy.FortressCost = FortressCost == null ? new ResourceWallet() : FortressCost.Copy();
            copy.MilitiaCost = MilitiaCost == null ? new ResourceWallet() : MilitiaCost.Copy();
            copy.ArcherCost = ArcherCost == null ? new ResourceWallet() : ArcherCost.Copy();
            copy.KnightCost = KnightCost == null ? new ResourceWallet() : KnightCost.Copy();
            copy.TechnologyCost = TechnologyCost == null ? new ResourceWallet() : TechnologyCost.Copy();
            copy.MilitiaStats = MilitiaStats == null ? new UnitStats() : MilitiaStats.Copy();
            copy.ArcherStats = ArcherStats == null ? new UnitStats() : ArcherStats.Copy();
            copy.KnightStats = KnightStats == null ? new UnitStats() : KnightStats.Copy();
            copy.ScoutStats = ScoutStats == null ? new InvaderStats() : ScoutStats.Copy();
            copy.InfantryStats = InfantryStats == null ? new InvaderStats() : InfantryStats.Copy();
            copy.SiegeStats = SiegeStats == null ? new InvaderStats() : SiegeStats.Copy();
            copy.CommanderStats = CommanderStats == null ? new InvaderStats() : CommanderStats.Copy();
            return copy;
        }
    }

    [Serializable]
    public sealed class ProductionGrant
    {
        public int PlayerId;
        public HexCoord SourceTile;
        public ResourceType Resource;
        public int Amount;
    }

    [Serializable]
    public sealed class ProductionResult
    {
        public int ProductionNumber;
        public List<ProductionGrant> Grants = new List<ProductionGrant>();
        public ResourceWallet TotalProduced = new ResourceWallet();
    }

    [Serializable]
    public sealed class MercenaryRaidResult
    {
        public bool Success;
        public string FailureReason = string.Empty;
        public int AttackerPlayerId = -1;
        public int VictimPlayerId = -1;
        public HexCoord TargetTile;
        public int IronSpent;
        public int ProductionDisabledRoundsRemaining;
        public bool ResourceStolen;
        public ResourceType StolenResource;
        public int AmountStolen;
        public int RaidOrdinal;
        public int RaidDistance = -1;
        public int GarrisonDefensePower;
        public bool BlockedByFortress;
        public bool BlockedByGarrison;
    }

    /// <summary>
    /// Counts committed from the selected source tile. A null selection passed to the rules
    /// preserves the legacy behavior and commits every eligible unit.
    /// </summary>
    [Serializable]
    public sealed class KingdomAttackSelection
    {
        public int MilitiaCount;
        public int ArcherCount;
        public int KnightCount;

        public int TotalCount
        {
            get
            {
                long total = (long)Math.Max(0, MilitiaCount) + Math.Max(0, ArcherCount) +
                             Math.Max(0, KnightCount);
                return total >= int.MaxValue ? int.MaxValue : (int)total;
            }
        }

        public int Get(UnitType type)
        {
            switch (type)
            {
                case UnitType.Militia: return MilitiaCount;
                case UnitType.Archer: return ArcherCount;
                case UnitType.Knight: return KnightCount;
                default: throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public void Set(UnitType type, int count)
        {
            count = Math.Max(0, count);
            switch (type)
            {
                case UnitType.Militia: MilitiaCount = count; break;
                case UnitType.Archer: ArcherCount = count; break;
                case UnitType.Knight: KnightCount = count; break;
                default: throw new ArgumentOutOfRangeException("type", type, null);
            }
        }

        public KingdomAttackSelection Copy()
        {
            return new KingdomAttackSelection
            {
                MilitiaCount = MilitiaCount,
                ArcherCount = ArcherCount,
                KnightCount = KnightCount,
            };
        }
    }

    [Serializable]
    public sealed class KingdomAttackCommitment
    {
        public UnitType UnitType;
        public int Count;
        public bool IsRangedSupport;
        public bool CanAdvanceOnVictory;
    }

    [Serializable]
    public sealed class KingdomAttackCasualty
    {
        public int PlayerId = -1;
        public UnitType UnitType;
        public int Count;
        public HexCoord Coord;
    }

    [Serializable]
    public sealed class KingdomAttackResult
    {
        public bool Success;
        public string FailureReason = string.Empty;
        public int AttackerPlayerId = -1;
        public int DefendingTerritoryOwnerId = -1;
        public List<int> DefenderPlayerIds = new List<int>();
        public HexCoord SourceTile;
        public HexCoord TargetTile;
        public int AttackPower;
        public int DefensePower;
        public int DefenderAttackPower;
        public int StructureDefenseBonus;
        public int TerrainDefenseBonus;
        public int RangedAttackPower;
        public bool AttackersWon;
        public bool AttackersAdvanced;
        public bool TerritoryCaptured;
        public int SurvivingAttackerCount;
        public int SurvivingDefenderCount;
        public int PrestigeTransferred;
        public int AttackerPrestigeAfter;
        public int DefenderPrestigeAfter;
        public List<KingdomAttackCommitment> AttackerCommitments =
            new List<KingdomAttackCommitment>();
        public List<KingdomAttackCasualty> AttackerCasualties =
            new List<KingdomAttackCasualty>();
        public List<KingdomAttackCasualty> DefenderCasualties =
            new List<KingdomAttackCasualty>();
    }

    [Serializable]
    public sealed class UnitLoss
    {
        public int PlayerId;
        public UnitType Type;
        public int Count;
    }

    [Serializable]
    public sealed class InvaderOutcome
    {
        public int InvaderId;
        public int DamageTaken;
        public int RemainingHealth;
        public bool Defeated;
    }

    [Serializable]
    public sealed class CombatContribution
    {
        public int PlayerId;
        public int AttackContribution;
        public int DefenseContribution;
        public int UnitsCommitted;
        public int UnitsLost;
        public int PrestigeAwarded;
    }

    [Serializable]
    public sealed class CombatResult
    {
        public HexCoord Location;
        public bool DefendersWon;
        public int DefenderAttack;
        public int DefenderDefense;
        public int InvaderAttack;
        public int InvaderDefense;
        public int FortressBonus;
        public int TerrainBonus;
        public int ThreatReduction;
        public int RemainingInvaderHealth;
        public List<int> DefeatedInvaderIds = new List<int>();
        public List<InvaderOutcome> InvaderOutcomes = new List<InvaderOutcome>();
        public List<UnitLoss> UnitLosses = new List<UnitLoss>();
        public List<CombatContribution> Contributions = new List<CombatContribution>();
    }

    [Serializable]
    public sealed class PlayerRanking
    {
        public int Rank;
        public int PlayerId;
        public string DisplayName = string.Empty;
        public int Prestige;
        public int BoardPrestige;
        public int DefenseContribution;
        public int CityCount;
        public int CompletedPersonalGoals;
        public int RemainingResourceCount;
        public bool IsTied;
    }

    [Serializable]
    public sealed class VictoryResult
    {
        public VictoryStatus Status;
        public bool IsGameOver;
        public string Reason = string.Empty;
        public List<int> WinnerPlayerIds = new List<int>();
        public List<PlayerRanking> Rankings = new List<PlayerRanking>();
    }

    [Serializable]
    public sealed class TechnologyDefinition
    {
        public TechnologyId Id;
        public TechnologyBranch Branch;
        public int Tier;
        public bool HasPrerequisite;
        public TechnologyId Prerequisite;
        public string DisplayName = string.Empty;
        public string Description = string.Empty;

        public TechnologyDefinition Copy()
        {
            return (TechnologyDefinition)MemberwiseClone();
        }
    }
}
