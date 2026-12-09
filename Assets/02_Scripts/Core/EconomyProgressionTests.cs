#if UNITY_EDITOR || UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using FindTheLover.Augments;
using FindTheLover.Augments.Data;

namespace FindTheLover.Core
{
    /// <summary>
    /// Co-Located QA Unit Tests (Stage 3 Economy Core):
    /// Validates Gold Wallet arithmetic, Augment Tier pricing (25G/55G/100G), probabilistic Augment Orb drop odds
    /// (15% normal / 45% Elite), Augment Offer Skip anti-softlock, and 1-Free -> Escalating Paid Campfire Revives.
    /// </summary>
    public class EconomyProgressionTests
    {
        private GameObject _walletGo;
        private PlayerGoldWallet _wallet;

        [SetUp]
        public void SetUp()
        {
            _walletGo = new GameObject("Test_PlayerGoldWallet");
            _wallet = _walletGo.AddComponent<PlayerGoldWallet>();
            _wallet.ResetForNewSurvival();
        }

        [TearDown]
        public void TearDown()
        {
            if (_walletGo != null)
            {
                Object.DestroyImmediate(_walletGo);
            }
        }

        [Test]
        public void TC_ECO_01_Wallet_AddAndSpendGold_PreventsOverdraftAndNegativeInput()
        {
            int lastBalance = -1;
            int lastDelta = 0;
            _wallet.OnGoldChanged += (bal, delta) =>
            {
                lastBalance = bal;
                lastDelta = delta;
            };

            _wallet.AddGold(40);
            Assert.AreEqual(40, _wallet.CurrentGold);
            Assert.AreEqual(40, lastBalance);
            Assert.AreEqual(40, lastDelta);

            // Negative or zero additions must be ignored
            _wallet.AddGold(-15);
            _wallet.AddGold(0);
            Assert.AreEqual(40, _wallet.CurrentGold);

            // Overdraft spend must fail cleanly with zero mutation
            Assert.IsFalse(_wallet.CanAfford(55));
            Assert.IsFalse(_wallet.TrySpendGold(55));
            Assert.AreEqual(40, _wallet.CurrentGold);

            // Exact affordable spend succeeds and emits negative delta
            Assert.IsTrue(_wallet.TrySpendGold(25));
            Assert.AreEqual(15, _wallet.CurrentGold);
            Assert.AreEqual(-25, lastDelta);
        }

        [Test]
        public void TC_ECO_02_AugmentPricing_MatchesBronzeSilverGoldTiers()
        {
            Assert.AreEqual(25, PlayerGoldWallet.GetAugmentCost(AugmentTier.Bronze));
            Assert.AreEqual(55, PlayerGoldWallet.GetAugmentCost(AugmentTier.Silver));
            Assert.AreEqual(100, PlayerGoldWallet.GetAugmentCost(AugmentTier.Gold));
        }

        [Test]
        public void TC_ECO_03_AugmentDropOdds_AreProbabilisticNotGuaranteedForElites()
        {
            // Standard enemy: 15% chance
            Assert.IsTrue(AugmentDropController.ShouldDropAugmentOrb(isElite: false, roll01: 0.149f));
            Assert.IsFalse(AugmentDropController.ShouldDropAugmentOrb(isElite: false, roll01: 0.151f));

            // Elite enemy: 45% chance (NOT 100%!)
            Assert.IsTrue(AugmentDropController.ShouldDropAugmentOrb(isElite: true, roll01: 0.449f));
            Assert.IsFalse(AugmentDropController.ShouldDropAugmentOrb(isElite: true, roll01: 0.451f));
            Assert.IsFalse(AugmentDropController.ShouldDropAugmentOrb(isElite: true, roll01: 0.99f));

            // Boundary guards: 0% never drops, 100% always drops
            Assert.IsFalse(AugmentDropController.ShouldDropAugmentOrb(isElite: true, roll01: 0.0f, eliteChance: 0f));
            Assert.IsTrue(AugmentDropController.ShouldDropAugmentOrb(isElite: true, roll01: 1.0f, eliteChance: 1f));
        }

        [Test]
        public void TC_ECO_04_AugmentSkipOffer_ClearsPendingStateAndPreventsSoftLock()
        {
            GameObject mgrGo = new GameObject("Test_AugmentManager");
            AugmentManager mgr = mgrGo.AddComponent<AugmentManager>();
            AugmentDataSO sampleAug = ScriptableObject.CreateInstance<AugmentDataSO>();
            sampleAug.augmentId = "test_bronze_power";
            sampleAug.displayName = "Test Bronze";
            sampleAug.tier = AugmentTier.Bronze;

            try
            {
                mgr.SetCatalog(new List<AugmentDataSO> { sampleAug });
                bool skippedEventFired = false;
                mgr.OnAugmentOfferSkipped += () => skippedEventFired = true;

                Assert.IsTrue(mgr.OfferAugmentSelection());
                Assert.IsTrue(mgr.IsSelectionPending);
                Assert.AreEqual(sampleAug, mgr.GetOfferedChoice(0));

                // Declining/skipping clears pending flag without applying any augment
                mgr.SkipCurrentOffer();
                Assert.IsTrue(skippedEventFired);
                Assert.IsFalse(mgr.IsSelectionPending);
                Assert.AreEqual(0, mgr.TotalActiveAugmentCount);

                // Subsequent offers can open cleanly after a skip
                Assert.IsTrue(mgr.OfferAugmentSelection());
            }
            finally
            {
                Object.DestroyImmediate(sampleAug);
                Object.DestroyImmediate(mgrGo);
            }
        }

