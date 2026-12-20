using System;
using System.Collections.Generic;
using DesktopSchedule.Core.Todo;
using NUnit.Framework;

namespace DesktopSchedule.Tests.Todo
{
    public class TodoInputTests
    {
        //== 2026-12-21 월요일 10:00
        private static readonly DateTime Now = new DateTime(2026, 12, 21, 10, 0, 0);

        [Test]
        public void Plain_UsesDefaultDue()
        {
            TodoEntry entry = TodoInput.CreateOne("보고서 쓰기", Now, Now.Date);
            Assert.AreEqual("보고서 쓰기", entry.Text);
            Assert.AreEqual(Now.Date, entry.Due);
            Assert.IsFalse(entry.HasDueTime);
        }

        [Test]
        public void Plain_NoDefault_NoDue()
        {
            TodoEntry entry = TodoInput.CreateOne("보고서 쓰기", Now, null);
            Assert.IsNull(entry.Due);
        }

        [Test]
        public void DateWord_MovesToDue()
        {
            TodoEntry entry = TodoInput.CreateOne("금요일까지 보고서", Now, Now.Date);
            Assert.AreEqual("보고서", entry.Text);
            Assert.AreEqual(new DateTime(2026, 12, 25), entry.Due);
        }

        [Test]
        public void Time_SetsDueTime()
        {
            TodoEntry entry = TodoInput.CreateOne("오후 3시 회의 자료", Now, null);
            Assert.AreEqual("회의 자료", entry.Text);
            Assert.AreEqual(new TimeSpan(15, 0, 0), entry.DueTime);
        }

        [Test]
        public void Repeat_KeptAsText()
        {
            TodoEntry entry = TodoInput.CreateOne("매일 운동", Now, Now.Date);
            Assert.AreEqual("매일 운동", entry.Text);
            Assert.AreEqual(Now.Date, entry.Due);
        }

        [Test]
        public void Many_SplitAndParse()
        {
            List<TodoEntry> entries = TodoInput.Create("- 장보기\n- 내일 세탁소\n- 정산", Now, Now.Date);
            Assert.AreEqual(3, entries.Count);
            Assert.AreEqual("세탁소", entries[1].Text);
            Assert.AreEqual(Now.Date.AddDays(1), entries[1].Due);
            Assert.AreEqual(Now.Date, entries[2].Due);
        }

        [Test]
        public void Start_DefaultsToCreated()
        {
            TodoEntry entry = new TodoEntry { CreatedTicks = Now.Ticks };
            Assert.AreEqual(Now, entry.Start);
            Assert.IsFalse(entry.HasCustomStart);
            entry.SetStartDate(new DateTime(2026, 12, 23, 9, 30, 0));
            Assert.AreEqual(new DateTime(2026, 12, 23), entry.Start);
            entry.SetStartDate(null);
            Assert.AreEqual(Now, entry.Start);
        }
    }
}
