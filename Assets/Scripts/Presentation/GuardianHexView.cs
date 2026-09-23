using System;
using UnityEngine;

namespace ContinentGuardian
{
    public enum GuardianHexOrientation
    {
        PointyTop,
        FlatTop,
    }

    /// <summary>
    /// Self-contained world-space hex presentation. It creates its own mesh, outline,
    /// collider, Korean-capable label, and compact structure/unit/blockade badges at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PolygonCollider2D))]
    public sealed class GuardianHexView : MonoBehaviour
    {
        private const string GeneratedPrefix = "__GuardianHex_";
        private const int CornerCount = 6;
        private const int RoadDirectionCount = 6;
        private const int UnitMarkerTypeCount = 3;
        private const int MilitiaMarkerIndex = 0;
        private const int ArcherMarkerIndex = 1;
        private const int KnightMarkerIndex = 2;
        private const int BadgeCircleSegments = 20;
        private const float BadgeTextCharacterSize = 0.064f;
        private const float BlockadeHorizontalOffset = 0.46f;
        private const float UpperBadgeVerticalOffset = 0.46f;
        private const float SmallBadgeBackgroundWidth = 0.38f;
        private const float SmallBadgeBackgroundHeight = 0.23f;
        private const float ArmyBadgeBackgroundMinWidth = 0.68f;
        private const float ArmyBadgeBackgroundMaxWidth = 0.94f;
        private const float ArmyBadgeBackgroundHeight = 0.24f;
        // Occupying armies are primary board information. Give the chess piece a large,
        // owner-coloured roundel so it reads before the terrain art at a full-board zoom.
        private const float UnitPieceHeight = 0.82f;
        private const float UnitPieceVerticalOffset = -0.08f;
        private const float UnitHaloWidth = 0.92f;
        private const float UnitHaloHeight = 0.92f;
        private const int OwnedOutlineSortingOffset = 20;
        private const int HoveredOutlineSortingOffset = 40;
        private const int PathHintSortingOffset = 60;
        private const int SelectedOutlineSortingOffset = 80;

        [SerializeField, Min(0.08f)] private float hexSize = 1f;
        [SerializeField] private GuardianHexOrientation orientation = GuardianHexOrientation.PointyTop;
        [SerializeField] private string sortingLayerName = "Default";
        [SerializeField] private int sortingOrder;
        [SerializeField] private bool interactable = true;
        [SerializeField] private bool useLegacyPointerMessages = true;

        private static Material sharedShapeMaterial;
        private static Mesh sharedBadgeMesh;
        private static Mesh settlementIconMesh;
        private static Mesh cityIconMesh;
        private static Mesh fortressIconMesh;

        private static readonly Vector2[] RoadDirections =
        {
            new Vector2(1f, 0f),
            new Vector2(0.5f, -0.8660254f),
            new Vector2(-0.5f, -0.8660254f),
            new Vector2(-1f, 0f),
            new Vector2(-0.5f, 0.8660254f),
            new Vector2(0.5f, 0.8660254f),
        };

        private static readonly string[] UnitMarkerNames =
        {
            "Militia",
            "Archer",
            "Knight",
        };

        private readonly Vector2[] hexPoints = new Vector2[CornerCount];
        private readonly Vector3[] linePoints = new Vector3[CornerCount];
        // MaterialPropertyBlock must be created from a Unity lifecycle callback (or later),
        // not from a MonoBehaviour field initializer. AddComponent invokes Awake before the
        // caller can run Initialize, so keep this lazy and make the empty/default state valid.
        private MaterialPropertyBlock propertyBlock;

        private int hexId = -1;
        private string label = string.Empty;
        private Color baseColor = GuardianTheme.RegionPlains;
        private Color ownerColor = GuardianTheme.Teal;
        private Color unitOwnerColor = GuardianTheme.Teal;
        private Color pathHintColor = GuardianTheme.TealBright;
        private Texture2D terrainTexture;
        private int terrainVariant;
        private Sprite unitSprite;
        private readonly Sprite[] unitCompositionSprites = new Sprite[UnitMarkerTypeCount];
        private bool useUnitCompositionSprites;
        private bool hasOwner;
        private bool hasUnitOwner;
        private bool selected;
        private bool pathHint;
        private bool hovered;
        private bool worldTextVisible = true;
        private bool hasRoad;
        private int roadConnectionMask;
        private StructureType structureType = StructureType.None;
        private int structureLevel;
        private int unitCount;
        private int productionBlocksRemaining;
        private int unitOwnerId = -1;
        private int militiaCount;
        private int archerCount;
        private int knightCount;
        private bool hasArmyComposition;
        private string structureBadgeLabel = string.Empty;
        private string structurePrefix = "건";
        private string unitPrefix = "병";
        private string blockadePrefix = "봉";
        private Action<int> clickCallback;
        private Func<bool> hoverGuard;

        private Mesh hexMesh;
        private PolygonCollider2D polygonCollider;
        private MeshRenderer shadowRenderer;
        private MeshRenderer fillRenderer;
        private MeshRenderer labelBackgroundRenderer;
        private MeshRenderer unitHaloRenderer;
        private SpriteRenderer unitSpriteRenderer;
        private readonly MeshRenderer[] unitCompositionHaloRenderers =
            new MeshRenderer[UnitMarkerTypeCount];
        private readonly SpriteRenderer[] unitCompositionSpriteRenderers =
            new SpriteRenderer[UnitMarkerTypeCount];
        private MeshRenderer structureBackplateRenderer;
        private MeshRenderer structureIconRenderer;
        private SpriteRenderer sceneBuildingRenderer;
        private MeshFilter structureIconFilter;
        private readonly LineRenderer[] roadBackRenderers = new LineRenderer[RoadDirectionCount];
        private readonly LineRenderer[] roadFrontRenderers = new LineRenderer[RoadDirectionCount];
        private LineRenderer blockadeSlashA;
        private LineRenderer blockadeSlashB;
        private LineRenderer pathRenderer;
        private LineRenderer ownerRingRenderer;
        private LineRenderer outlineRenderer;
        private TextMesh labelText;
        private MeshRenderer labelRenderer;
        private BadgeVisual structureBadge;
        private BadgeVisual productionBadge;
        private BadgeVisual unitBadge;
        private readonly BadgeVisual[] unitCompositionBadges = new BadgeVisual[UnitMarkerTypeCount];
        private BadgeVisual blockadeBadge;

        public event Action<int> Clicked;

        public int Id => hexId;
        public float Size => hexSize;
        public GuardianHexOrientation Orientation => orientation;
        public bool IsSelected => selected;
        public bool IsPathHint => pathHint;
        public bool IsHovered => hovered;
        public bool IsInteractable => interactable;
        public bool WorldTextVisible => worldTextVisible;
        public bool HasTerrainTexture => terrainTexture != null;
        public bool HasUnitSprite => unitCount > 0 &&
                                     (ShouldShowUnitComposition() || unitSprite != null);

        /// <summary>Initializes a pointy-top hex, matching the most common board layout.</summary>
        public void Initialize(
            int id,
            Vector2 position,
            float size,
            Color color,
            string displayLabel,
            Action<int> onClick)
        {
            Initialize(id, position, size, color, displayLabel, onClick, GuardianHexOrientation.PointyTop);
        }

        /// <summary>Initializes a hex with an explicit pointy-top or flat-top orientation.</summary>
        public void Initialize(
            int id,
            Vector2 position,
            float size,
            Color color,
            string displayLabel,
            Action<int> onClick,
            GuardianHexOrientation hexOrientation)
        {
            hexId = id;
            // Reuse the authored tile painting while varying its crop direction. This keeps
            // the established art direction but prevents a 61-tile board from reading as one
            // texture stamped repeatedly.
            terrainVariant = PositiveModulo(id * 37 + 11, 6);
            hexSize = Mathf.Max(0.08f, size);
            baseColor = color;
            label = displayLabel ?? string.Empty;
            clickCallback = onClick;
            orientation = hexOrientation;
            transform.position = new Vector3(position.x, position.y, transform.position.z);

            EnsureVisuals();
            RebuildGeometry();
            RefreshLabels();
            RefreshStyle();
        }

        /// <summary>
        /// Backward-compatible state update. Production blockade is independent of the
        /// structure/unit counters, so legacy callers preserve its current value.
        /// </summary>
        public void SetState(int newStructureLevel, int newUnitCount)
        {
            hasArmyComposition = false;
            ApplyState(newStructureLevel, newUnitCount, productionBlocksRemaining);
        }

        /// <summary>Updates badge values while preserving the current ownership state.</summary>
        public void SetState(int newStructureLevel, int newUnitCount, int newProductionBlocksRemaining)
        {
            hasArmyComposition = false;
            ApplyState(newStructureLevel, newUnitCount, newProductionBlocksRemaining);
        }

        /// <summary>
        /// Backward-compatible ownership update that preserves the current production blockade.
        /// </summary>
        public void SetState(
            int newStructureLevel,
            int newUnitCount,
            Color newOwnerColor,
            bool isOwned = true)
        {
            ownerColor = newOwnerColor;
            hasOwner = isOwned;
            unitOwnerColor = newOwnerColor;
            hasUnitOwner = isOwned && newUnitCount > 0;
            hasArmyComposition = false;
            ApplyState(newStructureLevel, newUnitCount, productionBlocksRemaining);
        }

        /// <summary>Updates badge values and the optional owner tint in one call.</summary>
        public void SetState(
            int newStructureLevel,
            int newUnitCount,
            int newProductionBlocksRemaining,
            Color newOwnerColor,
            bool isOwned = true)
        {
            ownerColor = newOwnerColor;
            hasOwner = isOwned;
            unitOwnerColor = newOwnerColor;
            hasUnitOwner = isOwned && newUnitCount > 0;
            hasArmyComposition = false;
            ApplyState(newStructureLevel, newUnitCount, newProductionBlocksRemaining);
        }

