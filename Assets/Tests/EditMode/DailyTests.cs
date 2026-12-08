using System;
using System.Linq;
using NUnit.Framework;
using SealCatapult.Core;
using SealCatapult.Progress;

namespace SealCatapult.Tests
{
    /// <summary>Daily gift, streak, quests, shop ads and the bonus-star wallet (GAME_DESIGN.md §13e).</summary>
    public class DailyTests
    {
        const int Day = 9000;

        [Test]
        public void FirstGiftStartsTheStreakAndPaysDayOne()
        {
            var d = new SaveData();
            Assert.IsTrue(Daily.GiftReady(d, Day));
            Assert.AreEqual(Daily.GiftStars[0], Daily.Claim(d, Day, false));
            Assert.AreEqual(1, d.giftStreak);
            Assert.IsFalse(Daily.GiftReady(d, Day), "one gift a day");
            Assert.AreEqual(0, Daily.Claim(d, Day, false));
        }

        [Test]
        public void ConsecutiveDaysWalkTheWeekAndWrap()
        {
            var d = new SaveData();
            for (int i = 0; i < 8; i++)
                Assert.AreEqual(Daily.GiftStars[i % 7], Daily.Claim(d, Day + i, false), $"day {i + 1}");
            Assert.AreEqual(8, d.giftStreak);
            Assert.AreEqual(8, d.bestStreak);
            Assert.AreEqual(Daily.GiftStars.Sum() + Daily.GiftStars[0], d.bonusStars);
        }

        [Test]
        public void AdDoublesTheGift()
        {
            var d = new SaveData();
            Assert.AreEqual(2 * Daily.GiftStars[0], Daily.Claim(d, Day, true));
        }

        [Test]
        public void OneMissedDayCanBeRescuedTwoCannot()
        {
            var d = new SaveData();
            Daily.Claim(d, Day, false);
            Daily.Claim(d, Day + 1, false);
            Assert.IsTrue(Daily.CanRescue(d, Day + 3));
            Assert.IsFalse(Daily.CanRescue(d, Day + 4), "two days missed");
            Daily.Rescue(d, Day + 3);
            Daily.Claim(d, Day + 3, false);
            Assert.AreEqual(3, d.giftStreak, "the rescued streak carries on");

            var lost = new SaveData();
            Daily.Claim(lost, Day, false);
            Daily.Claim(lost, Day + 1, false);
            Daily.Claim(lost, Day + 3, false);
            Assert.AreEqual(1, lost.giftStreak, "no rescue: back to day one");
        }

        [Test]
        public void AOneDayStreakIsNotWorthARescue() =>
            Assert.IsFalse(Daily.CanRescue(new SaveData { giftDay = Day, giftStreak = 1 }, Day + 2));

        [Test]
        public void AClockSetBackGivesNoGift()
        {
            var d = new SaveData();
            Daily.Claim(d, Day, false);
            Assert.IsFalse(Daily.GiftReady(d, Day - 5));
        }

        [Test]
        public void ShopAdsPayAStarAFewTimesADay()
        {
            var d = new SaveData();
            for (int i = 0; i < Daily.AdStarsPerDay; i++) Assert.IsTrue(Daily.TakeAdStar(d, Day));
            Assert.IsFalse(Daily.TakeAdStar(d, Day), "used up today");
            Assert.AreEqual(Daily.AdStarsPerDay, Daily.AdStarsLeft(d, Day + 1), "a new day refills");
            Assert.AreEqual(Daily.AdStarsPerDay * Daily.AdStarReward, d.bonusStars);
        }

        [Test]
        public void FlippingTheDateBackRefillsNothing()
        {
            var d = new SaveData();
            for (int i = 0; i < Daily.AdStarsPerDay; i++) Daily.TakeAdStar(d, Day);
            Assert.AreEqual(0, Daily.AdStarsLeft(d, Day - 1), "shop ads");
            Quests.Roll(d, Day);
            for (int i = 0; i < 10; i++) Quests.Record(d, Day, true, 3, true, 10, new[] { 3, 3 });
            Quests.Claim(d, Day, 0, false);
            Assert.AreEqual(Quests.Count - 1, Quests.ToClaim(d, Day - 1), "the claimed quest stays claimed");
        }

        [Test]
        public void ARescueAfterMidnightPassedDoesNothing()
        {
            var d = new SaveData();
            Daily.Claim(d, Day, false);
            Daily.Claim(d, Day + 1, false);
            Assert.IsFalse(Daily.Rescue(d, Day + 4));
            Assert.AreEqual(Day + 1, d.giftDay);
        }

        [Test]
        public void AnOldSaveWithoutDailyFieldsGetsDefaults()
        {
            var d = UnityEngine.JsonUtility.FromJson<SaveData>("{\"version\":1,\"stars\":[3,2],\"spentStars\":0}");
            d.Normalize();
            Assert.AreEqual(-1, d.giftDay);
            Assert.IsTrue(Daily.GiftReady(d, Day));
            Assert.AreEqual(0, d.bonusStars);
            Assert.AreEqual(Daily.AdStarsPerDay, Daily.AdStarsLeft(d, Day));
        }

