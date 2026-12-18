using DesktopSchedule.Core.Interaction;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Interaction
{
    public class HangDropPlannerTests
    {
        [Test]
        public void None_StartsFromBeginning()
        {
            HangDrop drop = HangDropPlanner.Choose(HangPhase.None, 3f, true);
            Assert.IsFalse(drop.IsLeft);
            Assert.AreEqual(0f, drop.StartSeconds, 1e-4f);
        }

        [TestCase(0.05f, 0.8f)]
        [TestCase(0.45f, 0.4f)]
        [TestCase(0.95f, 0f)]
        [TestCase(1.5f, 0f)]
        public void Lifting_StartsAtMirroredFrame(float time, float expected)
        {
            HangDrop drop = HangDropPlanner.Choose(HangPhase.Lifting, time, true);
            Assert.IsFalse(drop.IsLeft);
            Assert.AreEqual(expected, drop.StartSeconds, 1e-4f);
        }

        [TestCase(0.1f, 0f)]
        [TestCase(0.3f, 0.2f)]
        [TestCase(0.5f, 0.4f)]
        [TestCase(1.3f, 0.4f)]
        [TestCase(1.5f, 0.2f)]
        [TestCase(1.7f, 0f)]
        public void Swinging_RightOrCenter_UsesHangEnd(float time, float expected)
        {
            HangDrop drop = HangDropPlanner.Choose(HangPhase.Swinging, time, true);
            Assert.IsFalse(drop.IsLeft);
            Assert.AreEqual(expected, drop.StartSeconds, 1e-4f);
        }

        [TestCase(0.7f)]
        [TestCase(0.9f)]
        [TestCase(1.1f)]
        [TestCase(2.7f)]
        public void Swinging_Left_UsesLeftDrop(float time)
        {
            HangDrop drop = HangDropPlanner.Choose(HangPhase.Swinging, time, true);
            Assert.IsTrue(drop.IsLeft);
            Assert.AreEqual(0f, drop.StartSeconds, 1e-4f);
        }

        [Test]
        public void Swinging_Left_WithoutLeftClip_FallsBackToNearestFrame()
        {
            HangDrop drop = HangDropPlanner.Choose(HangPhase.Swinging, 0.9f, false);
            Assert.IsFalse(drop.IsLeft);
            Assert.AreEqual(0.6f, drop.StartSeconds, 1e-4f);
        }

        [Test]
        public void SecondLoop_SameAsFirst()
        {
            HangDrop first = HangDropPlanner.Choose(HangPhase.Swinging, 0.5f, true);
            HangDrop second = HangDropPlanner.Choose(HangPhase.Swinging, 0.5f + 1.8f * 3, true);
            Assert.AreEqual(first.IsLeft, second.IsLeft);
            Assert.AreEqual(first.StartSeconds, second.StartSeconds, 1e-4f);
        }
    }
}
