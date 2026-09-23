using System.Collections.Generic;
using UnityEngine;

namespace ContinentGuardian
{
    /// <summary>
    /// Loads the optional board art from Resources while keeping the procedural mesh as the
    /// authoritative regular-hex shape and fallback presentation.
    /// </summary>
    public static class GuardianArtCatalog
    {
        private const string TileRoot = "GuardianArt/Tiles/";
        private const string UnitRoot = "GuardianArt/Units/";
        private const string UiRoot = "GuardianArt/UI/";

        private static readonly Dictionary<ResourceType, Texture2D> TileTextures =
            new Dictionary<ResourceType, Texture2D>();
        private static readonly Dictionary<TerrainType, Texture2D> TerrainTextures =
            new Dictionary<TerrainType, Texture2D>();
        private static readonly Dictionary<UnitType, Sprite> UnitSprites =
            new Dictionary<UnitType, Sprite>();
        private static readonly Dictionary<string, Texture2D> UiTextures =
            new Dictionary<string, Texture2D>();

        public static Texture2D GetUiTexture(string assetName)
        {
            if (string.IsNullOrEmpty(assetName))
            {
                return null;
            }

            string sceneName = null;
            if (assetName.Contains("frontend_backdrop")) sceneName = "title_backdrop";
            else if (assetName.Contains("roster_shields")) sceneName = "shield_atlas";
            else if (assetName.Contains("resource_icons")) sceneName = "resource_atlas";
            else if (assetName.Contains("button_atlas")) sceneName = "button_navy";
            else if (assetName.Contains("parchment")) sceneName = "panel_parchment";
            else if (assetName.Contains("panel") || assetName.Contains("plaque") ||
                     assetName.Contains("phase_timer") || assetName.Contains("resource_chip") ||
                     assetName.Contains("notice_banner")) sceneName = "panel_navy";
            Texture2D sceneTexture = sceneName == null ? null : GuardianSceneArt.Texture(sceneName);
            if (sceneTexture != null) return sceneTexture;

            if (UiTextures.TryGetValue(assetName, out Texture2D texture))
            {
                return texture;
            }

            texture = Resources.Load<Texture2D>(UiRoot + assetName);
            UiTextures[assetName] = texture;
            return texture;
        }

        public static Texture2D GetGuardianCrest()
        {
            return GetUiTexture("guardian_crest_v2");
        }

        public static Texture2D GetFrontendBackdrop()
        {
            return GetUiTexture("ui_frontend_backdrop_v2");
        }

        public static Texture2D GetRosterShields()
        {
            return GetUiTexture("ui_roster_shields_v2");
        }

        public static Texture2D GetTileTexture(ResourceType resourceType)
        {
            Texture2D sceneTile = GuardianSceneArt.Terrain(resourceType);
            if (sceneTile != null) return sceneTile;
            if (TileTextures.TryGetValue(resourceType, out Texture2D texture))
            {
                return texture;
            }

            texture = Resources.Load<Texture2D>(TileRoot + GetTileAssetName(resourceType));
            TileTextures[resourceType] = texture;
            return texture;
        }

        /// <summary>
        /// Terrain art is deliberately independent from the resource badge. This lets a food
        /// resource appear in a forest or on the coast without changing either rule identity.
        /// </summary>
        public static Texture2D GetTerrainTexture(TerrainType terrainType)
        {
            if (TerrainTextures.TryGetValue(terrainType, out Texture2D texture))
            {
                return texture;
            }

            texture = Resources.Load<Texture2D>(TileRoot + GetTerrainAssetName(terrainType));
            TerrainTextures[terrainType] = texture;
            return texture;
        }

        public static Sprite GetRepresentativeUnitSprite(
            int militiaCount,
            int archerCount,
            int knightCount)
        {
            int safeMilitia = Mathf.Max(0, militiaCount);
            int safeArcher = Mathf.Max(0, archerCount);
            int safeKnight = Mathf.Max(0, knightCount);
            if (safeMilitia + safeArcher + safeKnight <= 0)
            {
                return null;
            }

            UnitType representative = UnitType.Militia;
            int highestCount = safeMilitia;
            if (safeArcher >= highestCount)
            {
                representative = UnitType.Archer;
                highestCount = safeArcher;
            }
            if (safeKnight >= highestCount)
            {
                representative = UnitType.Knight;
            }

            return GetUnitSprite(representative);
        }