        /// <summary>
        /// Updates territory and unit ownership independently. This keeps a force on neutral
        /// ground identifiable without tinting the tile as owned territory.
        /// </summary>
        public void SetState(
            int newStructureLevel,
            int newUnitCount,
            int newProductionBlocksRemaining,
            Color newOwnerColor,
            bool isOwned,
            Color newUnitOwnerColor,
            bool hasNewUnitOwner)
        {
            ownerColor = newOwnerColor;
            hasOwner = isOwned;
            unitOwnerColor = newUnitOwnerColor;
            hasUnitOwner = hasNewUnitOwner && newUnitCount > 0;
            hasArmyComposition = false;
            ApplyState(newStructureLevel, newUnitCount, newProductionBlocksRemaining);
        }

        /// <summary>
        /// Updates territory ownership and the full army composition in one call. The explicit
        /// owner id keeps army identity visible even while selection/path outlines replace the
        /// territory outline color.
        /// </summary>
        public void SetState(
            int newStructureLevel,
            int newUnitCount,
            int newProductionBlocksRemaining,
            Color newOwnerColor,
            bool isOwned,
            Color newUnitOwnerColor,
            bool hasNewUnitOwner,
            int newUnitOwnerId,
            int newMilitiaCount,
            int newArcherCount,
            int newKnightCount)
        {
            ownerColor = newOwnerColor;
            hasOwner = isOwned;
            unitOwnerColor = newUnitOwnerColor;
            hasUnitOwner = hasNewUnitOwner && newUnitCount > 0;
            unitOwnerId = hasUnitOwner ? newUnitOwnerId : -1;
            militiaCount = Mathf.Max(0, newMilitiaCount);
            archerCount = Mathf.Max(0, newArcherCount);
            knightCount = Mathf.Max(0, newKnightCount);
            hasArmyComposition = hasUnitOwner &&
                                  militiaCount + archerCount + knightCount == Mathf.Max(0, newUnitCount);
            ApplyState(newStructureLevel, newUnitCount, newProductionBlocksRemaining);
        }

        /// <summary>Uses a semantic map abbreviation such as 길/정/도/요 for the facility badge.</summary>
        public void SetStructureBadgeLabel(string value)
        {
            string normalized = value ?? string.Empty;
            if (string.Equals(structureBadgeLabel, normalized, StringComparison.Ordinal))
            {
                return;
            }

            structureBadgeLabel = normalized;
            EnsureVisuals();
            RefreshLabels();
        }

        /// <summary>
        /// Civ-style maps keep prose in the inspection panel rather than painting it over
        /// terrain. This switch preserves the legacy text presentation for other callers.
        /// </summary>
        public void SetWorldTextVisible(bool visible)
        {
            if (worldTextVisible == visible)
            {
                return;
            }

            worldTextVisible = visible;
            EnsureVisuals();
            RefreshLabels();
            RefreshStyle();
        }

        /// <summary>
        /// Sets icon-only road/building presentation. The six low bits connect the tile centre
        /// to its axial neighbours in E, SE, SW, W, NW, NE order.
        /// </summary>
        public void SetInfrastructure(
            bool roadVisible,
            StructureType newStructureType,
            int newRoadConnectionMask)
        {
            int normalizedMask = newRoadConnectionMask & 0x3F;
            if (hasRoad == roadVisible && structureType == newStructureType &&
                roadConnectionMask == normalizedMask)
            {
                return;
            }

            hasRoad = roadVisible;
            structureType = newStructureType;
            roadConnectionMask = normalizedMask;
            EnsureVisuals();
            UpdateStructureIconMesh();
            LayoutBadgesAndLabel();
            RefreshLabels();
            RefreshStyle();
        }

        /// <summary>Matches world-space hover feedback to the UI's board input mask.</summary>
        public void SetHoverGuard(Func<bool> guard)
        {
            hoverGuard = guard;
            if (hovered && !CanHoverAtPointer())
            {
                SetHovered(false);
            }
        }

        /// <summary>
        /// Disables Unity's legacy SendMouseEvents callbacks when a parent UI dispatches
        /// pointer input explicitly through the new Input System.
        /// </summary>
        public void SetLegacyPointerMessagesEnabled(bool enabled)
        {
            if (useLegacyPointerMessages == enabled)
            {
                return;
            }

            useLegacyPointerMessages = enabled;
            if (!useLegacyPointerMessages && hovered)
            {
                SetHovered(false);
            }
        }

        public void SetSelected(bool isSelected)
        {
            if (selected == isSelected)
            {
                return;
            }

            selected = isSelected;
            EnsureVisuals();
            RefreshStyle();
        }

        public void SetPathHint(bool enabled)
        {
            SetPathHint(enabled, GuardianTheme.TealBright);
        }

        public void SetPathHint(bool enabled, Color highlightColor)
        {
            pathHint = enabled;
            pathHintColor = highlightColor;
            EnsureVisuals();
            RefreshStyle();
        }

        /// <summary>Allows controller-driven hover styling in addition to OnMouse events.</summary>
        public void SetHovered(bool isHovered)
        {
            if (hovered == isHovered)
            {
                return;
            }

            hovered = isHovered;
            EnsureVisuals();
            RefreshStyle();
        }

        public void SetOwner(Color color, bool isOwned = true)
        {
            ownerColor = color;
            hasOwner = isOwned;
            EnsureVisuals();
            RefreshStyle();
        }

        public void ClearOwner()
        {
            hasOwner = false;
            EnsureVisuals();
            RefreshStyle();
        }

        public void SetBaseColor(Color color)
        {
            baseColor = color;
            EnsureVisuals();
            RefreshStyle();
        }

        /// <summary>
        /// Applies terrain artwork inside the existing mathematically regular hex mesh.
        /// Passing null keeps the original procedural color fallback.
        /// </summary>
        public void SetTerrainTexture(Texture2D texture)
        {
            if (terrainTexture == texture)
            {
                return;
            }

            terrainTexture = texture;
            EnsureVisuals();
            RefreshStyle();
        }

        public void SetTerrainVariant(int variant)
        {
            int safeVariant = PositiveModulo(variant, 6);
            if (terrainVariant == safeVariant) return;
            terrainVariant = safeVariant;
            RebuildGeometry();
            RefreshStyle();
        }

        /// <summary>
        /// Sets legacy representative chess-piece art for callers that do not provide a full
        /// composition. New board presentation should use SetUnitCompositionSprites instead.
        /// </summary>
        public void SetUnitSprite(Sprite sprite)
        {
            bool changed = useUnitCompositionSprites || unitSprite != sprite;
            useUnitCompositionSprites = false;
            if (!changed)
            {
                return;
            }

            unitSprite = sprite;
            EnsureVisuals();
            if (unitSpriteRenderer != null)
            {
                unitSpriteRenderer.sprite = unitSprite;
            }
            RefreshLabels();
            RefreshStyle();
        }

        /// <summary>
        /// Supplies stable militia, archer, and knight artwork so every occupied unit type can
        /// be shown separately on the same tile. Counts continue to come from SetState.
        /// </summary>
        public void SetUnitCompositionSprites(Sprite militia, Sprite archer, Sprite knight)
        {
            bool changed = !useUnitCompositionSprites ||
                           unitCompositionSprites[MilitiaMarkerIndex] != militia ||
                           unitCompositionSprites[ArcherMarkerIndex] != archer ||
                           unitCompositionSprites[KnightMarkerIndex] != knight;
            useUnitCompositionSprites = true;
            unitCompositionSprites[MilitiaMarkerIndex] = militia;
            unitCompositionSprites[ArcherMarkerIndex] = archer;
            unitCompositionSprites[KnightMarkerIndex] = knight;
            unitSprite = GetRepresentativeCompositionSprite() ?? GetFirstAvailableCompositionSprite();
            if (!changed)
            {
                return;
            }

            EnsureVisuals();
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                if (unitCompositionSpriteRenderers[index] != null)
                {
                    unitCompositionSpriteRenderers[index].sprite = unitCompositionSprites[index];
                }
            }
            RefreshLabels();
            RefreshStyle();
        }

        public void SetLabel(string displayLabel)
        {
            string normalizedLabel = displayLabel ?? string.Empty;
            if (string.Equals(label, normalizedLabel, StringComparison.Ordinal))
            {
                return;
            }

            label = normalizedLabel;
            EnsureVisuals();
            RefreshLabels();
        }

        /// <summary>Overrides the localized one-character prefixes used by the state badges.</summary>
        public void SetBadgePrefixes(string structure, string units, string blockade)
        {
            structurePrefix = structure ?? string.Empty;
            unitPrefix = units ?? string.Empty;
            blockadePrefix = blockade ?? string.Empty;
            EnsureVisuals();
            RefreshLabels();
        }

        public void SetSize(float size)
        {
            float safeSize = Mathf.Max(0.08f, size);
            if (Mathf.Approximately(hexSize, safeSize))
            {
                return;
            }

            hexSize = safeSize;
            EnsureVisuals();
            RebuildGeometry();
            RefreshLabels();
            RefreshStyle();
        }

        public void SetOrientation(GuardianHexOrientation hexOrientation)
        {
            if (orientation == hexOrientation)
            {
                return;
            }

            orientation = hexOrientation;
            EnsureVisuals();
            RebuildGeometry();
            RefreshLabels();
            RefreshStyle();
        }

        public void SetSortingOrder(int order)
        {
            sortingOrder = order;
            EnsureVisuals();
            ApplySorting();
        }

        public void SetSortingLayer(string layerName, int order)
        {
            sortingLayerName = string.IsNullOrEmpty(layerName) ? "Default" : layerName;
            sortingOrder = order;
            EnsureVisuals();
            ApplySorting();
        }

        public void SetInteractable(bool enabled)
        {
            interactable = enabled;
            EnsureVisuals();
            if (polygonCollider != null)
            {
                polygonCollider.enabled = enabled;
            }

            if (!enabled && hovered)
            {
                hovered = false;
                RefreshStyle();
            }
        }

        public void SetClickCallback(Action<int> onClick)
        {
            clickCallback = onClick;
        }