        [Test]
        public void TC_ECO_05_CampfireRevive_FirstIsFree_SubsequentEscalateByPaidCountAndDay()
        {
            // 1st death: FREE (0G)
            Assert.AreEqual(0, _wallet.GetNextReviveCost(currentDay: 1));
            Assert.IsTrue(_wallet.CanReviveAtCampfire(currentDay: 1));
            Assert.IsTrue(_wallet.TryConsumeRevive(currentDay: 1, out int spent1));
            Assert.AreEqual(0, spent1);
            Assert.AreEqual(0, _wallet.FreeRevivesRemaining);
            Assert.AreEqual(0, _wallet.PaidReviveCount);

            // 2nd death on Day 1: 30 + (0 * 35) + (1 * 10) = 40G
            Assert.AreEqual(40, _wallet.GetNextReviveCost(currentDay: 1));
            _wallet.AddGold(150);
            Assert.IsTrue(_wallet.TryConsumeRevive(currentDay: 1, out int spent2));
            Assert.AreEqual(40, spent2);
            Assert.AreEqual(110, _wallet.CurrentGold);
            Assert.AreEqual(1, _wallet.PaidReviveCount);

            // 3rd death on Day 3: 30 + (1 * 35) + (3 * 10) = 95G
            Assert.AreEqual(95, _wallet.GetNextReviveCost(currentDay: 3));
            Assert.IsTrue(_wallet.TryConsumeRevive(currentDay: 3, out int spent3));
            Assert.AreEqual(95, spent3);
            Assert.AreEqual(15, _wallet.CurrentGold);
            Assert.AreEqual(2, _wallet.PaidReviveCount);
        }

        [Test]
        public void TC_ECO_06_CampfireRevive_LocksOutWhenInsufficientGold()
        {
            // Consume the 1 free revive
            Assert.IsTrue(_wallet.TryConsumeRevive(currentDay: 2, out _));
            // Next revive on Day 2 costs 30 + 0 + 20 = 50G
            _wallet.AddGold(35);

            Assert.AreEqual(50, _wallet.GetNextReviveCost(currentDay: 2));
            Assert.IsFalse(_wallet.CanReviveAtCampfire(currentDay: 2));
            Assert.IsFalse(_wallet.TryConsumeRevive(currentDay: 2, out int spent));
            Assert.AreEqual(0, spent);
            Assert.AreEqual(35, _wallet.CurrentGold);
            Assert.AreEqual(0, _wallet.PaidReviveCount);
        }

        [Test]
        public void TC_ECO_07_MonsterBounty_ScalesWithEnemyMaxHealthEliteAndDay()
        {
            int goblinDay1 = PlayerGoldWallet.ComputeEnemyGoldReward(40f, isElite: false, currentDay: 1);
            int wolfDay1 = PlayerGoldWallet.ComputeEnemyGoldReward(75f, isElite: false, currentDay: 1);
            int golemDay1 = PlayerGoldWallet.ComputeEnemyGoldReward(140f, isElite: false, currentDay: 1);
            int eliteGoblinDay1 = PlayerGoldWallet.ComputeEnemyGoldReward(40f, isElite: true, currentDay: 1);
            int goblinDay10 = PlayerGoldWallet.ComputeEnemyGoldReward(40f, isElite: false, currentDay: 10);

            Assert.Less(goblinDay1, wolfDay1);
            Assert.Less(wolfDay1, golemDay1);
            Assert.Greater(eliteGoblinDay1, goblinDay1 * 2);
            Assert.Greater(goblinDay10, goblinDay1);
        }

        [Test]
        public void TC_ECO_08_Wallet_ResetForNewSurvival_RestoresZeroGoldAndOneFreeRevive()
        {
            _wallet.AddGold(250);
            _wallet.TryConsumeRevive(currentDay: 1, out _);
            _wallet.TryConsumeRevive(currentDay: 1, out _);

            _wallet.ResetForNewSurvival();

            Assert.AreEqual(0, _wallet.CurrentGold);
            Assert.AreEqual(1, _wallet.FreeRevivesRemaining);
            Assert.AreEqual(0, _wallet.PaidReviveCount);
        }
    }
}
#endif