        public static Sprite GetUnitSprite(UnitType unitType)
        {
            Sprite scenePiece = GuardianSceneArt.Piece("unit_atlas", GuardianSceneArt.UnitIndex(unitType));
            if (scenePiece != null) return scenePiece;
            if (UnitSprites.TryGetValue(unitType, out Sprite sprite))
            {
                return sprite;
            }

            Texture2D texture = Resources.Load<Texture2D>(UnitRoot + GetUnitAssetName(unitType));
            if (texture == null)
            {
                UnitSprites[unitType] = null;
                return null;
            }

            float pixelsPerUnit = Mathf.Max(texture.width, texture.height);
            sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            sprite.name = "Guardian " + unitType + " Piece";
            sprite.hideFlags = HideFlags.HideAndDontSave;
            UnitSprites[unitType] = sprite;
            return sprite;
        }

        public static bool HasRequiredArt(out string missingPath)
        {
            foreach (ResourceType resourceType in new[]
                     {
                         ResourceType.Wood,
                         ResourceType.Food,
                         ResourceType.Stone,
                         ResourceType.Iron,
                         ResourceType.Knowledge,
                     })
            {
                if (GetTileTexture(resourceType) != null) continue;
                missingPath = TileRoot + GetTileAssetName(resourceType);
                return false;
            }

            foreach (TerrainType terrainType in new[]
                     {
                         TerrainType.Plains,
                         TerrainType.Forest,
                         TerrainType.Hills,
                         TerrainType.Marsh,
                         TerrainType.Coast,
                     })
            {
                if (GetTerrainTexture(terrainType) != null) continue;
                missingPath = TileRoot + GetTerrainAssetName(terrainType);
                return false;
            }

            foreach (UnitType unitType in new[]
                     {
                         UnitType.Militia,
                         UnitType.Archer,
                         UnitType.Knight,
                     })
            {
                if (GetUnitSprite(unitType) != null) continue;
                missingPath = UnitRoot + GetUnitAssetName(unitType);
                return false;
            }

            foreach (string assetName in new[]
                     {
                          "guardian_crest",
                          "guardian_crest_v2",
                          "ui_panel_frame",
                          "ui_panel_description_restrained",
                          "ui_button_atlas_navy",
                          "ui_button_atlas_navy_v2",
                          "ui_resource_icons_atlas",
                          "ui_top_identity_plaque_v1",
                          "ui_top_identity_plaque_v2",
                          "ui_top_phase_timer_v1",
                          "ui_top_resource_chip_v1",
                          "ui_panel_atlas_navy_9slice_v1",
                          "ui_panel_atlas_navy_9slice_v2",
                          "ui_panel_parchment_9slice_v1",
                          "ui_panel_parchment_9slice_v2",
                          "ui_command_icons_atlas_v1",
                          "ui_phase_icons_atlas_v1",
                          "ui_panel_modal_navy_v1",
                          "ui_panel_modal_navy_v2",
                          "ui_selected_tile_panel_v1",
                           "ui_panel_parchment_inset_v1",
                           "ui_panel_navy_inset_v1",
                           "ui_inner_panel_slate_9slice_v3",
                           "ui_notice_banner_v1",
                          "ui_context_icons_atlas_v1",
                          "ui_frontend_backdrop_v2",
                          "ui_roster_shields_v2",
                      })
            {
                if (GetUiTexture(assetName) != null) continue;
                missingPath = UiRoot + assetName;
                return false;
            }

            missingPath = string.Empty;
            return true;
        }

        private static string GetTileAssetName(ResourceType resourceType)
        {
            switch (resourceType)
            {
                case ResourceType.Wood: return "forest";
                case ResourceType.Food: return "plains";
                case ResourceType.Stone: return "mountain";
                case ResourceType.Iron: return "mine";
                default: return "ruins";
            }
        }

        private static string GetTerrainAssetName(TerrainType terrainType)
        {
            switch (terrainType)
            {
                case TerrainType.Forest: return "forest";
                case TerrainType.Hills: return "mountain";
                case TerrainType.Marsh: return "marsh";
                case TerrainType.Coast: return "coast";
                default: return "plains";
            }
        }

        private static string GetUnitAssetName(UnitType unitType)
        {
            switch (unitType)
            {
                case UnitType.Archer: return "archer";
                case UnitType.Knight: return "knight";
                default: return "militia";
            }
        }

    }
}