        private void Awake()
        {
            EnsureVisuals();
            RebuildGeometry();
            RefreshLabels();
            RefreshStyle();
        }

        private void OnEnable()
        {
            EnsureVisuals();
            RebuildGeometry();
            RefreshLabels();
            RefreshStyle();
        }

        private void Update()
        {
            if (!pathHint || pathRenderer == null)
            {
                return;
            }

            float pulse = 0.5f + (Mathf.Sin(Time.unscaledTime * 4.2f + hexId * 0.37f) * 0.5f);
            Color pulseColor = pathHintColor;
            pulseColor.a = Mathf.Lerp(0.28f, 0.68f, pulse);
            pathRenderer.startColor = pulseColor;
            pathRenderer.endColor = pulseColor;
            pathRenderer.widthMultiplier = hexSize * Mathf.Lerp(0.075f, 0.105f, pulse);
        }

        private void OnDisable()
        {
            hovered = false;
        }

        private void OnDestroy()
        {
            if (hexMesh == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(hexMesh);
            }
            else
            {
                DestroyImmediate(hexMesh);
            }
        }

        private void OnMouseEnter()
        {
            if (!useLegacyPointerMessages)
            {
                return;
            }

            if (CanHoverAtPointer())
            {
                SetHovered(true);
            }
        }

        private void OnMouseOver()
        {
            if (!useLegacyPointerMessages)
            {
                return;
            }

            bool shouldHover = CanHoverAtPointer();
            if (hovered != shouldHover)
            {
                SetHovered(shouldHover);
            }
        }

        private void OnMouseExit()
        {
            if (!useLegacyPointerMessages)
            {
                return;
            }

            if (hovered)
            {
                SetHovered(false);
            }
        }

        private void OnMouseUpAsButton()
        {
            if (!useLegacyPointerMessages)
            {
                return;
            }

            if (!CanHoverAtPointer())
            {
                return;
            }

            clickCallback?.Invoke(hexId);
            Clicked?.Invoke(hexId);
        }

        private bool CanHoverAtPointer()
        {
            return interactable && (hoverGuard == null || hoverGuard());
        }

        private void ApplyState(
            int newStructureLevel,
            int newUnitCount,
            int newProductionBlocksRemaining)
        {
            structureLevel = Mathf.Max(0, newStructureLevel);
            unitCount = Mathf.Max(0, newUnitCount);
            productionBlocksRemaining = Mathf.Max(0, newProductionBlocksRemaining);
            if (hasArmyComposition && militiaCount + archerCount + knightCount != unitCount)
            {
                hasArmyComposition = false;
            }

            if (useUnitCompositionSprites)
            {
                unitSprite = GetRepresentativeCompositionSprite() ?? GetFirstAvailableCompositionSprite();
            }

            EnsureVisuals();
            RefreshLabels();
            RefreshStyle();
        }

        private void EnsureVisuals()
        {
            polygonCollider = polygonCollider != null ? polygonCollider : GetComponent<PolygonCollider2D>();
            if (polygonCollider == null)
            {
                polygonCollider = gameObject.AddComponent<PolygonCollider2D>();
            }

            if (polygonCollider != null)
            {
                polygonCollider.isTrigger = true;
                polygonCollider.enabled = interactable;
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            if (hexMesh == null)
            {
                hexMesh = new Mesh
                {
                    name = "Guardian Hex Mesh",
                    hideFlags = HideFlags.DontSave,
                };
                hexMesh.MarkDynamic();
            }

            shadowRenderer = EnsureShapeRenderer("Shadow", hexMesh, ref shadowRenderer);
            fillRenderer = EnsureShapeRenderer("Fill", hexMesh, ref fillRenderer);
            labelBackgroundRenderer = EnsureShapeRenderer(
                "Label Background", SharedBadgeMesh, ref labelBackgroundRenderer);
            unitHaloRenderer = EnsureShapeRenderer("Unit Halo", SharedBadgeMesh, ref unitHaloRenderer);
            unitSpriteRenderer = EnsureSpriteRenderer("Unit Piece", unitSpriteRenderer);
            sceneBuildingRenderer = EnsureSpriteRenderer("Scene Building", sceneBuildingRenderer);
            unitSpriteRenderer.sprite = unitSprite;
            if (useUnitCompositionSprites && unitCount > 0)
            {
                for (int index = 0; index < UnitMarkerTypeCount; index++)
                {
                    unitCompositionHaloRenderers[index] = EnsureShapeRenderer(
                        UnitMarkerNames[index] + " Unit Halo",
                        SharedBadgeMesh,
                        ref unitCompositionHaloRenderers[index]);
                    unitCompositionSpriteRenderers[index] = EnsureSpriteRenderer(
                        UnitMarkerNames[index] + " Unit Piece",
                        unitCompositionSpriteRenderers[index]);
                    unitCompositionSpriteRenderers[index].sprite = unitCompositionSprites[index];
                }
            }
            structureBackplateRenderer = EnsureShapeRenderer(
                "Structure Backplate", SharedBadgeMesh, ref structureBackplateRenderer);
            structureIconRenderer = EnsureShapeRenderer(
                "Structure Icon", SettlementIconMesh, ref structureIconRenderer);
            structureIconFilter = structureIconRenderer != null
                ? structureIconRenderer.GetComponent<MeshFilter>()
                : null;
            UpdateStructureIconMesh();
            for (int index = 0; index < RoadDirectionCount; index++)
            {
                roadBackRenderers[index] = EnsureOpenLineRenderer(
                    "Road Back " + index, roadBackRenderers[index], 2);
                roadFrontRenderers[index] = EnsureOpenLineRenderer(
                    "Road Front " + index, roadFrontRenderers[index], 2);
            }
            blockadeSlashA = EnsureOpenLineRenderer("Blockade Slash A", blockadeSlashA, 2);
            blockadeSlashB = EnsureOpenLineRenderer("Blockade Slash B", blockadeSlashB, 2);
            pathRenderer = EnsureLineRenderer("Path Hint", ref pathRenderer);
            ownerRingRenderer = EnsureLineRenderer("Owner Ring", ref ownerRingRenderer);
            outlineRenderer = EnsureLineRenderer("Outline", ref outlineRenderer);

            if (labelText == null)
            {
                labelText = EnsureTextMesh("Label", out labelRenderer);
            }
            else if (labelRenderer == null)
            {
                labelRenderer = labelText.GetComponent<MeshRenderer>();
            }

            structureBadge = EnsureBadge(structureBadge, "Structure Badge");
            productionBadge = EnsureBadge(productionBadge, "Production Badge");
            unitBadge = EnsureBadge(unitBadge, "Unit Badge");
            if (useUnitCompositionSprites && unitCount > 0)
            {
                for (int index = 0; index < UnitMarkerTypeCount; index++)
                {
                    unitCompositionBadges[index] = EnsureBadge(
                        unitCompositionBadges[index],
                        UnitMarkerNames[index] + " Unit Count");
                }
            }
            blockadeBadge = EnsureBadge(blockadeBadge, "Production Blockade Badge");

            ApplySorting();
        }

        private MeshRenderer EnsureShapeRenderer(string childName, Mesh mesh, ref MeshRenderer renderer)
        {
            GameObject child = renderer != null
                ? renderer.gameObject
                : GetOrCreateChild(GeneratedPrefix + childName);
            MeshFilter filter = child.GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = child.AddComponent<MeshFilter>();
            }

            filter.sharedMesh = mesh;
            renderer = child.GetComponent<MeshRenderer>();
            if (renderer == null)
            {
                renderer = child.AddComponent<MeshRenderer>();
            }

            renderer.sharedMaterial = SharedShapeMaterial;
            return renderer;
        }

        private SpriteRenderer EnsureSpriteRenderer(string childName, SpriteRenderer renderer)
        {
            GameObject child = renderer != null
                ? renderer.gameObject
                : GetOrCreateChild(GeneratedPrefix + childName);
            renderer = child.GetComponent<SpriteRenderer>();
            if (renderer == null)
            {
                renderer = child.AddComponent<SpriteRenderer>();
            }

            return renderer;
        }

        private LineRenderer EnsureLineRenderer(string childName, ref LineRenderer line)
        {
            GameObject child = line != null
                ? line.gameObject
                : GetOrCreateChild(GeneratedPrefix + childName);
            line = child.GetComponent<LineRenderer>();
            if (line == null)
            {
                line = child.AddComponent<LineRenderer>();
            }

            line.sharedMaterial = SharedShapeMaterial;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = CornerCount;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            // Extra corner vertices keep the inset hex ring continuous at every 60-degree
            // turn instead of producing visibly clipped mitres on thick selected outlines.
            line.numCornerVertices = 4;
            line.numCapVertices = 0;
            return line;
        }

        private LineRenderer EnsureOpenLineRenderer(
            string childName,
            LineRenderer line,
            int positionCount)
        {
            GameObject child = line != null
                ? line.gameObject
                : GetOrCreateChild(GeneratedPrefix + childName);
            line = child.GetComponent<LineRenderer>();
            if (line == null)
            {
                line = child.AddComponent<LineRenderer>();
            }

            line.sharedMaterial = SharedShapeMaterial;
            line.useWorldSpace = false;
            line.loop = false;
            line.positionCount = positionCount;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCornerVertices = 2;
            line.numCapVertices = 3;
            return line;
        }

        private TextMesh EnsureTextMesh(string childName, out MeshRenderer textRenderer)
        {
            GameObject child = GetOrCreateChild(GeneratedPrefix + childName);
            TextMesh text = child.GetComponent<TextMesh>();
            if (text == null)
            {
                text = child.AddComponent<TextMesh>();
            }

            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.richText = false;
            text.fontSize = 64;
            text.fontStyle = FontStyle.Bold;

            Font koreanFont = GuardianTheme.GetKoreanFont(64);
            if (koreanFont != null)
            {
                text.font = koreanFont;
            }

            textRenderer = child.GetComponent<MeshRenderer>();
            if (textRenderer != null && koreanFont != null && koreanFont.material != null)
            {
                textRenderer.sharedMaterial = koreanFont.material;
            }

            return text;
        }

