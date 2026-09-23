using UnityEngine;

namespace ContinentGuardian
{
    public enum PrototypeCommand
    {
        BuildRoad,
        BuildSettlement,
        UpgradeCity,
        BuildFortress,
        RecruitMilitia,
        RecruitArcher,
        RecruitKnight,
        MoveUnits,
        ResearchTechnology,
        HireMercenaries,
        AttackKingdom,
    }

    public struct TileVisualData
    {
        public int TileId;
        public int CoordQ;
        public int CoordR;
        public string CoordinateLabel;
        public RegionType RegionType;
        public string RegionName;
        public bool IsCapital;
        public Vector2 WorldPosition;
        public Color BaseColor;
        public string Label;
        public int StructureLevel;
        public int UnitCount;
        public int TerritoryOwnerId;
        public int UnitOwnerId;
        public Color UnitOwnerColor;
        public bool HasUnitOwner;
        public int MilitiaCount;
        public int ArcherCount;
        public int KnightCount;
        public int UnitAttackPower;
        public int UnitDefensePower;
        public int TotalDefensePower;
        public int StructureDefensePower;
        public int TerrainDefensePower;
        public int MilitiaAttackPower;
        public int MilitiaDefensePower;
        public int ArcherAttackPower;
        public int ArcherDefensePower;
        public int KnightAttackPower;
        public int KnightDefensePower;
        public ResourceType ResourceType;
        public string ResourceName;
        public bool HasResource;
        public int CurrentProductionAmount;
        public int ProductionOwnerId;
        public int ProductionBlocksRemaining;
        public bool IsProductionBlocked;
        public string ProductionLabel;
        public string TerritoryOwnerName;
        public int RoadOwnerId;
        public string RoadOwnerName;
        public bool HasRoad;
        public StructureType StructureType;
        public int StructureOwnerId;
        public string StructureOwnerName;
        public string StructureName;
        public string UnitOwnerName;
        public Color OwnerColor;
        public bool HasOwner;
        public bool IsSelected;
        public bool IsPathHint;
        public bool IsSetupCandidate;
        public bool CanMoveFrom;
        public bool IsMoveDestination;
        public bool CanAttackFrom;
        public bool IsAttackTarget;
        public bool IsMercenaryTarget;
    }
}
