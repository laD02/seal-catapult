using System;
using SealCatapult.Core;
using SealCatapult.Progress;
using TMPro;
using UnityEngine;

namespace SealCatapult.UI
{
    /// <summary>
    /// The daily gift popup (GAME_DESIGN.md §13e): the week's seven days with their stars, the streak, Collect or ▶ x2, and
    /// ▶ "keep streak" when exactly one day was missed. Rules in Progress/Daily. Positions: a Top-anchored y is the top edge
    /// (UiKit.Place pivots on the anchor).
    /// </summary>
    public class DailyView : MonoBehaviour
    {
        const float Width = 1300f, Height = 760f, RescueRow = 130f;   // the rescue line needs its own row above the buttons
        const float CellTop = -210f, CellPitch = 158f;
        static readonly Vector2 CellSize = new Vector2(140, 200);

        Transform canvas;
        Action onChanged;
        GameObject overlay;
        string note;
        int day;   // the day this popup shows: a midnight passing while it is open must not change what a tap pays

        /// <summary>Opens over <paramref name="canvas"/>; <paramref name="onChanged"/> runs after stars were added.</summary>
        public static DailyView Show(Transform canvas, Action onChanged)
        {
            var view = canvas.gameObject.AddComponent<DailyView>();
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
            bool ready = Daily.GiftReady(data, day);
            bool rescue = ready && Daily.CanRescue(data, day);
            // The streak this gift makes, and where today sits in the week of gifts.
            int streak = ready ? Daily.NextStreak(data, day) : data.giftStreak;
            int todayCell = (Mathf.Max(1, streak) - 1) % Daily.GiftStars.Length;
            float height = Height + (rescue ? RescueRow : 0f);
            overlay = Popup.Open(canvas, Loc.T("daily_gift"), new Vector2(Width, height), () => Close(), out var panel);

            int shownStreak = ready ? (rescue ? data.giftStreak : streak - 1) : data.giftStreak;
            UiKit.Text(panel, Loc.T("streak_n", shownStreak), 46, UiKit.Top, new Vector2(0, -120), new Vector2(900, 64),
                Color.white, TextAlignmentOptions.Center, true).raycastTarget = false;

            for (int i = 0; i < Daily.GiftStars.Length; i++)
                Cell(panel, i, i < todayCell || (i == todayCell && !ready), i == todayCell && ready);

            if (!string.IsNullOrEmpty(note))
                UiKit.Text(panel, Loc.T(note), 40, UiKit.Top, new Vector2(0, -445), new Vector2(1100, 60), Color.white,
                    TextAlignmentOptions.Center, true).raycastTarget = false;
            if (rescue)
            {
                var ask = UiKit.Text(panel, Loc.T("streak_missed", data.giftStreak), 38, UiKit.Top, new Vector2(-220, -520), new Vector2(680, 110),
                    Color.white, TextAlignmentOptions.Center, true);
                ask.fontSizeMin = 26;
                ask.raycastTarget = false;
                Popup.AdButton(panel, Loc.T("ad_keep_streak"), UiKit.Top, new Vector2(360, -520), new Vector2(400, 110), "rescue", earned =>
                {
                    bool kept = earned && Daily.Rescue(SaveSystem.Data, day);
                    if (kept) SaveSystem.Save();
                    if (this == null) return;
                    note = kept ? "streak_kept" : earned ? null : "ad_none";
                    Build();
                });
            }
            if (ready)
            {
                UiKit.Button(panel, Loc.T("collect_n", Daily.GiftFor(streak)), ButtonStyle.Gold, UiKit.Bottom, new Vector2(-230, 40),
                    new Vector2(400, 120), () =>
                    {
                        if (!Popup.AdBusy) Take(false);   // a ▶ x2 already on its way claims the gift itself
                    }, "star_full");
                Popup.AdButton(panel, Loc.T("ad_double"), UiKit.Bottom, new Vector2(230, 40), new Vector2(400, 120), "gift", earned =>
                {
                    if (earned)
                    {
                        Take(true);
                        return;
                    }
                    if (this == null) return;
                    note = "ad_none";
                    Build();
                });
            }
            else
            {
                UiKit.Text(panel, Loc.T("gift_tomorrow"), 40, UiKit.Top, new Vector2(0, -520), new Vector2(1100, 60), UiKit.Ink).raycastTarget = false;
                UiKit.Button(panel, Loc.T("back"), ButtonStyle.Teal, UiKit.Bottom, new Vector2(0, 40), new Vector2(340, 110), () => Close(), "glyph_back");
            }
        }

        /// <summary>One day of the week: its number, the star with the gift, a tick once taken; today is larger, on gold.</summary>
        static void Cell(Transform panel, int i, bool taken, bool isToday)
        {
            var at = new Vector2((i - (Daily.GiftStars.Length - 1) * 0.5f) * CellPitch, CellTop);
            Vector2 size = isToday ? CellSize * 1.08f : CellSize;
            var card = UiKit.Image(panel, isToday ? "ui_button_gold" : "ui_card", UiKit.Top, at, size);
            card.type = UnityEngine.UI.Image.Type.Sliced;
            card.preserveAspect = false;
            card.raycastTarget = false;
            if (isToday) card.gameObject.AddComponent<Bob>().pulse = true;
            var t = card.transform;
            // Under the card's snow cap (QA 08/12: at -10 the label sat on the snow): label 30..74 from the top, star 80..144.
            var label = UiKit.Text(t, Loc.T("day_n", i + 1), 30, UiKit.Top, new Vector2(0, -30), new Vector2(size.x - 10, 44), Color.white,
                TextAlignmentOptions.Center, true);
            label.fontSizeMin = 20;
            label.raycastTarget = false;
            bool big = i == Daily.GiftStars.Length - 1;
            var star = UiKit.Image(t, "star_full", UiKit.Center, new Vector2(0, -12), big ? new Vector2(84, 84) : new Vector2(64, 64));
            star.raycastTarget = false;
            UiKit.Text(t, "+" + Daily.GiftStars[i], 40, UiKit.Bottom, new Vector2(0, 8), new Vector2(size.x - 10, 52), Color.white,
                TextAlignmentOptions.Center, true).raycastTarget = false;
            if (!taken) return;
            card.color = new Color(1f, 1f, 1f, 0.55f);
            star.color = new Color(1f, 1f, 1f, 0.55f);
            UiKit.Image(t, "mark_tick", UiKit.Center, new Vector2(0, -12), new Vector2(84, 76)).raycastTarget = false;   // a shape, not only the fade
        }

        /// <summary>Pays the gift (also after the popup was closed under a ▶ x2), then refreshes what is still on screen.</summary>
        void Take(bool doubled)
        {
            int stars = Daily.Claim(SaveSystem.Data, day, doubled);
            if (stars <= 0) return;
            Reminder.AskOnce();   // the first gift: from now on a reminder is worth something to the player
            SaveSystem.Save();
            AudioManager.Sfx("star");
            onChanged?.Invoke();
            if (this == null) return;
            note = null;
            Build();
        }
    }
}