        private BadgeVisual EnsureBadge(BadgeVisual badge, string childName)
        {
            if (badge != null && badge.IsValid)
            {
                return badge;
            }

            GameObject root = GetOrCreateChild(GeneratedPrefix + childName);
            GameObject background = GetOrCreateChild(GeneratedPrefix + childName + " Background", root.transform);
            MeshFilter filter = background.GetComponent<MeshFilter>();
            if (filter == null)
            {
                filter = background.AddComponent<MeshFilter>();
            }

            filter.sharedMesh = SharedBadgeMesh;
            MeshRenderer backgroundRenderer = background.GetComponent<MeshRenderer>();
            if (backgroundRenderer == null)
            {
                backgroundRenderer = background.AddComponent<MeshRenderer>();
            }

            backgroundRenderer.sharedMaterial = SharedShapeMaterial;

            GameObject textObject = GetOrCreateChild(GeneratedPrefix + childName + " Text", root.transform);
            TextMesh text = textObject.GetComponent<TextMesh>();
            if (text == null)
            {
                text = textObject.AddComponent<TextMesh>();
            }

            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.richText = false;
            text.fontSize = 56;
            text.fontStyle = FontStyle.Bold;
            // The generated Korean font has much larger glyph metrics than the built-in
            // Latin font. Keep badge text deliberately compact so three values remain
            // readable inside a 0.76-unit board hex.
            text.characterSize = BadgeTextCharacterSize;
            text.transform.localPosition = new Vector3(0f, 0.002f, -0.02f);
            text.transform.localRotation = Quaternion.identity;
            text.transform.localScale = Vector3.one;

            Font koreanFont = GuardianTheme.GetKoreanFont(56);
            if (koreanFont != null)
            {
                text.font = koreanFont;
            }

            MeshRenderer textRenderer = textObject.GetComponent<MeshRenderer>();
            if (textRenderer != null && koreanFont != null && koreanFont.material != null)
            {
                textRenderer.sharedMaterial = koreanFont.material;
            }

            root.transform.localRotation = Quaternion.identity;
            return new BadgeVisual(root, backgroundRenderer, text, textRenderer);
        }

        private GameObject GetOrCreateChild(string childName, Transform explicitParent = null)
        {
            Transform parent = explicitParent != null ? explicitParent : transform;
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                existing.gameObject.layer = gameObject.layer;
                return existing.gameObject;
            }

