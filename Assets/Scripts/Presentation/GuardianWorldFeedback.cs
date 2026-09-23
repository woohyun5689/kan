using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContinentGuardian
{
    /// <summary>
    /// Places short-lived result text directly over the board. Strategic actions used to be
    /// visible only as changed counters in the HUD; these cues make production and battles read
    /// on the tile where they happened without requiring particle or animation assets.
    /// </summary>
    // Draw before GuardianUI (default order 0).  The HUD and modal parchment panels then
    // naturally mask cues from board tiles that are visually underneath them.
    [DefaultExecutionOrder(-50)]
    public sealed class GuardianWorldFeedback : MonoBehaviour
    {
        private sealed class FloatingCue
        {
            public int TileIndex;
            public string Text;
            public Color Color;
            public float StartedAt;
            public float Duration;
            public float HorizontalOffset;
        }

        private readonly List<FloatingCue> cues = new List<FloatingCue>();
        private GuardianGameController game;
        private Camera worldCamera;
        private GUIStyle cueStyle;
        private KingdomAttackResult lastAttackResult;

        public void Initialize(GuardianGameController controller, Camera camera)
        {
            Unsubscribe();
            game = controller;
            worldCamera = camera;
            if (game == null) return;
            game.ProductionResolved += HandleProductionResolved;
            game.StateChanged += HandleStateChanged;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            for (int i = cues.Count - 1; i >= 0; i--)
            {
                FloatingCue cue = cues[i];
                if (cue == null || now - cue.StartedAt >= cue.Duration)
                {
                    cues.RemoveAt(i);
                }
            }
        }

        private void OnGUI()
        {
            if (worldCamera == null || cues.Count == 0) return;
            EnsureStyle();
            GuardianHexView[] views = FindObjectsByType<GuardianHexView>(FindObjectsSortMode.None);
            if (views == null || views.Length == 0) return;

            float now = Time.unscaledTime;
            for (int cueIndex = 0; cueIndex < cues.Count; cueIndex++)
            {
                FloatingCue cue = cues[cueIndex];
                GuardianHexView view = FindView(views, cue.TileIndex);
                if (view == null || !view.gameObject.activeInHierarchy) continue;

                float progress = Mathf.Clamp01((now - cue.StartedAt) / Mathf.Max(0.05f, cue.Duration));
                Vector3 screen = worldCamera.WorldToScreenPoint(view.transform.position);
                if (now < cue.StartedAt || screen.z < 0f ||
                    !worldCamera.pixelRect.Contains(new Vector2(screen.x, screen.y))) continue;

                float drift = GuardianPlayerSettings.ReduceMotion ? 0f : progress * 44f;
                float fade = 1f - Mathf.SmoothStep(0.58f, 1f, progress);
                Rect rect = new Rect(screen.x - 70f + cue.HorizontalOffset,
                    Screen.height - screen.y - 46f - drift, 140f, 38f);
                Color previous = GUI.color;
                GUI.color = new Color(cue.Color.r, cue.Color.g, cue.Color.b,
                    cue.Color.a * fade);
                GUI.Label(rect, cue.Text, cueStyle);
                GUI.color = previous;
            }
        }

        private void HandleProductionResolved(
            IReadOnlyList<GuardianGameController.ProductionGainEntry> gains)
        {
            if (gains == null) return;
            float startedAt = Time.unscaledTime;
            int visibleCount = 0;
            for (int i = 0; i < gains.Count && visibleCount < 36; i++)
            {
                GuardianGameController.ProductionGainEntry gain = gains[i];
                if (gain == null || gain.TileIndex < 0 || gain.Amount <= 0) continue;
                cues.Add(new FloatingCue
                {
                    TileIndex = gain.TileIndex,
                    Text = "+" + gain.Amount + " " + GetResourceLabel(gain.Resource),
                    Color = GuardianTheme.GetResourceColor((int)gain.Resource),
                    StartedAt = startedAt + visibleCount * 0.018f,
                    Duration = GuardianPlayerSettings.ReduceMotion ? 1.05f : 1.85f,
                    HorizontalOffset = ((visibleCount % 3) - 1) * 5f,
                });
                visibleCount++;
            }
        }

        private void HandleStateChanged()
        {
            if (game == null) return;
            KingdomAttackResult result = game.LastAttackResult;
            if (result == null || ReferenceEquals(result, lastAttackResult)) return;
            lastAttackResult = result;
            if (!result.Success || game.State?.Tiles == null) return;

            int targetTileIndex = -1;
            for (int i = 0; i < game.State.Tiles.Count; i++)
            {
                TileState tile = game.State.Tiles[i];
                if (tile != null && tile.Coord == result.TargetTile)
                {
                    targetTileIndex = i;
                    break;
                }
            }
            if (targetTileIndex < 0) return;

            cues.Add(new FloatingCue
            {
                TileIndex = targetTileIndex,
                Text = result.AttackersWon
                    ? (result.TerritoryCaptured ? "승리 · 점령" : "공격 승리")
                    : "공격 실패",
                Color = result.AttackersWon ? GuardianTheme.Success : GuardianTheme.Danger,
                StartedAt = Time.unscaledTime,
                Duration = GuardianPlayerSettings.ReduceMotion ? 1.25f : 2.15f,
            });
        }

        private void Unsubscribe()
        {
            if (game != null)
            {
                game.ProductionResolved -= HandleProductionResolved;
                game.StateChanged -= HandleStateChanged;
            }
        }

        private void EnsureStyle()
        {
            if (cueStyle != null) return;
            cueStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                font = GuardianTheme.GetKoreanFont(32),
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white },
            };
        }

        private static GuardianHexView FindView(GuardianHexView[] views, int tileIndex)
        {
            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null && views[i].Id == tileIndex) return views[i];
            }
            return null;
        }

        private static string GetResourceLabel(ResourceType resource)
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
    }
}
