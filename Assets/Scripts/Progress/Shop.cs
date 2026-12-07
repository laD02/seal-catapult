using System.Linq;
using SealCatapult.Core;

namespace SealCatapult.Progress
{
    /// <summary>Star wallet for the skin shop. Stars are earned, never consumed from levels.</summary>
    public static class Shop
    {
        public static int TotalStars(SaveData data) => data.stars.Sum();

        public static int AvailableStars(SaveData data) => TotalStars(data) - data.spentStars;
    }
}