            GameObject child = new GameObject(childName);
            child.layer = gameObject.layer;
            child.transform.SetParent(parent, false);
            return child;
        }

        private void RebuildGeometry()
        {
            EnsureVisuals();
            if (hexMesh == null || polygonCollider == null || outlineRenderer == null || pathRenderer == null)
            {
                return;
            }

            float startingAngle = orientation == GuardianHexOrientation.PointyTop ? 90f : 0f;
            for (int index = 0; index < CornerCount; index++)
            {
                float radians = (startingAngle + index * 60f) * Mathf.Deg2Rad;
                Vector2 point = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * hexSize;
                hexPoints[index] = point;
                linePoints[index] = new Vector3(point.x, point.y, 0f);
            }

            Vector3[] vertices = new Vector3[CornerCount + 1];
            Vector2[] uv = new Vector2[CornerCount + 1];
            Vector3[] normals = new Vector3[CornerCount + 1];
            int[] triangles = new int[CornerCount * 3];
            vertices[0] = Vector3.zero;
            uv[0] = new Vector2(0.5f, 0.5f);
            normals[0] = Vector3.back;

            for (int index = 0; index < CornerCount; index++)
            {
                vertices[index + 1] = linePoints[index];
                Vector2 texturePoint = new Vector2(
                    0.5f + hexPoints[index].x / (hexSize * 2f),
                    0.5f + hexPoints[index].y / (hexSize * 2f));
                uv[index + 1] = TransformTerrainUv(texturePoint, terrainVariant);
                normals[index + 1] = Vector3.back;

                int triangleOffset = index * 3;
                triangles[triangleOffset] = 0;
                triangles[triangleOffset + 1] = ((index + 1) % CornerCount) + 1;
                triangles[triangleOffset + 2] = index + 1;
            }

            hexMesh.Clear();
            hexMesh.vertices = vertices;
            hexMesh.uv = uv;
            hexMesh.normals = normals;
            hexMesh.triangles = triangles;
            hexMesh.RecalculateBounds();

            polygonCollider.pathCount = 1;
            polygonCollider.SetPath(0, hexPoints);
            outlineRenderer.SetPositions(linePoints);
            pathRenderer.SetPositions(linePoints);
            ownerRingRenderer.SetPositions(linePoints);

            shadowRenderer.transform.localPosition = new Vector3(hexSize * 0.055f, -hexSize * 0.075f, 0.02f);
            fillRenderer.transform.localPosition = Vector3.zero;
            outlineRenderer.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            // Keep the complete stroke inside the textured hex. A line centred exactly on
            // the mesh edge loses its outer half against neighbouring tiles and can look as
            // if one or two corners were cut off at full-board zoom.
            outlineRenderer.transform.localScale = Vector3.one * 0.94f;
            pathRenderer.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            pathRenderer.transform.localScale = Vector3.one * 0.91f;
            ownerRingRenderer.transform.localPosition = new Vector3(0f, 0f, -0.008f);
            ownerRingRenderer.transform.localScale = Vector3.one * 0.88f;

            LayoutBadgesAndLabel();
        }

        private void LayoutBadgesAndLabel()
        {
            // A mixed army is always strategic information. Even when a map lens asks for
            // world labels, use the icon layout on occupied tiles so militia, archers and
            // knights never collapse back into one representative pawn.
            if (!worldTextVisible || ShouldShowUnitComposition())
            {
                LayoutIconOnlyVisuals();
                return;
            }

            float lowerY = orientation == GuardianHexOrientation.PointyTop ? -0.50f : -0.45f;
            bool showUnitPiece = unitSprite != null && unitCount > 0;
            bool emphasizeStructure = !showUnitPiece && structureLevel > 0;
            GetSplitLabel(out string primaryLabel, out _);
            if (labelText != null)
            {
                // Empty tiles keep their resource name centered. On an occupied tile the
                // chess marker owns the centre; the terrain art and detail card still identify
                // the resource without putting another text layer under the piece.
                float labelX = 0f;
                float labelY = 0.04f;
                labelText.transform.localPosition = new Vector3(
                    hexSize * labelX, hexSize * labelY, -0.03f);

                float labelLength = Mathf.Max(1f, primaryLabel.Length);
                float fit = Mathf.Min(1f, 7f / labelLength);
                // TextMesh characterSize is multiplied by the dynamic font's glyph scale.
                // A compact value keeps the one-line resource/production label inside a hex.
                float labelScale = 0.058f;
                labelText.characterSize = hexSize * labelScale * fit;

                if (labelBackgroundRenderer != null)
                {
                    float labelWidth = Mathf.Clamp(
                        0.42f + labelLength * 0.105f,
                        0.66f,
                        1.30f);
                    labelBackgroundRenderer.transform.localPosition = new Vector3(
                        hexSize * labelX,
                        hexSize * labelY,
                        -0.022f);
                    labelBackgroundRenderer.transform.localRotation = Quaternion.identity;
                    labelBackgroundRenderer.transform.localScale = new Vector3(
                        hexSize * labelWidth,
                        hexSize * 0.28f,
                        1f);
                }
            }

            if (unitHaloRenderer != null)
            {
                unitHaloRenderer.transform.localPosition = new Vector3(
                    0f,
                    hexSize * UnitPieceVerticalOffset,
                    -0.027f);
                unitHaloRenderer.transform.localRotation = Quaternion.identity;
                unitHaloRenderer.transform.localScale = new Vector3(
                    hexSize * UnitHaloWidth,
                    hexSize * UnitHaloHeight,
                    1f);
            }

            if (unitSpriteRenderer != null)
            {
                unitSpriteRenderer.transform.localPosition = new Vector3(
                    0f,
                    hexSize * UnitPieceVerticalOffset,
                    -0.032f);
                unitSpriteRenderer.transform.localRotation = Quaternion.identity;
                float spriteHeight = unitSprite != null
                    ? Mathf.Max(0.001f, unitSprite.bounds.size.y)
                    : 1f;
                float unitScale = hexSize * UnitPieceHeight / spriteHeight;
                unitSpriteRenderer.transform.localScale = Vector3.one * unitScale;
            }

            // Facility and blockade are short corner markers. The wider army pill owns the
            // lower edge, preventing it from colliding with the central two-line resource label.
            string structureText = structureBadge?.Text != null
                ? structureBadge.Text.text
                : string.Empty;
            float structureWidth = Mathf.Clamp(
                0.28f + Mathf.Max(1, GetLongestLineLength(structureText)) * 0.13f,
                emphasizeStructure ? 0.58f : SmallBadgeBackgroundWidth,
                emphasizeStructure ? 0.82f : 0.66f);
            // Infrastructure without an army becomes the centre marker. When an army is
            // present, keep the same badge at the upper-left so both placements stay visible.
            float structureX = emphasizeStructure
                ? 0f
                : -0.66f + structureWidth * 0.5f;
            float structureY = emphasizeStructure ? -0.02f : UpperBadgeVerticalOffset;
            LayoutBadge(structureBadge,
                new Vector2(structureX, structureY),
                structureWidth,
                emphasizeStructure ? 0.34f : SmallBadgeBackgroundHeight);
            LayoutBadge(productionBadge,
                new Vector2(BlockadeHorizontalOffset, UpperBadgeVerticalOffset),
                SmallBadgeBackgroundWidth,
                SmallBadgeBackgroundHeight);

            string armyText = unitBadge?.Text != null ? unitBadge.Text.text : string.Empty;
            int longestArmyLine = GetLongestLineLength(armyText);
            float armyWidth = Mathf.Clamp(
                0.40f + Mathf.Max(1, longestArmyLine) * 0.105f,
                showUnitPiece ? 0.48f : ArmyBadgeBackgroundMinWidth,
                showUnitPiece ? 0.66f : ArmyBadgeBackgroundMaxWidth);
            LayoutBadge(
                unitBadge,
                new Vector2(0f, lowerY),
                armyWidth,
                ArmyBadgeBackgroundHeight);
            LayoutBadge(blockadeBadge,
                new Vector2(BlockadeHorizontalOffset, UpperBadgeVerticalOffset),
                SmallBadgeBackgroundWidth,
                SmallBadgeBackgroundHeight);
        }

        private void LayoutIconOnlyVisuals()
        {
            bool showComposition = ShouldShowUnitComposition();
            bool showLegacyUnitPiece = !showComposition && unitSprite != null && unitCount > 0;
            bool showUnitPiece = showComposition || showLegacyUnitPiece;
            bool showStructure = IsBuildingStructure(structureType);
            bool splitMarkers = showUnitPiece && showStructure;

            Vector2 unitPosition = splitMarkers
                ? new Vector2(0.22f, -0.20f)
                : new Vector2(0f, -0.06f);
            float unitHeight = splitMarkers ? 0.58f : 0.72f;
            float unitPlateSize = splitMarkers ? 0.61f : 0.74f;
            LayoutUnitMarker(
                unitHaloRenderer,
                unitSpriteRenderer,
                unitSprite,
                unitPosition,
                unitHeight,
                unitPlateSize);

            if (showComposition)
            {
                LayoutUnitComposition(splitMarkers);
            }

            Vector2 structurePosition = splitMarkers
                ? new Vector2(-0.32f, 0.28f)
                : Vector2.zero;
            float structurePlateSize = splitMarkers ? 0.48f : 0.76f;
            float structureIconSize = splitMarkers ? 0.40f : 0.61f;
            if (structureBackplateRenderer != null)
            {
                structureBackplateRenderer.transform.localPosition = new Vector3(
                    hexSize * structurePosition.x,
                    hexSize * structurePosition.y,
                    -0.024f);
                structureBackplateRenderer.transform.localRotation = Quaternion.identity;
                structureBackplateRenderer.transform.localScale = new Vector3(
                    hexSize * structurePlateSize,
                    hexSize * structurePlateSize,
                    1f);
            }
            if (structureIconRenderer != null)
            {
                structureIconRenderer.transform.localPosition = new Vector3(
                    hexSize * structurePosition.x,
                    hexSize * structurePosition.y,
                    -0.030f);
                structureIconRenderer.transform.localRotation = Quaternion.identity;
                structureIconRenderer.transform.localScale = Vector3.one *
                    (hexSize * structureIconSize);
            }

            // Legacy callers retain the compact total chip. Composition-aware board tiles use
            // one chip per visible chess piece instead.
            LayoutBadge(
                unitBadge,
                unitPosition + new Vector2(0.28f, -0.28f),
                0.28f,
                0.28f);
            LayoutBadge(
                blockadeBadge,
                new Vector2(0.47f, 0.47f),
                0.30f,
                0.30f);

            LayoutRoadSegments();
            LayoutBlockadeIcon();
        }

        private void LayoutUnitComposition(bool splitWithStructure)
        {
            int visibleTypeCount = GetVisibleCompositionTypeCount();
            if (visibleTypeCount <= 0)
            {
                return;
            }

            float y;
            float pieceHeight;
            float haloSize;
            Vector2 badgeOffset;
            float badgeSize;
            if (visibleTypeCount == 1)
            {
                y = splitWithStructure ? -0.20f : -0.06f;
                pieceHeight = splitWithStructure ? 0.58f : 0.72f;
                haloSize = splitWithStructure ? 0.61f : 0.74f;
                badgeOffset = new Vector2(0.24f, -0.26f);
                badgeSize = 0.23f;
            }
            else if (visibleTypeCount == 2)
            {
                y = splitWithStructure ? -0.26f : -0.10f;
                pieceHeight = splitWithStructure ? 0.46f : 0.52f;
                haloSize = splitWithStructure ? 0.48f : 0.54f;
                badgeOffset = new Vector2(0.17f, -0.19f);
                badgeSize = 0.20f;
            }
            else
            {
                y = splitWithStructure ? -0.23f : -0.12f;
                pieceHeight = splitWithStructure ? 0.39f : 0.43f;
                haloSize = splitWithStructure ? 0.40f : 0.44f;
                badgeOffset = new Vector2(0.07f, -0.17f);
                badgeSize = 0.18f;
            }

            int visibleIndex = 0;
            for (int typeIndex = 0; typeIndex < UnitMarkerTypeCount; typeIndex++)
            {
                if (GetUnitTypeCount(typeIndex) <= 0 || unitCompositionSprites[typeIndex] == null)
                {
                    continue;
                }

                float x;
                if (visibleTypeCount == 1)
                {
                    x = splitWithStructure ? 0.22f : 0f;
                }
                else if (visibleTypeCount == 2)
                {
                    x = splitWithStructure
                        ? (visibleIndex == 0 ? -0.21f : 0.25f)
                        : (visibleIndex == 0 ? -0.25f : 0.25f);
                }
                else
                {
                    x = visibleIndex == 0 ? -0.32f : visibleIndex == 1 ? 0f : 0.32f;
                }

                Vector2 position = new Vector2(x, y);
                LayoutUnitMarker(
                    unitCompositionHaloRenderers[typeIndex],
                    unitCompositionSpriteRenderers[typeIndex],
                    unitCompositionSprites[typeIndex],
                    position,
                    pieceHeight,
                    haloSize);
                LayoutBadge(
                    unitCompositionBadges[typeIndex],
                    position + badgeOffset,
                    badgeSize,
                    badgeSize);
                visibleIndex++;
            }
        }

        private void LayoutUnitMarker(
            MeshRenderer haloRenderer,
            SpriteRenderer spriteRenderer,
            Sprite sprite,
            Vector2 normalizedPosition,
            float normalizedPieceHeight,
            float normalizedHaloSize)
        {
            if (haloRenderer != null)
            {
                haloRenderer.transform.localPosition = new Vector3(
                    hexSize * normalizedPosition.x,
                    hexSize * normalizedPosition.y,
                    -0.027f);
                haloRenderer.transform.localRotation = Quaternion.identity;
                haloRenderer.transform.localScale = new Vector3(
                    hexSize * normalizedHaloSize,
                    hexSize * normalizedHaloSize,
                    1f);
            }

            if (spriteRenderer == null)
            {
                return;
            }

            spriteRenderer.transform.localPosition = new Vector3(
                hexSize * normalizedPosition.x,
                hexSize * normalizedPosition.y,
                -0.032f);
            spriteRenderer.transform.localRotation = Quaternion.identity;
            float spriteHeight = sprite != null
                ? Mathf.Max(0.001f, sprite.bounds.size.y)
                : 1f;
            float unitScale = hexSize * normalizedPieceHeight / spriteHeight;
            spriteRenderer.transform.localScale = Vector3.one * unitScale;
        }

        private void LayoutRoadSegments()
        {
            int visibleMask = roadConnectionMask;
            bool isolatedRoad = hasRoad && visibleMask == 0;
            if (hasRoad && visibleMask == 0)
            {
                // Isolated roads still need a readable improvement mark before a neighbour
                // connects. A short diagonal track reads as terrain infrastructure rather than
                // as a UI banner and does not imply ownership of a neighbouring tile.
                visibleMask = (1 << 2) | (1 << 5);
            }

            for (int index = 0; index < RoadDirectionCount; index++)
            {
                bool visible = !worldTextVisible && hasRoad &&
                               (visibleMask & (1 << index)) != 0;
                float endpointScale = isolatedRoad ? 0.34f : 0.88f;
                Vector2 endpoint = RoadDirections[index] * (hexSize * endpointScale);
                SetRoadSegment(roadBackRenderers[index], endpoint, visible, hexSize * 0.145f);
                SetRoadSegment(roadFrontRenderers[index], endpoint, visible, hexSize * 0.072f);
            }
        }

        private static void SetRoadSegment(
            LineRenderer renderer,
            Vector2 endpoint,
            bool visible,
            float width)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.enabled = visible;
            renderer.widthMultiplier = width;
            renderer.SetPosition(0, Vector3.zero);
            renderer.SetPosition(1, new Vector3(endpoint.x, endpoint.y, 0f));
        }

        private void LayoutBlockadeIcon()
        {
            Vector2 center = new Vector2(0.47f, 0.47f) * hexSize;
            Vector2 first = new Vector2(0.075f, 0.075f) * hexSize;
            Vector2 second = new Vector2(0.075f, -0.075f) * hexSize;
            SetSlash(blockadeSlashA, center - first, center + first);
            SetSlash(blockadeSlashB, center - second, center + second);
        }

        private static void SetSlash(LineRenderer renderer, Vector2 from, Vector2 to)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.SetPosition(0, new Vector3(from.x, from.y, 0f));
            renderer.SetPosition(1, new Vector3(to.x, to.y, 0f));
        }

        private void LayoutBadge(
            BadgeVisual badge,
            Vector2 normalizedPosition,
            float normalizedWidth,
            float normalizedHeight)
        {
            if (badge == null || !badge.IsValid)
            {
                return;
            }

            badge.Root.transform.localPosition = new Vector3(
                normalizedPosition.x * hexSize,
                normalizedPosition.y * hexSize,
                -0.035f);
            badge.Root.transform.localRotation = Quaternion.identity;
            badge.Root.transform.localScale = Vector3.one * hexSize;

            // The root carries the size scale; the circular mesh is stretched into a compact pill.
            badge.BackgroundRenderer.transform.localScale = new Vector3(
                normalizedWidth,
                normalizedHeight,
                1f);
        }

        private void RefreshLabels()
        {
            EnsureVisuals();
            if (!worldTextVisible || ShouldShowUnitComposition())
            {
                if (labelText != null)
                {
                    labelText.text = string.Empty;
                }

                bool showComposition = ShouldShowUnitComposition();
                structureBadge?.SetValue(false, string.Empty);
                productionBadge?.SetValue(false, string.Empty);
                unitBadge?.SetValue(
                    !showComposition && unitCount > 1,
                    !showComposition && unitCount > 1 ? FormatUnitMarkerCount(unitCount) : string.Empty);
                for (int index = 0; index < UnitMarkerTypeCount; index++)
                {
                    int typeCount = GetUnitTypeCount(index);
                    bool visible = showComposition && typeCount > 0 &&
                                   unitCompositionSprites[index] != null;
                    string countLabel = visible ? FormatUnitMarkerCount(typeCount) : string.Empty;
                    unitCompositionBadges[index]?.SetValue(visible, countLabel);
                    SetBadgeTextSize(
                        unitCompositionBadges[index],
                        countLabel,
                        BadgeTextCharacterSize * 0.92f,
                        2.4f);
                }
                blockadeBadge?.SetValue(productionBlocksRemaining > 0, string.Empty);
                SetBadgeTextSize(
                    unitBadge,
                    unitCount > 1 ? FormatUnitMarkerCount(unitCount) : string.Empty,
                    BadgeTextCharacterSize * 1.22f,
                    2f);
                if (blockadeBadge?.TextRenderer != null)
                {
                    blockadeBadge.TextRenderer.enabled = false;
                }
                LayoutBadgesAndLabel();
                return;
            }

            GetSplitLabel(out string primaryLabel, out string productionLabel);
            if (labelText != null)
            {
                labelText.text = primaryLabel;
            }

            string facilityLabel = !string.IsNullOrEmpty(structureBadgeLabel)
                ? structureBadgeLabel
                : structurePrefix + structureLevel;
            string armyLabel = BuildArmyBadgeLabel();
            structureBadge?.SetValue(structureLevel > 0, facilityLabel);
            productionBadge?.SetValue(!string.IsNullOrEmpty(productionLabel), productionLabel);
            unitBadge?.SetValue(unitCount > 0, armyLabel);
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                unitCompositionBadges[index]?.SetValue(false, string.Empty);
            }
            blockadeBadge?.SetValue(
                productionBlocksRemaining > 0,
                blockadePrefix + productionBlocksRemaining);
            if (blockadeBadge?.TextRenderer != null)
            {
                blockadeBadge.TextRenderer.enabled = productionBlocksRemaining > 0;
            }
            SetBadgeTextSize(structureBadge, facilityLabel, BadgeTextCharacterSize, 3f);
            SetBadgeTextSize(productionBadge, productionLabel, BadgeTextCharacterSize, 3f);
            SetBadgeTextSize(unitBadge, armyLabel, BadgeTextCharacterSize * 1.18f, 5f);
            SetBadgeTextSize(blockadeBadge, blockadePrefix + productionBlocksRemaining,
                BadgeTextCharacterSize, 3f);
            LayoutBadgesAndLabel();
        }

        private void GetSplitLabel(out string primaryLabel, out string productionLabel)
        {
            primaryLabel = label ?? string.Empty;
            productionLabel = string.Empty;

            int markerIndex = primaryLabel.LastIndexOf(" +", StringComparison.Ordinal);
            if (markerIndex <= 0 || markerIndex + 2 >= primaryLabel.Length)
            {
                return;
            }

            string amount = primaryLabel.Substring(markerIndex + 2);
            if (!int.TryParse(amount, out int parsedAmount) || parsedAmount <= 0)
            {
                return;
            }

            primaryLabel = primaryLabel.Substring(0, markerIndex);
            productionLabel = "+" + parsedAmount;
        }

        private string BuildArmyBadgeLabel()
        {
            if (!hasArmyComposition)
            {
                return unitPrefix + unitCount;
            }

            string owner = unitOwnerId == 0 ? "P" : unitOwnerId > 0 ? "AI" + unitOwnerId : "?";
            return owner + "·" + unitCount;
        }

        private bool ShouldShowUnitComposition()
        {
            if (!useUnitCompositionSprites || !hasArmyComposition || unitCount <= 0)
            {
                return false;
            }

            bool hasVisibleType = false;
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                if (GetUnitTypeCount(index) <= 0)
                {
                    continue;
                }

                if (unitCompositionSprites[index] == null)
                {
                    return false;
                }

                hasVisibleType = true;
            }

            return hasVisibleType;
        }

        private int GetVisibleCompositionTypeCount()
        {
            int visibleCount = 0;
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                if (GetUnitTypeCount(index) > 0 && unitCompositionSprites[index] != null)
                {
                    visibleCount++;
                }
            }

            return visibleCount;
        }

        private int GetUnitTypeCount(int index)
        {
            switch (index)
            {
                case MilitiaMarkerIndex:
                    return militiaCount;
                case ArcherMarkerIndex:
                    return archerCount;
                case KnightMarkerIndex:
                    return knightCount;
                default:
                    return 0;
            }
        }

        private Sprite GetRepresentativeCompositionSprite()
        {
            if (!hasArmyComposition || unitCount <= 0)
            {
                return null;
            }

            Sprite representative = null;
            int largestCount = -1;
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                int typeCount = GetUnitTypeCount(index);
                if (typeCount > 0 && unitCompositionSprites[index] != null &&
                    typeCount >= largestCount)
                {
                    representative = unitCompositionSprites[index];
                    largestCount = typeCount;
                }
            }

            return representative;
        }

        private Sprite GetFirstAvailableCompositionSprite()
        {
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                if (unitCompositionSprites[index] != null)
                {
                    return unitCompositionSprites[index];
                }
            }

            return null;
        }

        private static string FormatUnitMarkerCount(int count)
        {
            return count >= 100 ? "99+" : Mathf.Max(0, count).ToString();
        }

        private static int GetLongestLineLength(string value)
        {
            string[] lines = (value ?? string.Empty).Split('\n');
            int longest = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                longest = Mathf.Max(longest, lines[i]?.Length ?? 0);
            }
            return longest;
        }

        private static void SetBadgeTextSize(
            BadgeVisual badge,
            string value,
            float baseCharacterSize,
            float fitCharacters)
        {
            if (badge?.Text == null)
            {
                return;
            }

            float length = Mathf.Max(1f, GetLongestLineLength(value));
            badge.Text.characterSize = baseCharacterSize * Mathf.Min(1f, fitCharacters / length);
        }

        private void RefreshStyle()
        {
            EnsureVisuals();
            Color fill = hasOwner ? Color.Lerp(baseColor, ownerColor, 0.34f) : baseColor;
            if (hovered)
            {
                fill = GuardianTheme.Lighten(fill, 0.10f);
            }

            if (selected)
            {
                fill = Color.Lerp(fill, GuardianTheme.Gold, 0.26f);
            }

            // Territory colour gets its own persistent inset ring. The outer ring can then
            // change to selection/hover/path feedback without erasing ownership information.
            Color outline = GuardianTheme.Border;
            if (hovered)
            {
                outline = GuardianTheme.TealBright;
            }

            if (selected)
            {
                // Candidate, movement and attack hints can also be gold. A near-white,
                // top-most selected ring remains unmistakable above every pulsing hint.
                outline = GuardianTheme.TextPrimary;
            }

            float tileVariation = 0.96f + terrainVariant * 0.012f;
            Color renderedFill = terrainTexture != null
                ? Color.Lerp(Color.white, fill, hasOwner ? 0.34f : 0.12f)
                : fill;
            renderedFill = new Color(
                Mathf.Clamp01(renderedFill.r * tileVariation),
                Mathf.Clamp01(renderedFill.g * tileVariation),
                Mathf.Clamp01(renderedFill.b * tileVariation),
                renderedFill.a);
            SetRendererColor(shadowRenderer, GuardianTheme.Shadow);
            SetRendererColorAndTexture(fillRenderer, renderedFill, terrainTexture);
            if (outlineRenderer != null)
            {
                outlineRenderer.startColor = outline;
                outlineRenderer.endColor = outline;
                outlineRenderer.widthMultiplier = hexSize *
                    (selected ? 0.13f : hovered ? 0.082f : 0.045f);
            }

            if (ownerRingRenderer != null)
            {
                ownerRingRenderer.enabled = hasOwner;
                ownerRingRenderer.startColor = GuardianTheme.WithAlpha(ownerColor, 0.98f);
                ownerRingRenderer.endColor = GuardianTheme.WithAlpha(ownerColor, 0.98f);
                ownerRingRenderer.widthMultiplier = hexSize * 0.085f;
            }

            if (pathRenderer != null)
            {
                pathRenderer.enabled = pathHint;
                if (pathHint)
                {
                    Color initialPathColor = pathHintColor;
                    initialPathColor.a = 0.45f;
                    pathRenderer.startColor = initialPathColor;
                    pathRenderer.endColor = initialPathColor;
                    pathRenderer.widthMultiplier = hexSize * 0.09f;
                }
            }

            bool showComposition = ShouldShowUnitComposition();
            bool showLegacyUnitPiece = !showComposition && unitSprite != null && unitCount > 0;
            bool showUnitPiece = showComposition || showLegacyUnitPiece;
            bool showStrategicMarker = showUnitPiece || structureLevel > 0;
            if (labelText != null)
            {
                labelText.color = terrainTexture != null ? Color.white : ContrastingText(fill);
            }
            if (labelRenderer != null)
            {
                labelRenderer.enabled = worldTextVisible && !showStrategicMarker;
            }

            GetSplitLabel(out string primaryLabel, out _);
            bool showLabelBackground = terrainTexture != null &&
                                       worldTextVisible &&
                                       !showStrategicMarker &&
                                       !string.IsNullOrEmpty(primaryLabel);
            if (labelBackgroundRenderer != null)
            {
                labelBackgroundRenderer.enabled = showLabelBackground;
                SetRendererColor(
                    labelBackgroundRenderer,
                    GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.78f));
            }

            if (unitHaloRenderer != null)
            {
                unitHaloRenderer.enabled = showLegacyUnitPiece;
                Color haloColor = hasUnitOwner
                    ? unitOwnerColor
                    : hasOwner ? ownerColor : GuardianTheme.Gold;
                SetRendererColor(unitHaloRenderer, GuardianTheme.WithAlpha(haloColor, 0.76f));
            }
            if (unitSpriteRenderer != null)
            {
                unitSpriteRenderer.sprite = unitSprite;
                unitSpriteRenderer.enabled = showLegacyUnitPiece;
                unitSpriteRenderer.color = Color.white;
            }

            Color compositionHaloColor = hasUnitOwner
                ? unitOwnerColor
                : hasOwner ? ownerColor : GuardianTheme.Gold;
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                bool markerVisible = showComposition && GetUnitTypeCount(index) > 0 &&
                                     unitCompositionSprites[index] != null;
                if (unitCompositionHaloRenderers[index] != null)
                {
                    unitCompositionHaloRenderers[index].enabled = markerVisible;
                    SetRendererColor(
                        unitCompositionHaloRenderers[index],
                        GuardianTheme.WithAlpha(compositionHaloColor, 0.82f));
                }
                if (unitCompositionSpriteRenderers[index] != null)
                {
                    unitCompositionSpriteRenderers[index].sprite = unitCompositionSprites[index];
                    unitCompositionSpriteRenderers[index].enabled = markerVisible;
                    unitCompositionSpriteRenderers[index].color = Color.white;
                }
            }

            bool showStructureIcon = (!worldTextVisible || showComposition) &&
                                     IsBuildingStructure(structureType);
            Sprite sceneBuilding = showStructureIcon
                ? GuardianSceneArt.Piece("building_atlas", GuardianSceneArt.BuildingIndex(structureType)) : null;
            if (sceneBuildingRenderer != null)
            {
                sceneBuildingRenderer.sprite = sceneBuilding;
                sceneBuildingRenderer.enabled = sceneBuilding != null;
                sceneBuildingRenderer.sortingLayerName = sortingLayerName;
                sceneBuildingRenderer.sortingOrder = sortingOrder + 15;
                bool sharedTile = unitCount > 0;
                sceneBuildingRenderer.transform.localPosition = new Vector3(0f,
                    sharedTile ? hexSize * .32f : .02f, -.025f);
                sceneBuildingRenderer.transform.localScale = Vector3.one * hexSize *
                    (sharedTile ? .83f : 1.26f);
                sceneBuildingRenderer.color = hasOwner ? Color.Lerp(Color.white, ownerColor, .28f) : Color.white;
            }
            if (structureBackplateRenderer != null)
            {
                structureBackplateRenderer.enabled = showStructureIcon && sceneBuilding == null;
                SetRendererColor(
                    structureBackplateRenderer,
                    GuardianTheme.WithAlpha(GuardianTheme.BackgroundDeep, 0.88f));
            }
            if (structureIconRenderer != null)
            {
                structureIconRenderer.enabled = showStructureIcon && sceneBuilding == null;
                SetRendererColor(structureIconRenderer, GuardianTheme.Gold);
            }

            Color roadBackColor = new Color(0.15f, 0.09f, 0.035f, 0.72f);
            Color roadFrontColor = new Color(0.86f, 0.67f, 0.34f, 0.94f);
            LayoutRoadSegments();
            LayoutBlockadeIcon();
            for (int index = 0; index < RoadDirectionCount; index++)
            {
                SetLineColor(roadBackRenderers[index], roadBackColor);
                SetLineColor(roadFrontRenderers[index], roadFrontColor);
            }

            bool showBlockadeIcon = (!worldTextVisible || showComposition) &&
                                    productionBlocksRemaining > 0;
            SetLineVisibleAndColor(blockadeSlashA, showBlockadeIcon, Color.white, hexSize * 0.055f);
            SetLineVisibleAndColor(blockadeSlashB, showBlockadeIcon, Color.white, hexSize * 0.055f);

            Color unitColor = hasUnitOwner
                ? Color.Lerp(GuardianTheme.BackgroundDeep, unitOwnerColor, 0.22f)
                : hasOwner
                    ? Color.Lerp(GuardianTheme.BackgroundDeep, ownerColor, 0.22f)
                    : GuardianTheme.BackgroundDeep;
            SetBadgeColors(structureBadge, GuardianTheme.Gold, ContrastingText(GuardianTheme.Gold));
            SetBadgeColors(productionBadge, GuardianTheme.Teal,
                ContrastingText(GuardianTheme.Teal));
            SetBadgeColors(unitBadge, unitColor, Color.white);
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                SetBadgeColors(unitCompositionBadges[index], unitColor, Color.white);
                if (unitCompositionBadges[index]?.TextRenderer != null)
                {
                    unitCompositionBadges[index].TextRenderer.enabled = showComposition &&
                        GetUnitTypeCount(index) > 0 && unitCompositionSprites[index] != null;
                }
            }
            SetBadgeColors(blockadeBadge, GuardianTheme.ResourceMana,
                ContrastingText(GuardianTheme.ResourceMana));
            if (unitBadge?.TextRenderer != null)
            {
                unitBadge.TextRenderer.enabled = worldTextVisible
                    ? unitCount > 0
                    : !showComposition && unitCount > 1;
            }
            ApplyEmphasisSorting();
        }

        private static void SetLineColor(LineRenderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.startColor = color;
            renderer.endColor = color;
        }

        private static void SetLineVisibleAndColor(
            LineRenderer renderer,
            bool visible,
            Color color,
            float width)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.enabled = visible;
            renderer.startColor = color;
            renderer.endColor = color;
            renderer.widthMultiplier = width;
        }

        private void SetBadgeColors(BadgeVisual badge, Color background, Color textColor)
        {
            if (badge == null)
            {
                return;
            }

            SetRendererColor(badge.BackgroundRenderer, background);
            if (badge.Text != null)
            {
                badge.Text.color = textColor;
            }
        }

        private void ApplySorting()
        {
            ApplySorting(shadowRenderer, 0);
            ApplySorting(fillRenderer, 1);
            for (int index = 0; index < RoadDirectionCount; index++)
            {
                ApplySorting(roadBackRenderers[index], 2);
                ApplySorting(roadFrontRenderers[index], 3);
            }
            ApplySorting(labelBackgroundRenderer, 3);
            ApplySorting(labelRenderer, 4);
            ApplySorting(structureBackplateRenderer, 5);
            ApplySorting(structureIconRenderer, 6);
            ApplySorting(unitHaloRenderer, 7);
            ApplySorting(unitSpriteRenderer, 8);
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                ApplySorting(unitCompositionHaloRenderers[index], 7);
                ApplySorting(unitCompositionSpriteRenderers[index], 8);
            }
            ApplySorting(structureBadge?.BackgroundRenderer, 9);
            ApplySorting(productionBadge?.BackgroundRenderer, 9);
            ApplySorting(unitBadge?.BackgroundRenderer, 9);
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                ApplySorting(unitCompositionBadges[index]?.BackgroundRenderer, 9);
            }
            ApplySorting(blockadeBadge?.BackgroundRenderer, 9);
            ApplySorting(structureBadge?.TextRenderer, 10);
            ApplySorting(productionBadge?.TextRenderer, 10);
            ApplySorting(unitBadge?.TextRenderer, 10);
            for (int index = 0; index < UnitMarkerTypeCount; index++)
            {
                ApplySorting(unitCompositionBadges[index]?.TextRenderer, 10);
            }
            ApplySorting(blockadeBadge?.TextRenderer, 10);
            ApplySorting(blockadeSlashA, 11);
            ApplySorting(blockadeSlashB, 11);
            ApplySorting(ownerRingRenderer, 18);
            ApplyEmphasisSorting();
        }

        private void ApplyEmphasisSorting()
        {
            int outlineOffset = 3;
            if (hasOwner)
            {
                outlineOffset = OwnedOutlineSortingOffset;
            }

            if (hovered)
            {
                outlineOffset = HoveredOutlineSortingOffset;
            }

            if (selected)
            {
                outlineOffset = SelectedOutlineSortingOffset;
            }

            ApplySorting(outlineRenderer, outlineOffset);
            ApplySorting(pathRenderer, pathHint ? PathHintSortingOffset : 2);
        }

        private void ApplySorting(Renderer renderer, int offset)
        {
            if (renderer == null)
            {
                return;
            }

            renderer.sortingLayerName = sortingLayerName;
            renderer.sortingOrder = sortingOrder + offset;
        }

        private void SetRendererColor(Renderer renderer, Color color)
        {
            if (renderer == null)
            {
                return;
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            propertyBlock.Clear();
            propertyBlock.SetColor("_Color", color);
            propertyBlock.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(propertyBlock);
        }

        private void SetRendererColorAndTexture(Renderer renderer, Color color, Texture texture)
        {
            if (renderer == null)
            {
                return;
            }

            if (propertyBlock == null)
            {
                propertyBlock = new MaterialPropertyBlock();
            }

            propertyBlock.Clear();
            propertyBlock.SetColor("_Color", color);
            propertyBlock.SetColor("_BaseColor", color);
            propertyBlock.SetTexture("_MainTex", texture != null ? texture : Texture2D.whiteTexture);
            renderer.SetPropertyBlock(propertyBlock);
        }

        private static Color ContrastingText(Color background)
        {
            float backgroundLuminance = RelativeLuminance(background);
            // Pure endpoints guarantee at least a 4.58:1 contrast ratio for any opaque
            // background, which keeps the small world-space labels readable when scaled.
            float lightContrast = ContrastRatio(backgroundLuminance, 1f);
            float darkContrast = ContrastRatio(backgroundLuminance, 0f);
            return darkContrast >= lightContrast ? Color.black : Color.white;
        }

        private static Vector2 TransformTerrainUv(Vector2 uv, int variant)
        {
            Vector2 centered = uv - Vector2.one * 0.5f;
            int safeVariant = PositiveModulo(variant, 6);
            if (safeVariant == 1 || safeVariant == 4) centered.x = -centered.x;
            if (safeVariant == 2) centered.y = -centered.y;

            float angle = safeVariant == 3 ? 60f : safeVariant == 4 ? -60f :
                safeVariant == 5 ? 180f : 0f;
            if (!Mathf.Approximately(angle, 0f))
            {
                float radians = angle * Mathf.Deg2Rad;
                float cosine = Mathf.Cos(radians);
                float sine = Mathf.Sin(radians);
                centered = new Vector2(
                    centered.x * cosine - centered.y * sine,
                    centered.x * sine + centered.y * cosine);
            }

            return centered + Vector2.one * 0.5f;
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }

        private static float RelativeLuminance(Color color)
        {
            Color linear = color.linear;
            return (linear.r * 0.2126f) + (linear.g * 0.7152f) + (linear.b * 0.0722f);
        }

        private static float ContrastRatio(float firstLuminance, float secondLuminance)
        {
            float lighter = Mathf.Max(firstLuminance, secondLuminance);
            float darker = Mathf.Min(firstLuminance, secondLuminance);
            return (lighter + 0.05f) / (darker + 0.05f);
        }

        private void UpdateStructureIconMesh()
        {
            if (structureIconFilter == null)
            {
                return;
            }

            switch (structureType)
            {
                case StructureType.Settlement:
                    structureIconFilter.sharedMesh = SettlementIconMesh;
                    break;
                case StructureType.City:
                    structureIconFilter.sharedMesh = CityIconMesh;
                    break;
                case StructureType.Fortress:
                    structureIconFilter.sharedMesh = FortressIconMesh;
                    break;
                default:
                    structureIconFilter.sharedMesh = SettlementIconMesh;
                    break;
            }
        }

        private static bool IsBuildingStructure(StructureType type)
        {
            return type == StructureType.Settlement ||
                   type == StructureType.City ||
                   type == StructureType.Fortress;
        }

        private static Mesh SettlementIconMesh
        {
            get
            {
                if (settlementIconMesh == null)
                {
                    settlementIconMesh = CreateFilledPolygonMesh(
                        "Guardian Settlement Icon",
                        new Vector2(-0.46f, -0.40f),
                        new Vector2(0.46f, -0.40f),
                        new Vector2(0.46f, 0.05f),
                        new Vector2(0f, 0.48f),
                        new Vector2(-0.46f, 0.05f));
                }

                return settlementIconMesh;
            }
        }

        private static Mesh CityIconMesh
        {
            get
            {
                if (cityIconMesh == null)
                {
                    cityIconMesh = CreateRectanglesMesh(
                        "Guardian City Icon",
                        new Rect(-0.50f, -0.47f, 1.00f, 0.13f),
                        new Rect(-0.46f, -0.36f, 0.27f, 0.58f),
                        new Rect(-0.16f, -0.36f, 0.32f, 0.84f),
                        new Rect(0.20f, -0.36f, 0.27f, 0.67f));
                }

                return cityIconMesh;
            }
        }

        private static Mesh FortressIconMesh
        {
            get
            {
                if (fortressIconMesh == null)
                {
                    fortressIconMesh = CreateRectanglesMesh(
                        "Guardian Fortress Icon",
                        new Rect(-0.50f, -0.46f, 1.00f, 0.47f),
                        new Rect(-0.48f, -0.20f, 0.27f, 0.63f),
                        new Rect(-0.14f, -0.14f, 0.28f, 0.52f),
                        new Rect(0.21f, -0.20f, 0.27f, 0.63f),
                        new Rect(-0.48f, 0.36f, 0.10f, 0.13f),
                        new Rect(-0.31f, 0.36f, 0.10f, 0.13f),
                        new Rect(-0.13f, 0.31f, 0.10f, 0.13f),
                        new Rect(0.03f, 0.31f, 0.10f, 0.13f),
                        new Rect(0.21f, 0.36f, 0.10f, 0.13f),
                        new Rect(0.38f, 0.36f, 0.10f, 0.13f));
                }

                return fortressIconMesh;
            }
        }

        private static Mesh CreateFilledPolygonMesh(string meshName, params Vector2[] boundary)
        {
            Vector3[] vertices = new Vector3[boundary.Length + 1];
            Vector2[] uv = new Vector2[vertices.Length];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] triangles = new int[boundary.Length * 3];
            vertices[0] = Vector3.zero;
            uv[0] = new Vector2(0.5f, 0.5f);
            normals[0] = Vector3.back;

            for (int index = 0; index < boundary.Length; index++)
            {
                Vector2 point = boundary[index];
                vertices[index + 1] = new Vector3(point.x, point.y, 0f);
                uv[index + 1] = new Vector2(point.x + 0.5f, point.y + 0.5f);
                normals[index + 1] = Vector3.back;
                int triangleOffset = index * 3;
                triangles[triangleOffset] = 0;
                triangles[triangleOffset + 1] = index + 1;
                triangles[triangleOffset + 2] = ((index + 1) % boundary.Length) + 1;
            }

            var mesh = new Mesh
            {
                name = meshName,
                hideFlags = HideFlags.HideAndDontSave,
                vertices = vertices,
                uv = uv,
                normals = normals,
                triangles = triangles,
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh CreateRectanglesMesh(string meshName, params Rect[] rectangles)
        {
            Vector3[] vertices = new Vector3[rectangles.Length * 4];
            Vector2[] uv = new Vector2[vertices.Length];
            Vector3[] normals = new Vector3[vertices.Length];
            int[] triangles = new int[rectangles.Length * 6];
            for (int index = 0; index < rectangles.Length; index++)
            {
                Rect rect = rectangles[index];
                int vertexOffset = index * 4;
                vertices[vertexOffset] = new Vector3(rect.xMin, rect.yMin, 0f);
                vertices[vertexOffset + 1] = new Vector3(rect.xMax, rect.yMin, 0f);
                vertices[vertexOffset + 2] = new Vector3(rect.xMax, rect.yMax, 0f);
                vertices[vertexOffset + 3] = new Vector3(rect.xMin, rect.yMax, 0f);
                for (int vertex = 0; vertex < 4; vertex++)
                {
                    uv[vertexOffset + vertex] = new Vector2(0.5f, 0.5f);
                    normals[vertexOffset + vertex] = Vector3.back;
                }

                int triangleOffset = index * 6;
                triangles[triangleOffset] = vertexOffset;
                triangles[triangleOffset + 1] = vertexOffset + 2;
                triangles[triangleOffset + 2] = vertexOffset + 1;
                triangles[triangleOffset + 3] = vertexOffset;
                triangles[triangleOffset + 4] = vertexOffset + 3;
                triangles[triangleOffset + 5] = vertexOffset + 2;
            }

            var mesh = new Mesh
            {
                name = meshName,
                hideFlags = HideFlags.HideAndDontSave,
                vertices = vertices,
                uv = uv,
                normals = normals,
                triangles = triangles,
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material SharedShapeMaterial
        {
            get
            {
                if (sharedShapeMaterial != null)
                {
                    return sharedShapeMaterial;
                }

                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null)
                {
                    shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                }

                if (shader == null)
                {
                    shader = Shader.Find("Unlit/Color");
                }

                if (shader == null)
                {
                    Debug.LogError("GuardianHexView could not find an unlit shape shader.");
                    return null;
                }

                sharedShapeMaterial = new Material(shader)
                {
                    name = "Guardian Shared Shape Material",
                    hideFlags = HideFlags.HideAndDontSave,
                };

                if (sharedShapeMaterial.HasProperty("_MainTex"))
                {
                    sharedShapeMaterial.SetTexture("_MainTex", Texture2D.whiteTexture);
                }

                return sharedShapeMaterial;
            }
        }

        private static Mesh SharedBadgeMesh
        {
            get
            {
                if (sharedBadgeMesh != null)
                {
                    return sharedBadgeMesh;
                }

                int vertexCount = BadgeCircleSegments + 1;
                Vector3[] vertices = new Vector3[vertexCount];
                Vector2[] uv = new Vector2[vertexCount];
                Vector3[] normals = new Vector3[vertexCount];
                int[] triangles = new int[BadgeCircleSegments * 3];
                vertices[0] = Vector3.zero;
                uv[0] = new Vector2(0.5f, 0.5f);
                normals[0] = Vector3.back;

                for (int index = 0; index < BadgeCircleSegments; index++)
                {
                    float radians = index * Mathf.PI * 2f / BadgeCircleSegments;
                    Vector3 point = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * 0.5f;
                    vertices[index + 1] = point;
                    uv[index + 1] = new Vector2(point.x + 0.5f, point.y + 0.5f);
                    normals[index + 1] = Vector3.back;

                    int triangleOffset = index * 3;
                    triangles[triangleOffset] = 0;
                    triangles[triangleOffset + 1] = ((index + 1) % BadgeCircleSegments) + 1;
                    triangles[triangleOffset + 2] = index + 1;
                }

                sharedBadgeMesh = new Mesh
                {
                    name = "Guardian Badge Mesh",
                    hideFlags = HideFlags.HideAndDontSave,
                    vertices = vertices,
                    uv = uv,
                    normals = normals,
                    triangles = triangles,
                };
                sharedBadgeMesh.RecalculateBounds();
                return sharedBadgeMesh;
            }
        }

        private sealed class BadgeVisual
        {
            public BadgeVisual(
                GameObject root,
                MeshRenderer backgroundRenderer,
                TextMesh text,
                MeshRenderer textRenderer)
            {
                Root = root;
                BackgroundRenderer = backgroundRenderer;
                Text = text;
                TextRenderer = textRenderer;
            }

            public GameObject Root { get; }
            public MeshRenderer BackgroundRenderer { get; }
            public TextMesh Text { get; }
            public MeshRenderer TextRenderer { get; }

            public bool IsValid => Root != null && BackgroundRenderer != null && Text != null;

            public void SetValue(bool visible, string value)
            {
                if (Text != null)
                {
                    Text.text = value ?? string.Empty;
                }

                if (Root != null)
                {
                    Root.SetActive(visible);
                }
            }
        }
    }
}
