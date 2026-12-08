using System.Linq;
using SealCatapult.Core;

namespace SealCatapult.Progress
{
    /// <summary>Star wallet for the skin shop: stars earned in levels plus bonus stars (gifts, quests, chests, ads,
    /// GAME_DESIGN.md §13e), minus what the skins cost. Level stars themselves are never consumed.</summary>
    public static class Shop
    {
        public static int TotalStars(SaveData data) => data.stars.Sum();

        /// <summary>Everything ever put in the wallet.</summary>
        public static int Income(SaveData data) => TotalStars(data) + data.bonusStars;

        public static int AvailableStars(SaveData data) => Income(data) - data.spentStars;
    }
}
