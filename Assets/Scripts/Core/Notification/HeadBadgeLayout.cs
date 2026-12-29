using System;
using System.Collections.Generic;

namespace DesktopSchedule.Core.Notification
{
    /// <summary>
    /// 머리 위 동그라미 하나: 안 읽은 알림이 있는 앱과 그 개수. IsMore 면 다 못 놓은 나머지 앱들을 묶은 것(HiddenApps 개, 알림 Count 개).
    /// </summary>
    public readonly struct HeadBadge
    {
        public HeadBadge(NotificationApp app, int count, bool isMore, int hiddenApps)
        {
            App = app;
            Count = count;
            IsMore = isMore;
            HiddenApps = hiddenApps;
        }

        public NotificationApp App { get; }

        public int Count { get; }

        public bool IsMore { get; }

        public int HiddenApps { get; }
    }

    /// <summary>
    /// 캐릭터 머리 위에 띄울 앱 동그라미를 고르고, 호(arc)를 따라 놓을 자리를 계산한다.
    /// </summary>
    /// <remarks>
    /// <para>
    /// 앱 순서는 NotificationApps 목록 순서(기타가 맨 뒤)로 고정해, 알림이 오갈 때 동그라미가 자리를 바꾸지 않게 한다.
    /// 기타·미분류는 '기타' 동그라미 하나로 묶는다. MaxBadges 를 넘으면 마지막 자리에 나머지를 묶은 '+n' 동그라미를 둔다.
    /// </para>
    /// <para>
    /// 자리: 1개면 가운데, 2개면 가운데를 두고 좌우로 하나씩, 3개면 가운데와 좌우… 처럼 가운데를 기준으로 대칭이다.
    /// 반지름 radius 인 원의 위쪽 호를 따라 stepDegrees 간격으로 놓으므로, 가운데에서 멀수록 조금씩 아래로 내려와 머리를 감싸는 곡선이 된다.
    /// 화면 좌표와 무관한 순수 계산이라 앱(UI)이 단위(픽셀)를 곱해 쓴다.
    /// </para>
    /// </remarks>
    public static class HeadBadgeLayout
    {
        #region Constants

        public const int MaxBadges = 5;

        #endregion

        #region Public API

        /// <summary>안 읽은 알림을 앱별로 세어 results 에 놓을 순서대로 채운다. 무시·꺼 둔 알림은 이미 읽음이라 세지 않는다.</summary>
        public static int Collect(IReadOnlyList<NotificationItem> items, List<HeadBadge> results, int maxBadges = MaxBadges)
        {
            results.Clear();
            if (items == null || maxBadges <= 0)
            {
                return 0;
            }

            //== 앱 순서별 개수(마지막 칸은 기타)
            int slots = NotificationApps.All.Count + 1;
            int[] counts = new int[slots];
            for (int i = 0; i < items.Count; i++)
            {
                NotificationItem item = items[i];
                if (item == null || item.IsRead)
                {
                    continue;
                }

                counts[NotificationApps.OrderOf(item.App)]++;
            }

            int present = 0;
            for (int i = 0; i < slots; i++)
            {
                if (counts[i] > 0)
                {
                    present++;
                }
            }

            int shown = present > maxBadges ? maxBadges - 1 : present;
            int moreCount = 0;
            int moreApps = 0;
            for (int i = 0; i < slots; i++)
            {
                if (counts[i] == 0)
                {
                    continue;
                }

                if (results.Count < shown)
                {
                    NotificationApp app = i < NotificationApps.All.Count ? NotificationApps.All[i].App : NotificationApp.Etc;
                    results.Add(new HeadBadge(app, counts[i], false, 0));
                    continue;
                }

                moreCount += counts[i];
                moreApps++;
            }

            if (moreApps > 0)
            {
                results.Add(new HeadBadge(NotificationApp.Etc, moreCount, true, moreApps));
            }

            return results.Count;
        }

        /// <summary>
        /// index 번째(0부터, 왼쪽부터) 동그라미 가운데의 자리. x 는 가운데에서 오른쪽으로, drop 은 맨 위(가운데 자리)에서 아래로 내려간 거리.
        /// </summary>
        public static void Place(int index, int count, float radius, float stepDegrees, out float x, out float drop)
        {
            if (count <= 1)
            {
                x = 0f;
                drop = 0f;
                return;
            }

            double angle = (index - (count - 1) * 0.5) * stepDegrees * Math.PI / 180.0;
            x = (float)(radius * Math.Sin(angle));
            drop = (float)(radius * (1.0 - Math.Cos(angle)));
        }

        /// <summary>배지에 보일 개수 글(99 를 넘으면 99+).</summary>
        public static string CountText(int count)
        {
            return count > 99 ? "99+" : count.ToString();
        }

        #endregion
    }
}
