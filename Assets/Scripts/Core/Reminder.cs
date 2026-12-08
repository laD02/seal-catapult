using System;
using SealCatapult.Progress;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Notifications.Android;
#endif

namespace SealCatapult.Core
{
    /// <summary>
    /// Local "come back" notifications (GAME_DESIGN.md §13e): while the game is away, one at 19:00 for the daily gift and
    /// one three days later. Opening the game clears them. The Android 13 permission is asked once, when the player takes
    /// a daily gift for the first time (never at launch). Android only; nothing in the Editor.
    /// </summary>
    public class Reminder : MonoBehaviour
    {
        const string Channel = "daily";
        const int EveningHour = 19;
        const int NudgeDays = 3;

        static Reminder instance;

        /// <summary>From Boot: clears what was scheduled and watches for the game going to the background.</summary>
        public static void Init()
        {
            if (instance != null) return;
            var go = new GameObject("Reminder");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Reminder>();
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AndroidNotificationCenter.Initialize();
                AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel(Channel, Loc.T("notify_channel"),
                    Loc.T("notify_channel"), Importance.Default));
                AndroidNotificationCenter.CancelAllNotifications();
            }
            catch (Exception e) { Debug.LogError($"[SealCatapult] notifications unavailable: {e}"); }
#endif
        }

        /// <summary>Asks Android 13+ for the permission, once per install (the first daily gift taken). The caller saves.</summary>
        public static void AskOnce()
        {
            var data = SaveSystem.Data;
            if (data.askedNotify) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (AndroidNotificationCenter.UserPermissionToPost != PermissionStatus.Allowed) new PermissionRequest();
                data.askedNotify = true;   // only once the request went out: a failed one is asked again next gift
            }
            catch (Exception e) { Debug.LogError($"[SealCatapult] notification permission: {e}"); }
#else
            data.askedNotify = true;
#endif
        }

        void OnApplicationPause(bool paused) => Reschedule(paused);

        void OnApplicationQuit() => Reschedule(true);

        static void Reschedule(bool away)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                AndroidNotificationCenter.CancelAllNotifications();
                var data = SaveSystem.Data;
                if (!away || !data.askedNotify) return;   // a player never asked has not met the daily gift yet
                var status = AndroidNotificationCenter.UserPermissionToPost;
                if (status != PermissionStatus.Allowed)
                {
                    Debug.Log($"[SealCatapult] no reminder: notifications {status}");
                    return;
                }
                var (at, streak) = NextGift(data, Daily.Today, DateTime.Now);
                string text = streak >= 2 ? Loc.T("notify_streak", streak) : Loc.T("notify_gift");
                Send(Loc.T("notify_title"), text, at);
                Send(Loc.T("notify_title"), Loc.T("notify_miss"), at.AddDays(NudgeDays));
            }
            catch (Exception e) { Debug.LogError($"[SealCatapult] reminder not scheduled: {e}"); }
#endif
        }

        /// <summary>When the gift reminder fires: 19:00 on the first day the next gift opens (today while it waits, the
        /// day after the one taken otherwise, later on a clock set back), never in the past. Also the streak that gift
        /// would carry on (0 when it would start again).</summary>
        public static (DateTime at, int streak) NextGift(SaveData data, int today, DateTime now)
        {
            int opens = Math.Max(today, data.giftDay + 1);
            DateTime at = Daily.DayStart(opens).AddHours(EveningHour);
            if (at <= now) at = at.AddDays(1);
            int day = (at.Date - Daily.DayStart(0)).Days;
            int streak = day == data.giftDay + 1 ? data.giftStreak : 0;
            return (at, streak);
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static void Send(string title, string text, DateTime at)
        {
            var n = new AndroidNotification(title, text, at) { SmallIcon = "icon_small", LargeIcon = "icon_large" };
            AndroidNotificationCenter.SendNotification(n, Channel);
        }
#endif
    }
}
