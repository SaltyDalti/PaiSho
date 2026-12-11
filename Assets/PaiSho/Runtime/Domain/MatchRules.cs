namespace PaiSho.Domain
{
    /// <summary>
    /// Match rule profile for the portfolio slice vs full house garden-life systems.
    /// </summary>
    /// <remarks>
    /// Default is <see cref="HouseExtrasEnabled"/> = false: core Pai Sho only
    /// (placement, movement, harmony, capture, ring victory, forfeit).
    /// Seasons calendar, momentum, wilt aging, echo ghosts, and related bonuses
    /// from <c>docs/RULES.md</c> §9 stay implemented but inactive until this
    /// flag is set true (or <see cref="EnableHouseExtras"/> is called).
    /// Design text and manager code are intentionally kept for easy restore.
    /// Player builds call <see cref="LockPlayerPortfolioCore"/> so enables are no-ops.
    /// </remarks>
    public static class MatchRules
    {
        private static bool houseExtrasEnabled;
        private static bool playerLocked;

        /// <summary>
        /// When false (portfolio default), seasons / momentum / wilt / echo extras are parked.
        /// Set true to restore house systems without deleting design or manager code.
        /// Ignored (stays false) after <see cref="LockPlayerPortfolioCore"/>.
        /// </summary>
        public static bool HouseExtrasEnabled
        {
            get => houseExtrasEnabled;
            set
            {
                if (playerLocked && value)
                    return;
                houseExtrasEnabled = value;
            }
        }

        /// <summary>True after <see cref="LockPlayerPortfolioCore"/> — enables are ignored.</summary>
        public static bool IsPlayerPortfolioLocked => playerLocked;

        /// <summary>Portfolio vertical slice: core rules only.</summary>
        public static void UsePortfolioCore() => HouseExtrasEnabled = false;

        /// <summary>Restore seasons, momentum, wilt, echo, and related bonuses.</summary>
        public static void EnableHouseExtras()
        {
            if (playerLocked)
                return;
            houseExtrasEnabled = true;
        }

        /// <summary>
        /// Ship player builds: force portfolio core and ignore later enables.
        /// Domain tests and editor/dev builds leave this unlocked.
        /// </summary>
        public static void LockPlayerPortfolioCore()
        {
            houseExtrasEnabled = false;
            playerLocked = true;
        }

        /// <summary>Editor, development builds, and tests may re-enable house extras experiments.</summary>
        public static void UnlockHouseExtrasForDev()
        {
            playerLocked = false;
        }
    }
}
