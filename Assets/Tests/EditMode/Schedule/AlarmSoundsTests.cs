using DesktopSchedule.Core.Schedule;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Schedule
{
    public class AlarmSoundsTests
    {
        private static readonly string[] Ids = { "chime", "beep" };

        [Test]
        public void Next_CyclesDefaultSoundsNone()
        {
            Assert.AreEqual("chime", AlarmSounds.Next(Ids, AlarmSounds.Default, 1));
            Assert.AreEqual("beep", AlarmSounds.Next(Ids, "chime", 1));
            Assert.AreEqual(AlarmSounds.None, AlarmSounds.Next(Ids, "beep", 1));
            Assert.AreEqual(AlarmSounds.Default, AlarmSounds.Next(Ids, AlarmSounds.None, 1));
        }

        [Test]
        public void Next_Backward_AndNullAsDefault()
        {
            Assert.AreEqual(AlarmSounds.None, AlarmSounds.Next(Ids, null, -1));
        }

        [Test]
        public void Next_UnknownGoesDefault()
        {
            Assert.AreEqual(AlarmSounds.Default, AlarmSounds.Next(Ids, "removed", 1));
        }

        [Test]
        public void Entry_IsAlarmSilent()
        {
            Assert.IsTrue(new ScheduleEntry { AlarmSound = AlarmSounds.None }.IsAlarmSilent);
            Assert.IsFalse(new ScheduleEntry().IsAlarmSilent);
        }
    }
}
