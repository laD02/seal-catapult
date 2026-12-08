using System;
using SealCatapult.Core;
using SealCatapult.Progress;
using TMPro;
using UnityEngine;

namespace SealCatapult.UI
{
    /// <summary>
    /// The daily quests popup (GAME_DESIGN.md §13e): three rows, each the quest, its progress, and when done Claim or
    /// ▶ x2; a tick once taken. Rules in Progress/Quests.
    /// </summary>
    public class QuestsView : MonoBehaviour
    {
        static readonly Vector2 Size = new Vector2(1300, 760);
        const float RowWidth = 1140f, RowHeight = 124f, RowPitch = 140f, RowTop = -130f;   // rows a touch area apart

        Transform canvas;
        Action onChanged;
        GameObject overlay;
        string note;
        int day;   // the day this popup shows: a midnight passing while it is open must not change what a tap pays

        public static QuestsView Show(Transform canvas, Action onChanged)
        {
            var view = canvas.gameObject.AddComponent<QuestsView>();
            view.canvas = canvas;
            view.onChanged = onChanged;
            view.day = Daily.Today;
            view.Build();
            return view;
        }

        /// <summary>Closes, unless a rewarded ad is still on its way. False when it stayed open.</summary>
        public bool Close()
        {
            if (Popup.AdBusy) return false;
            if (overlay != null) Destroy(overlay);
            Destroy(this);
            return true;
        }

        void Build()
        {
            if (overlay != null) Destroy(overlay);
            var data = SaveSystem.Data;
            Quests.Roll(data, day);
            overlay = Popup.Open(canvas, Loc.T("quests_title"), Size, () => Close(), out var panel);
            // Top-anchored y is the top edge (UiKit.Place pivots on the anchor): rows end at -534, the footer under them.
            for (int i = 0; i < Quests.Count; i++) Row(panel, data, i, RowTop - i * RowPitch);
            string footer = string.IsNullOrEmpty(note) ? "quests_tomorrow" : note;
            UiKit.Text(panel, Loc.T(footer), 38, UiKit.Top, new Vector2(0, -552), new Vector2(1100, 56),
                string.IsNullOrEmpty(note) ? UiKit.Ink : Color.white, TextAlignmentOptions.Center, !string.IsNullOrEmpty(note)).raycastTarget = false;
            UiKit.Button(panel, Loc.T("back"), ButtonStyle.Teal, UiKit.Bottom, new Vector2(0, 30), new Vector2(340, 100), () => Close(), "glyph_back");
        }

        void Row(Transform panel, SaveData data, int slot, float y)
        {
            var bar = UiKit.Image(panel, "ui_row", UiKit.Top, new Vector2(0, y), new Vector2(RowWidth, RowHeight));
            bar.type = UnityEngine.UI.Image.Type.Sliced;
            bar.preserveAspect = false;
            bar.raycastTarget = false;
            var row = bar.transform;
            int goal = Quests.Goal(data, slot);
            bool done = Quests.Done(data, slot), claimed = Quests.Claimed(data, slot);
            UiKit.Image(row, "row_star", new Vector2(0f, 0.5f), new Vector2(24, 0), new Vector2(92, 92)).raycastTarget = false;
            var label = UiKit.Text(row, Loc.T("quest_" + Quests.Kind(data, slot), goal), 40, new Vector2(0f, 0.5f), new Vector2(130, 2),
                new Vector2(416, RowHeight - 10), UiKit.Ink, TextAlignmentOptions.Left);
            label.enableAutoSizing = true;
            label.fontSizeMin = 24;
            label.fontSizeMax = 40;
            label.raycastTarget = false;
            // Progress as numbers ("12/25"), so it reads without colour.
            UiKit.Text(row, $"{data.questProgress[slot]}/{goal}", 42, new Vector2(0f, 0.5f), new Vector2(556, 2), new Vector2(130, 70),
                UiKit.Accent, TextAlignmentOptions.Center, true).raycastTarget = false;
            if (claimed)
            {
                UiKit.Image(row, "mark_tick", new Vector2(1f, 0.5f), new Vector2(-60, 0), new Vector2(84, 76)).raycastTarget = false;
                bar.color = new Color(1f, 1f, 1f, 0.6f);
                return;
            }
            if (!done) return;
            UiKit.Button(row, Loc.T("collect_n", Quests.Reward), ButtonStyle.Gold, new Vector2(1f, 0.5f), new Vector2(-250, 0),
                new Vector2(200, 100), () =>
                {
                    if (!Popup.AdBusy) Take(slot, false);   // a ▶ x2 already on its way claims it itself
                });
            Popup.AdButton(row, Loc.T("ad_double"), new Vector2(1f, 0.5f), new Vector2(-14, 0), new Vector2(220, 100), "quest", earned =>
            {
                if (earned)
                {
                    Take(slot, true);
                    return;
                }
                if (this == null) return;
                note = "ad_none";
                Build();
            });
        }

        void Take(int slot, bool doubled)
        {
            if (Quests.Claim(SaveSystem.Data, day, slot, doubled) <= 0) return;
            SaveSystem.Save();
            AudioManager.Sfx("star");
            onChanged?.Invoke();
            if (this == null) return;
            note = null;
            Build();
        }
    }
}
