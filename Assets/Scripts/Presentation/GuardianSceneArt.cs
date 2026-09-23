using System.Collections.Generic;
using UnityEngine;

namespace ContinentGuardian
{
    /// <summary>Text-free, independently renderable layers derived from the September scene concepts.</summary>
    public static class GuardianSceneArt
    {
        public const string Root = "GuardianSceneArt/";
        public static readonly string[] RequiredAssets = { "title_backdrop", "map_backdrop", "panel_navy",
            "panel_parchment", "button_navy", "resource_atlas", "terrain_atlas", "unit_atlas",
            "building_atlas", "shield_atlas" };
        private static readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();

        public static Texture2D Texture(string name)
        {
            if (Textures.TryGetValue(name, out Texture2D value)) return value;
            value = Resources.Load<Texture2D>(Root + name);
            // Do not cache missing assets while the editor is importing new art.
            if (value != null) Textures[name] = value;
            return value;
        }

        // Atlas cells are split by exact integer pixel boundaries. Source PNGs are never changed.
        public static Texture2D Cell(string name, int columns, int rows, int index)
        {
            string key = name + ":" + index;
            if (Textures.TryGetValue(key, out Texture2D cached)) return cached;
            Texture2D atlas = Texture(name);
            if (atlas == null) return null;
            int column = index % columns, row = index / columns;
            int left = column * atlas.width / columns, right = (column + 1) * atlas.width / columns;
            int bottom = atlas.height - (row + 1) * atlas.height / rows;
            int top = atlas.height - row * atlas.height / rows;
            var tile = new Texture2D(right - left, top - bottom, TextureFormat.RGBA32, false);
            tile.name = "Scene Art " + key;
            tile.hideFlags = HideFlags.HideAndDontSave;
            tile.wrapMode = TextureWrapMode.Clamp;
            tile.filterMode = FilterMode.Bilinear;
            tile.SetPixels(atlas.GetPixels(left, bottom, right - left, top - bottom));
            tile.Apply(false, false);
            Textures[key] = tile;
            return tile;
        }

        public static Texture2D Terrain(ResourceType type)
        {
            int index = type == ResourceType.Wood ? 0 : type == ResourceType.Food ? 1 :
                type == ResourceType.Stone ? 2 : type == ResourceType.Iron ? 3 : 4;
            return Cell("terrain_atlas", 3, 2, index);
        }

        public static Sprite Piece(string atlasName, int index)
        {
            string key = atlasName + ":" + index;
            if (Sprites.TryGetValue(key, out Sprite cached)) return cached;
            Texture2D cell = Cell(atlasName, 3, 1, index);
            if (cell == null) return null;
            Sprite sprite = Sprite.Create(cell, new Rect(0, 0, cell.width, cell.height),
                new Vector2(.5f, .5f), cell.height, 0, SpriteMeshType.FullRect);
            sprite.name = "Scene Art " + key;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            Sprites[key] = sprite;
            return sprite;
        }

        public static int UnitIndex(UnitType type) => type == UnitType.Militia ? 0 : type == UnitType.Archer ? 1 : 2;
        public static int BuildingIndex(StructureType type) => type == StructureType.Settlement ? 0 : type == StructureType.City ? 1 : 2;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (Sprite sprite in Sprites.Values) if (sprite != null) Object.Destroy(sprite);
            foreach (var pair in Textures) if (pair.Key.Contains(":")) Object.Destroy(pair.Value);
            Sprites.Clear();
            Textures.Clear();
        }
    }
}
