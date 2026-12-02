using NUnit.Framework;

namespace H2V.AudioManager.Tests.EditorMode
{
    [TestFixture, Category("Unit Tests")]
    public class RandomOnceNoRepeatSelectorTests
    {
        private readonly int[] _list = { 1, 2, 3 };

        [Test]
        public void GetNextIndex_NewPlays_NeverRepeatsPreviousPick()
        {
            var selector = new RandomOnceNoRepeatSelector();
            int previous = selector.GetNextIndex(_list, -1);

            for (int i = 0; i < 100; i++)
            {
                int picked = selector.GetNextIndex(_list, -1);
                Assert.AreNotEqual(previous, picked);
                previous = picked;
            }
        }

        [Test]
        public void GetNextIndex_WithinPlay_ReturnsMinusOne()
        {
            var selector = new RandomOnceNoRepeatSelector();
            int picked = selector.GetNextIndex(_list, -1);

            Assert.AreEqual(-1, selector.GetNextIndex(_list, picked));
        }

        [Test]
        public void GetNextIndex_SingleItem_ReturnsIt()
        {
            var selector = new RandomOnceNoRepeatSelector();
            selector.GetNextIndex(new[] { 1 }, -1);

            Assert.AreEqual(0, selector.GetNextIndex(new[] { 1 }, -1));
        }
    }
}
