using System;
using SealCatapult.Core;
using UnityEngine;

namespace SealCatapult.UI
{
    /// <summary>Pieces the daily-play popups share (GAME_DESIGN.md §13e): the ice panel fitted to the screen with its
    /// ribbon and X, the red count badge, and the ▶ rewarded-ad button.</summary>
    public static class Popup
    {
        const float RibbonRoom = 140f;   // the ribbon overhangs the panel's top

        /// <summary>A dimmed overlay holding a panel of <paramref name="size"/>, scaled down to fit short or narrow
        /// screens. Returns the overlay (destroy it to close); <paramref name="panel"/> gets the content.</summary>
        public static GameObject Open(Transform canvas, string title, Vector2 size, Action close, out Transform panel)
        {
            var overlay = UiKit.Overlay(canvas, title);
            var holder = UiKit.Place(UiKit.Node(overlay, "Fit"), UiKit.Center, Vector2.zero, Vector2.zero);
            Vector2 view = UiKit.CanvasSize();
            float fit = Mathf.Min(1f, Mathf.Min(view.y / (size.y + RibbonRoom), view.x / (size.x + 80f)));
            holder.localScale = new Vector3(fit, fit, 1f);
            panel = UiKit.Panel(holder, size).transform;
            panel.gameObject.AddComponent<PopIn>();
            UiKit.Ribbon(panel, title, Mathf.Min(760f, size.x - 120f), 60);
            UiKit.CloseButton(panel, close);
            return overlay.gameObject;
        }

        /// <summary>A red pill with a number on a button's top-right corner: something waits there. The number, not only
        /// the colour, says so.</summary>
        public static void Badge(Transform button, int count)
        {
            if (count <= 0) return;
            // ui_bar is the solid white tintable bar; ui_pill is a see-through HUD glass and read grey on the emulator (QA 08/12).
            // Inside the corner, not past it: the right rail's buttons end near the screen edge.
            var dot = UiKit.Image(button, "ui_bar", UiKit.TopRight, new Vector2(-4, 14), new Vector2(64, 64));
            dot.type = UnityEngine.UI.Image.Type.Sliced;
            dot.preserveAspect = false;
            dot.color = UiKit.Danger;
            dot.raycastTarget = false;
            var label = UiKit.Text(dot.transform, count.ToString(), 40, UiKit.Center, new Vector2(0, 2), new Vector2(60, 56), Color.white,
                TMPro.TextAlignmentOptions.Center, true);
            label.raycastTarget = false;
            var pulse = dot.gameObject.AddComponent<Bob>();
            pulse.pulse = true;
            pulse.speed = 4f;
        }

        /// <summary>True while a rewarded ad from <see cref="AdButton"/> is up or its reward is on its way: popups ignore
        /// Close, Back and their plain Collect, so the watched reward always lands (and is never claimed twice).
        /// Stale after <see cref="BusyTimeout"/>: an SDK that never says the ad closed must not lock the popups for good
        /// (the reward, if it still comes, is paid anyway).</summary>
        public static bool AdBusy => busy && Time.realtimeSinceStartup - busySince < BusyTimeout;

        const float BusyTimeout = 120f;
        static bool busy;
        static float busySince;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => busy = false;

        /// <summary>The ▶ button of an opt-in rewarded ad: says "Ad" in its label and shows the play mark. A second tap
        /// while an ad is up does nothing. <paramref name="result"/> always gets whether the reward was earned, even when
        /// the button is gone by then: pay the reward first, then touch the view only if it still exists.</summary>
        public static UnityEngine.UI.Button AdButton(Transform parent, string label, Vector2 anchor, Vector2 position, Vector2 size,
            string placement, Action<bool> result) =>
            UiKit.Button(parent, label, ButtonStyle.Warm, anchor, position, size, () =>
            {
                if (AdBusy) return;
                busy = true;
                busySince = Time.realtimeSinceStartup;
                try
                {
                    Ads.AdMob.ShowRewarded(placement, earned =>
                    {
                        busy = false;
                        result(earned);
                    });
                }
                catch (Exception e)
                {
                    Debug.LogError($"[SealCatapult] rewarded ad ({placement}) failed to show: {e}");
                    if (!busy) return;   // the callback already ran: the exception came from the caller's own result
                    busy = false;
                    result(false);
                }
            }, "glyph_play");
    }
}
