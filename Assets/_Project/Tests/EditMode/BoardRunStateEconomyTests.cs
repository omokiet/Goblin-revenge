using GoblinRevenge.Board;
using NUnit.Framework;

namespace GoblinRevenge.Tests.EditMode
{
    /// <summary>Vàng (Shop mua đồ / đổi hàng) và hồi máu (ô 11/21, sự kiện Bàn thờ) của run.</summary>
    public class BoardRunStateEconomyTests
    {
        [SetUp]
        public void SetUp()
        {
            BoardRunState.EndRun();
        }

        [TearDown]
        public void TearDown()
        {
            BoardRunState.EndRun();
        }

        [Test]
        public void SpendGold_TakesGoldOnlyWhenEnough()
        {
            BoardRunState.AddGold(20);

            Assert.IsTrue(BoardRunState.SpendGold(15));
            Assert.AreEqual(5, BoardRunState.Gold);

            Assert.IsFalse(BoardRunState.SpendGold(15), "Không đủ vàng thì không được mua.");
            Assert.AreEqual(5, BoardRunState.Gold, "Mua thất bại không được trừ vàng.");

            Assert.IsTrue(BoardRunState.SpendGold(5), "Đủ đúng số vàng vẫn mua được.");
            Assert.AreEqual(0, BoardRunState.Gold);
        }

        [Test]
        public void SpendGold_ZeroCost_IsFreeAndKeepsGold()
        {
            BoardRunState.AddGold(3);

            Assert.IsTrue(BoardRunState.SpendGold(0), "Đổi hàng miễn phí lần đầu.");
            Assert.AreEqual(3, BoardRunState.Gold);
        }

        [Test]
        public void AddGold_IgnoresNegativeAmounts()
        {
            BoardRunState.AddGold(10);
            BoardRunState.AddGold(-50);

            Assert.AreEqual(10, BoardRunState.Gold);
        }

        [Test]
        public void Heal_NeverGoesAboveMaxHp_AndReturnsAmountHealed()
        {
            BoardRunState.InitializePlayerStateIfNeeded(100f);
            BoardRunState.SavePlayerHp(40f, 100f);

            float healed = BoardRunState.Heal(999f);

            Assert.AreEqual(60f, healed, 0.0001f);
            Assert.AreEqual(100f, BoardRunState.PlayerCurrentHp, 0.0001f);
            Assert.AreEqual(0f, BoardRunState.Heal(10f), 0.0001f, "Máu đầy thì không hồi thêm.");
        }

        [Test]
        public void Heal_WithoutActiveRunState_DoesNothing()
        {
            Assert.AreEqual(0f, BoardRunState.Heal(50f), 0.0001f);
            Assert.IsFalse(BoardRunState.HasPlayerState);
        }
    }
}
