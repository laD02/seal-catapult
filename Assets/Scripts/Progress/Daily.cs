using System;
using SealCatapult.Core;

namespace SealCatapult.Progress
{
    /// <summary>
    /// The daily gift, its streak and the shop's "+1 star" ads (GAME_DESIGN.md §13e). Pure rules on <see cref="SaveData"/>
    /// with the day passed in, so EditMode tests cover every case; callers persist.
    /// </summary>
    public static class Daily
    {
        /// <summary>Stars by the streak's day, 1..7, then again from day 1 of the next week.</summary>
        public static readonly int[] GiftStars = { 1, 1, 2, 1, 2, 2, 4 };
        public const int AdStarsPerDay = 3;
        public const int AdStarReward = 1;
        static readonly DateTime Epoch = new DateTime(2000, 1, 1);

        /// <summary>Today as a local calendar day number (the phone's clock: a player's "day" is their own).</summary>
        public static int Today => (int)(DateTime.Now.Date - Epoch).TotalDays;

        /// <summary>The local time day <paramref name="day"/> starts.</summary>
        public static DateTime DayStart(int day) => Epoch.AddDays(day);

        /// <summary>A clock set back shows no gift until it passes the day already taken.</summary>
        public static bool GiftReady(SaveData d, int today) => today > d.giftDay;

        /// <summary>Exactly one day was missed on a streak worth keeping: an ad can fill the gap.</summary>
        public static bool CanRescue(SaveData d, int today) => d.giftStreak >= 2 && today == d.giftDay + 2;

        /// <summary>The streak the gift taken today makes.</summary>
        public static int NextStreak(SaveData d, int today) => today == d.giftDay + 1 ? d.giftStreak + 1 : 1;

        public static int GiftFor(int streak) => GiftStars[(Math.Max(1, streak) - 1) % GiftStars.Length];

        /// <summary>Fills the one missed day (the rescue ad was watched): the streak carries on, no gift for that day.
        /// False when there was nothing to rescue (midnight passed while the ad played).</summary>
        public static bool Rescue(SaveData d, int today)
        {
            if (!CanRescue(d, today)) return false;
            d.giftDay = today - 1;
            return true;
        }

        /// <summary>Takes today's gift (twice the stars after a watched ad). Returns the stars added; 0 when already taken.</summary>
        public static int Claim(SaveData d, int today, bool doubled)
        {
            if (!GiftReady(d, today)) return 0;
            d.giftStreak = NextStreak(d, today);
            d.giftDay = today;
            d.bestStreak = Math.Max(d.bestStreak, d.giftStreak);
            int stars = GiftFor(d.giftStreak) * (doubled ? 2 : 1);
            d.bonusStars += stars;
            return stars;
        }

        /// <summary>A clock set back keeps the later day's count: flipping the date must not refill the ads.</summary>
        public static int AdStarsLeft(SaveData d, int today) =>
            d.adStarsDay >= today ? Math.Max(0, AdStarsPerDay - d.adStarsUsed) : AdStarsPerDay;

        /// <summary>Pays one watched shop ad. False when today's ads are used up.</summary>
        public static bool TakeAdStar(SaveData d, int today)
        {
            if (AdStarsLeft(d, today) <= 0) return false;
            if (d.adStarsDay < today)
            {
                d.adStarsDay = today;
                d.adStarsUsed = 0;
            }
            d.adStarsUsed++;
            d.bonusStars += AdStarReward;
            return true;
        }
    }
}
