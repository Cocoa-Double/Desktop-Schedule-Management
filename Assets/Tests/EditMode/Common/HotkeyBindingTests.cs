using DesktopSchedule.Core.Common;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Common
{
    public class HotkeyBindingTests
    {
        [Test]
        public void RoundTrip()
        {
            HotkeyBinding binding = new HotkeyBinding(true, true, false, false, 0x20);
            Assert.AreEqual("Ctrl+Alt+Space", binding.ToString());
            Assert.IsTrue(HotkeyBinding.TryParse("Ctrl+Alt+Space", out HotkeyBinding parsed));
            Assert.AreEqual(binding, parsed);
        }

        [TestCase("ctrl + shift + f", true, false, true, false, 0x46)]
        [TestCase("Win+Alt+5", false, true, false, true, 0x35)]
        [TestCase("F9", false, false, false, false, 0x78)]
        [TestCase("Alt+Num3", false, true, false, false, 0x63)]
        public void Parse(string text, bool control, bool alt, bool shift, bool win, int key)
        {
            Assert.IsTrue(HotkeyBinding.TryParse(text, out HotkeyBinding binding));
            Assert.AreEqual(new HotkeyBinding(control, alt, shift, win, key), binding);
        }

        [TestCase("Ctrl+Alt")]
        [TestCase("Ctrl+A+B")]
        [TestCase("Ctrl+Nope")]
        public void Parse_Invalid(string text)
        {
            Assert.IsFalse(HotkeyBinding.TryParse(text, out _));
        }

        [Test]
        public void Parse_Empty_IsNone()
        {
            Assert.IsTrue(HotkeyBinding.TryParse("  ", out HotkeyBinding binding));
            Assert.IsTrue(binding.IsEmpty);
            Assert.AreEqual(string.Empty, binding.ToString());
        }

        [Test]
        public void Usable_NeedsModifierUnlessFunctionKey()
        {
            Assert.IsFalse(new HotkeyBinding(false, false, true, false, 0x41).IsUsable);
            Assert.IsTrue(new HotkeyBinding(true, false, false, false, 0x41).IsUsable);
            Assert.IsTrue(new HotkeyBinding(false, false, false, false, 0x78).IsUsable);
            Assert.IsFalse(HotkeyBinding.None.IsUsable);
        }
    }
}