        [Test]
        public void TheReminderWaitsForTheDayAClockSetBackOpensTheGift()
        {
            var d = new SaveData();
            Daily.Claim(d, Day + 5, false);   // taken while the clock was ahead
            Assert.AreEqual(Daily.DayStart(Day + 6).AddHours(19), Reminder.NextGift(d, Day, Daily.DayStart(Day).AddHours(9)).at);
        }

        [Test]
        public void BonusStarsAreSpendableAndSurviveALoad()
        {
            var d = new SaveData { bonusStars = 5, skins = new[] { "fit_pirate" } };
            d.Normalize();
            int price = Skins.Find("fit_pirate").price;
            Assert.AreEqual(price, d.spentStars, "a skin bought with bonus stars stays paid for");
            Assert.AreEqual(5 - price, Shop.AvailableStars(d));
        }

        [Test]
        public void ABadSaveCannotOverfillTheWallet()
        {
            var d = UnityEngine.JsonUtility.FromJson<SaveData>("{\"bonusStars\":-4,\"questIds\":[99,0,1],\"questProgress\":[1],\"giftStreak\":-2}");
            d.Normalize();
            Assert.AreEqual(0, d.bonusStars);
            Assert.AreEqual(0, d.giftStreak);
            Assert.AreEqual(-1, d.questDay, "a broken quest set is rolled again");
            Assert.AreEqual(0, Quests.ToClaim(d, Day));
            Assert.AreEqual(Quests.Count, d.questIds.Length);
        }

        [Test]
        public void TheSameDayRollsTheSameThreeDifferentQuests()
        {
            var a = new SaveData();
            var b = new SaveData();
            Quests.Roll(a, Day);
            Quests.Roll(b, Day);
            CollectionAssert.AreEqual(a.questIds, b.questIds);
            Assert.AreEqual(Quests.Count, a.questIds.Select(id => Quests.Pool[id].kind).Distinct().Count());
            for (int day = Day; day < Day + 60; day++)
            {
                var c = new SaveData();
                Quests.Roll(c, day);
                Assert.AreEqual(Quests.Count, c.questIds.Select(id => Quests.Pool[id].kind).Distinct().Count(), $"day {day}");
            }
        }

        [Test]
        public void EveryQuestHasItsText()
        {
            foreach (QuestKind kind in Enum.GetValues(typeof(QuestKind)))
                Assert.IsTrue(Loc.Has("quest_" + kind), kind.ToString());
        }

        [Test]
        public void QuestsCountAttemptsAndPayOnce()
        {
            var d = new SaveData();
            Quests.Roll(d, Day);
            for (int i = 0; i < 10; i++) Quests.Record(d, Day, true, 3, true, 10, new[] { 3, 4, 1 });
            Assert.AreEqual(Quests.Count, Quests.ToClaim(d, Day), "a strong day finishes every kind");
            Assert.AreEqual(Quests.Reward, Quests.Claim(d, Day, 0, false));
            Assert.AreEqual(0, Quests.Claim(d, Day, 0, false), "paid once");
            Assert.AreEqual(2 * Quests.Reward, Quests.Claim(d, Day, 1, true));
            Assert.AreEqual(1, Quests.ToClaim(d, Day));
        }

        [Test]
        public void ALostAttemptOnlyCountsItsBears()
        {
            var d = new SaveData();
            Quests.Roll(d, Day);
            Quests.Record(d, Day, false, 0, false, 5, new[] { 3 });
            for (int i = 0; i < Quests.Count; i++)
            {
                var kind = Quests.Kind(d, i);
                int expect = kind == QuestKind.Bears ? 5 : kind == QuestKind.Combo ? 1 : 0;
                Assert.AreEqual(expect, d.questProgress[i], kind.ToString());
            }
        }

        [Test]
        public void YesterdaysQuestsAreGoneTomorrow()
        {
            var d = new SaveData();
            Quests.Roll(d, Day);
            for (int i = 0; i < 10; i++) Quests.Record(d, Day, true, 3, true, 10, new[] { 3, 3 });
            Assert.AreEqual(0, Quests.ToClaim(d, Day + 1), "unclaimed rewards end with their day");
        }

        [Test]
        public void TheGiftReminderFiresTonightOrTomorrowAtSeven()
        {
            var d = new SaveData();
            DateTime morning = Daily.DayStart(Day).AddHours(9);
            Assert.AreEqual(Daily.DayStart(Day).AddHours(19), Reminder.NextGift(d, Day, morning).at, "gift waiting: tonight");
            Daily.Claim(d, Day, false);
            var (at, streak) = Reminder.NextGift(d, Day, morning);
            Assert.AreEqual(Daily.DayStart(Day + 1).AddHours(19), at, "taken: tomorrow");
            Assert.AreEqual(1, streak);
            Assert.AreEqual(Daily.DayStart(Day + 1).AddHours(19), Reminder.NextGift(new SaveData(), Day, morning.AddHours(12)).at, "past seven: tomorrow");
        }
    }
}
