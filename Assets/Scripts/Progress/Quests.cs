using System;
using System.Collections.Generic;
using SealCatapult.Core;

namespace SealCatapult.Progress
{
    public enum QuestKind { Bears, Wins, ThreeStars, Combo, Perfect }

    /// <summary>
    /// Three daily quests (GAME_DESIGN.md §13e; not "missions": "Mission N" names a level). The same day rolls the same
    /// set; progress counts every attempt from GameManager.Finish. Pure rules on <see cref="SaveData"/>; callers persist.
    /// </summary>
    public static class Quests
    {
        public const int Count = 3;
        public const int Reward = 1;
        /// <summary>Dives that knocked out this many bears or more count for <see cref="QuestKind.Combo"/>.</summary>
        public const int ComboBears = 3;

        /// <summary>The pool. Append only: saves keep indices into it.</summary>
        public static readonly (QuestKind kind, int goal)[] Pool =
        {
            (QuestKind.Bears, 25), (QuestKind.Bears, 40), (QuestKind.Wins, 3), (QuestKind.Wins, 5),
            (QuestKind.ThreeStars, 2), (QuestKind.Combo, 2), (QuestKind.Perfect, 1),
        };

        /// <summary>A new day's set, three different kinds, the same for everyone on that day.</summary>
        public static void Roll(SaveData d, int today)
        {
            // A clock set back keeps the later day's set: flipping the date must not reset what was claimed.
            if (d.questDay >= today && d.questIds.Length == Count) return;
            var random = new Random(unchecked((int)((uint)today * 2654435761u)));   // hashed: neighbouring seeds start alike
            var ids = new int[Count];
            var kinds = new HashSet<QuestKind>();
            for (int slot = 0; slot < Count; slot++)
            {
                int id;
                do id = random.Next(Pool.Length); while (kinds.Contains(Pool[id].kind));
                kinds.Add(Pool[id].kind);
                ids[slot] = id;
            }
            d.questDay = today;
            d.questIds = ids;
            d.questProgress = new int[Count];
            d.questClaimed = new int[Count];
        }

        /// <summary>Repairs a bad or old save: a broken set is rolled again on its next use.</summary>
        public static void Normalize(SaveData d)
        {
            bool ok = d.questIds != null && d.questProgress != null && d.questClaimed != null &&
                      d.questIds.Length == Count && d.questProgress.Length == Count && d.questClaimed.Length == Count;
            if (ok)
                for (int i = 0; i < Count; i++)
                    ok &= d.questIds[i] >= 0 && d.questIds[i] < Pool.Length;
            if (ok)
            {
                for (int i = 0; i < Count; i++)
                {
                    d.questProgress[i] = Math.Max(0, Math.Min(d.questProgress[i], Pool[d.questIds[i]].goal));
                    d.questClaimed[i] = d.questClaimed[i] != 0 ? 1 : 0;
                }
                return;
            }
            d.questDay = -1;
            d.questIds = new int[0];
            d.questProgress = new int[0];
            d.questClaimed = new int[0];
        }

        public static int Goal(SaveData d, int slot) => Pool[d.questIds[slot]].goal;

        public static QuestKind Kind(SaveData d, int slot) => Pool[d.questIds[slot]].kind;

        public static bool Done(SaveData d, int slot) => d.questProgress[slot] >= Goal(d, slot);

        public static bool Claimed(SaveData d, int slot) => d.questClaimed[slot] != 0;

        /// <summary>Quests done and not yet claimed today (the menu button's badge).</summary>
        public static int ToClaim(SaveData d, int today)
        {
            Roll(d, today);
            int n = 0;
            for (int i = 0; i < Count; i++)
                if (Done(d, i) && !Claimed(d, i)) n++;
            return n;
        }

        /// <summary>Counts one finished level attempt. Returns how many quests it completed.</summary>
        public static int Record(SaveData d, int today, bool won, int stars, bool perfect, int bears, IEnumerable<int> dives)
        {
            Roll(d, today);
            int combos = 0;
            if (dives != null)
                foreach (int n in dives)
                    if (n >= ComboBears) combos++;
            int finished = 0;
            for (int i = 0; i < Count; i++)
            {
                if (Done(d, i)) continue;
                int add = Kind(d, i) switch
                {
                    QuestKind.Bears => bears,
                    QuestKind.Wins => won ? 1 : 0,
                    QuestKind.ThreeStars => won && stars >= 3 ? 1 : 0,
                    QuestKind.Combo => combos,
                    QuestKind.Perfect => won && perfect ? 1 : 0,
                    _ => 0,
                };
                d.questProgress[i] = Math.Min(Goal(d, i), d.questProgress[i] + Math.Max(0, add));
                if (Done(d, i)) finished++;
            }
            return finished;
        }

        /// <summary>Takes a done quest's reward (twice after a watched ad). Returns the stars added; 0 when not claimable.</summary>
        public static int Claim(SaveData d, int today, int slot, bool doubled)
        {
            Roll(d, today);
            if (slot < 0 || slot >= Count || !Done(d, slot) || Claimed(d, slot)) return 0;
            d.questClaimed[slot] = 1;
            int stars = Reward * (doubled ? 2 : 1);
            d.bonusStars += stars;
            return stars;
        }
    }
}
