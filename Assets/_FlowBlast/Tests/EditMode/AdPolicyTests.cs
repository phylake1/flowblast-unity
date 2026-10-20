using NUnit.Framework;

namespace FlowBlast.Core.Tests
{
    public class AdPolicyTests
    {
        private static AdPolicy NewPolicy(int played = 0)
        {
            return new AdPolicy(played)
            {
                GracePeriodGames = 3,
                GamesBetweenInterstitials = 2,
                MinSecondsBetweenInterstitials = 120,
                MinSecondsAfterRewarded = 60
            };
        }

        [Test]
        public void FirstGames_AreAdFree()
        {
            AdPolicy policy = NewPolicy();

            for (int i = 0; i < 3; i++)
            {
                policy.RecordGameOver();
                Assert.IsFalse(policy.ShouldShowInterstitial(1000 + i), $"oyun {i + 1} reklamsiz olmali");
            }

            policy.RecordGameOver(); // 4. oyun
            Assert.IsTrue(policy.ShouldShowInterstitial(1000));
        }

        [Test]
        public void AfterAnAd_WaitsForEnoughGames()
        {
            AdPolicy policy = NewPolicy(played: 10);
            policy.RecordGameOver();
            policy.RecordGameOver();
            Assert.IsTrue(policy.ShouldShowInterstitial(1000));

            policy.RecordInterstitialShown(1000);
            policy.RecordGameOver();
            Assert.IsFalse(policy.ShouldShowInterstitial(5000), "sadece 1 oyun gecti");

            policy.RecordGameOver();
            Assert.IsTrue(policy.ShouldShowInterstitial(5000));
        }

        [Test]
        public void AfterAnAd_WaitsForEnoughTime()
        {
            AdPolicy policy = NewPolicy(played: 10);
            policy.RecordGameOver();
            policy.RecordGameOver();
            policy.RecordInterstitialShown(1000);
            policy.RecordGameOver();
            policy.RecordGameOver();

            Assert.IsFalse(policy.ShouldShowInterstitial(1000 + 119));
            Assert.IsTrue(policy.ShouldShowInterstitial(1000 + 120));
        }

        [Test]
        public void RewardedAd_SuppressesInterstitialForAWhile()
        {
            AdPolicy policy = NewPolicy(played: 10);
            policy.RecordGameOver();
            policy.RecordGameOver();
            policy.RecordRewardedShown(500);

            Assert.IsFalse(policy.ShouldShowInterstitial(500 + 59));
            Assert.IsTrue(policy.ShouldShowInterstitial(500 + 60));
        }

        [Test]
        public void GamesPlayed_IsCounted()
        {
            AdPolicy policy = NewPolicy(played: 7);
            policy.RecordGameOver();
            Assert.AreEqual(8, policy.TotalGamesPlayed);
        }
    }
}
