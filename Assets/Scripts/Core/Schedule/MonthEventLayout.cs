using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Schedule
{
    /// <summary>월간 달력에 놓을 항목 하나(일정 발생 또는 기한 있는 할 일).</summary>
    public readonly struct MonthItem
    {
        public MonthItem(DateTime firstDay, DateTime lastDay, bool isAllDay, TimeSpan startTime, int order)
        {
            FirstDay = firstDay.Date;
            LastDay = lastDay.Date < firstDay.Date ? firstDay.Date : lastDay.Date;
            IsAllDay = isAllDay;
            StartTime = startTime;
            Order = order;
        }

        /// <summary>시작 날.</summary>
        public DateTime FirstDay { get; }

        /// <summary>끝 날(포함). 하루짜리면 FirstDay 와 같음.</summary>
        public DateTime LastDay { get; }

        /// <summary>종일(또는 여러 날)인지. 같은 날에서는 종일이 시각 있는 것보다 위.</summary>
        public bool IsAllDay { get; }

        /// <summary>시작 시각. 같은 날 같은 종류끼리 이른 것이 위.</summary>
        public TimeSpan StartTime { get; }

        /// <summary>위 조건이 같을 때의 순서(작을수록 위). 일정보다 할 일을 아래에 두려면 할 일에 큰 값을.</summary>
        public int Order { get; }

        /// <summary>여러 날에 걸치는지.</summary>
        public bool IsMultiDay
        {
            get { return LastDay > FirstDay; }
        }

        /// <summary>일정 발생으로 만듭니다. 끝이 자정이면 그 전날까지로 봅니다.</summary>
        public static MonthItem FromOccurrence(ScheduleOccurrence occurrence, int order)
        {
            DateTime first = occurrence.StartAt.Date;
            DateTime last = occurrence.EndAt > occurrence.StartAt ? occurrence.EndAt.AddTicks(-1).Date : first;
            return new MonthItem(first, last, occurrence.Entry.IsAllDay, occurrence.StartAt.TimeOfDay, order);
        }
    }

    /// <summary>달력 한 주 줄에 그릴 막대 한 토막.</summary>
    public readonly struct MonthBar
    {
        public MonthBar(int item, int week, int column, int span, int lane, bool isCutBefore, bool isCutAfter)
        {
            Item = item;
            Week = week;
            Column = column;
            Span = span;
            Lane = lane;
            IsCutBefore = isCutBefore;
            IsCutAfter = isCutAfter;
        }

        /// <summary>items 목록의 번호.</summary>
        public int Item { get; }

        /// <summary>몇째 주 줄(0부터).</summary>
        public int Week { get; }

        /// <summary>시작 칸(0~6).</summary>
        public int Column { get; }

        /// <summary>차지하는 칸 수(1~7).</summary>
        public int Span { get; }

        /// <summary>칸 안의 몇째 줄(0부터 위에서).</summary>
        public int Lane { get; }

        /// <summary>이 토막 앞(왼쪽)에도 항목이 이어지는지(지난주에서 이어짐 등). 막대 왼쪽 모서리를 각지게 그릴 때.</summary>
        public bool IsCutBefore { get; }

        /// <summary>이 토막 뒤(오른쪽)에도 항목이 이어지는지.</summary>
        public bool IsCutAfter { get; }
    }

    /// <summary>
    /// 휴대폰 달력처럼 날짜 칸 안에 일정 막대를 쌓는 배치. 여러 날 일정은 주 줄을 가로지르는 한 막대로, 칸이 모자라면 마지막 줄에 '+n' 을 둡니다.
    /// </summary>
    /// <remarks>
    /// <list type="number">
    /// <item>주마다 그 주에 걸친 항목을 고릅니다. 놓는 순서: 그 주에서 먼저 시작하는 것 → 긴 것 → 종일 → 이른 시각 → Order.</item>
    /// <item>각 항목은 걸친 칸이 모두 비어 있는 가장 위 줄에 놓습니다(주가 바뀌면 줄을 새로 정함).</item>
    /// <item>칸에 보일 줄 수가 maxLanes 입니다. 어떤 날에 maxLanes 줄을 넘는 항목이 있으면 그날의 마지막 줄은 '+n'(more[날])으로 쓰고, 그 줄과 그 아래 항목 수를 n 으로 셉니다.
    /// 마지막 줄의 여러 날 막대는 '+n' 이 있는 날을 빼고 토막으로 나눠 그립니다.</item>
    /// </list>
    /// </remarks>
    public static class MonthEventLayout
    {
        #region Public API

        /// <param name="items">놓을 항목.</param>
        /// <param name="gridStart">달력 첫 칸의 날.</param>
        /// <param name="weeks">주 줄 수.</param>
        /// <param name="maxLanes">칸 하나에 보일 줄 수(1 이상).</param>
        /// <param name="bars">그릴 막대 토막(먼저 비움).</param>
        /// <param name="more">날마다 '+n' 의 n(0 이면 없음). 길이 weeks*7 이상, 앞에서부터 덮어씀.</param>
        public static void Layout(IReadOnlyList<MonthItem> items, DateTime gridStart, int weeks, int maxLanes, List<MonthBar> bars, int[] more)
        {
            if (items == null || bars == null || more == null)
            {
                throw new ArgumentNullException(items == null ? nameof(items) : bars == null ? nameof(bars) : nameof(more));
            }

            int days = weeks * 7;
            if (more.Length < days)
            {
                throw new ArgumentException("more 가 칸 수보다 짧다.", nameof(more));
            }

            bars.Clear();
            Array.Clear(more, 0, days);
            maxLanes = Math.Max(1, maxLanes);
            gridStart = gridStart.Date;

            List<Placed> placed = new List<Placed>();
            List<bool[]> lanes = new List<bool[]>();
            int[] deepest = new int[7];
            for (int week = 0; week < weeks; week++)
            {
                DateTime weekStart = gridStart.AddDays(week * 7);
                DateTime weekEnd = weekStart.AddDays(6);
                placed.Clear();
                for (int i = 0; i < items.Count; i++)
                {
                    MonthItem item = items[i];
                    if (item.LastDay < weekStart || item.FirstDay > weekEnd)
                    {
                        continue;
                    }

                    int column = item.FirstDay < weekStart ? 0 : (int)(item.FirstDay - weekStart).TotalDays;
                    int last = item.LastDay > weekEnd ? 6 : (int)(item.LastDay - weekStart).TotalDays;
                    placed.Add(new Placed(i, column, last - column + 1, (item.FirstDay < weekStart), (item.LastDay > weekEnd)));
                }

                placed.Sort((a, b) => Compare(items, a, b));

                //== 줄 정하기
                lanes.Clear();
                Array.Clear(deepest, 0, 7);
                for (int p = 0; p < placed.Count; p++)
                {
                    Placed item = placed[p];
                    int lane = 0;
                    while (lane < lanes.Count && IsFree(lanes[lane], item.Column, item.Span) == false)
                    {
                        lane++;
                    }

                    if (lane == lanes.Count)
                    {
                        lanes.Add(new bool[7]);
                    }

                    for (int c = item.Column; c < item.Column + item.Span; c++)
                    {
                        lanes[lane][c] = true;
                        deepest[c] = Math.Max(deepest[c], lane + 1);
                    }

                    placed[p] = item.WithLane(lane);
                }

                //== 넘치는 날: 마지막 보이는 줄부터 아래를 '+n' 으로 센다
                bool[] isOverflow = new bool[7];
                for (int c = 0; c < 7; c++)
                {
                    isOverflow[c] = deepest[c] > maxLanes;
                }

                for (int p = 0; p < placed.Count; p++)
                {
                    Placed item = placed[p];
                    for (int c = item.Column; c < item.Column + item.Span; c++)
                    {
                        if (isOverflow[c] && item.Lane >= maxLanes - 1)
                        {
                            more[week * 7 + c]++;
                        }
                    }

                    AddBars(bars, item, week, maxLanes, isOverflow);
                }
            }
        }

        #endregion

        #region Private Helpers

        //== 보이는 줄의 막대를 넣는다. 마지막 보이는 줄은 '+n' 이 있는 날을 빼고 토막으로
        private static void AddBars(List<MonthBar> bars, Placed item, int week, int maxLanes, bool[] isOverflow)
        {
            if (item.Lane >= maxLanes)
            {
                return;
            }

            int end = item.Column + item.Span;
            if (item.Lane < maxLanes - 1)
            {
                bars.Add(new MonthBar(item.Item, week, item.Column, item.Span, item.Lane, item.IsCutBefore, item.IsCutAfter));
                return;
            }

            int c = item.Column;
            while (c < end)
            {
                if (isOverflow[c])
                {
                    c++;
                    continue;
                }

                int start = c;
                while (c < end && isOverflow[c] == false)
                {
                    c++;
                }

                bool isCutBefore = start > item.Column || item.IsCutBefore;
                bool isCutAfter = c < end || item.IsCutAfter;
                bars.Add(new MonthBar(item.Item, week, start, c - start, item.Lane, isCutBefore, isCutAfter));
            }
        }

        private static bool IsFree(bool[] lane, int column, int span)
        {
            for (int c = column; c < column + span; c++)
            {
                if (lane[c])
                {
                    return false;
                }
            }

            return true;
        }

        private static int Compare(IReadOnlyList<MonthItem> items, Placed a, Placed b)
        {
            if (a.Column != b.Column)
            {
                return a.Column.CompareTo(b.Column);
            }

            if (a.Span != b.Span)
            {
                return b.Span.CompareTo(a.Span);
            }

            MonthItem x = items[a.Item];
            MonthItem y = items[b.Item];
            if (x.IsMultiDay != y.IsMultiDay)
            {
                return x.IsMultiDay ? -1 : 1;
            }

            if (x.IsAllDay != y.IsAllDay)
            {
                return x.IsAllDay ? -1 : 1;
            }

            int time = x.StartTime.CompareTo(y.StartTime);
            if (time != 0)
            {
                return time;
            }

            int order = x.Order.CompareTo(y.Order);
            return order != 0 ? order : a.Item.CompareTo(b.Item);
        }

        #endregion

        #region Nested Types

        private readonly struct Placed
        {
            public Placed(int item, int column, int span, bool isCutBefore, bool isCutAfter, int lane = 0)
            {
                Item = item;
                Column = column;
                Span = span;
                IsCutBefore = isCutBefore;
                IsCutAfter = isCutAfter;
                Lane = lane;
            }

            public int Item { get; }

            public int Column { get; }

            public int Span { get; }

            public bool IsCutBefore { get; }

            public bool IsCutAfter { get; }

            public int Lane { get; }

            public Placed WithLane(int lane)
            {
                return new Placed(Item, Column, Span, IsCutBefore, IsCutAfter, lane);
            }
        }

        #endregion
    }
}
