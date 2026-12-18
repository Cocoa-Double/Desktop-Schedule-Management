using System;

namespace DesktopSchedule.Core.Interaction
{
    /// <summary>매달린 캐릭터를 놓은 순간 어느 단계였는지.</summary>
    public enum HangPhase
    {
        //== 매달림 애니메이션이 아니었다(처음부터 내려놓기)
        None,

        //== 들려 올라가는 중(hang_start)
        Lifting,

        //== 대롱대롱 흔들리는 중(hang)
        Swinging
    }

    /// <summary>내려놓기 애니메이션을 어떻게 시작할지.</summary>
    public readonly struct HangDrop
    {
        public HangDrop(bool isLeft, float startSeconds)
        {
            IsLeft = isLeft;
            StartSeconds = startSeconds;
        }

        /// <summary>왼쪽으로 흔들린 자세에서 내려놓는 애니메이션(hang_end_left)을 쓸지.</summary>
        public bool IsLeft { get; }

        /// <summary>내려놓기 애니메이션을 시작할 지점(초).</summary>
        public float StartSeconds { get; }
    }

    /// <summary>
    /// 매달림을 놓을 때, 지금 보이는 프레임과 이어지는 내려놓기 시작 프레임을 고른다.
    /// </summary>
    /// <remarks>
    /// 프레임 구성(ArtSource/Character/Neko/README.md): 모두 칸당 200ms.
    /// hang_start = 들림 0~4(서 있음 → 오른쪽으로 기운 매달림), hang_end = 그 역순 4~0, hang = 흔들림 0~8 을 두 바퀴.
    /// 흔들림 0·1·7·8 은 오른쪽, 2·6 은 가운데, 3~5 는 왼쪽으로 기운 자세다. hang_end 의 첫 칸(들림 4)은 오른쪽 자세라
    /// 왼쪽에서 놓으면 그림이 튄다. 그래서 가운데·오른쪽은 hang_end 의 맞는 칸부터, 왼쪽은 hang_end_left 로 내려놓는다.
    /// hang_end_left 가 아직 시트에 없으면 hang_end 에서 가장 왼쪽에 가까운 칸(들림 1)부터 재생한다.
    /// </remarks>
    public static class HangDropPlanner
    {
        #region Constants

        public const float FrameSeconds = 0.2f;
        public const int LiftFrames = 5;
        public const int SwingFrames = 9;

        //== 흔들림 칸별 hang_end 시작 지점(초). 음수는 왼쪽 자세(hang_end_left)
        private static readonly float[] SwingToDropStart = { 0f, 0.2f, 0.4f, -1f, -1f, -1f, 0.4f, 0.2f, 0f };

        //== hang_end_left 가 없을 때 왼쪽 자세에서 시작할 hang_end 지점(들림 1 = 살짝 왼쪽)
        private const float LeftFallbackStart = 0.6f;

        #endregion

        #region Public API

        /// <param name="phase">놓은 순간의 단계.</param>
        /// <param name="time">그 애니메이션이 시작된 뒤 흐른 시간(초). 반복이면 바퀴를 모두 더한 값.</param>
        /// <param name="hasLeftDrop">시트에 hang_end_left 가 있는지.</param>
        public static HangDrop Choose(HangPhase phase, float time, bool hasLeftDrop)
        {
            if (float.IsNaN(time) || time < 0f)
            {
                time = 0f;
            }

            switch (phase)
            {
                case HangPhase.Lifting:
                {
                    //== 들림 k 칸이 보이면 역순인 hang_end 의 (4 - k) 칸부터
                    int lift = Clamp((int)Math.Floor(time / FrameSeconds), 0, LiftFrames - 1);
                    return new HangDrop(false, (LiftFrames - 1 - lift) * FrameSeconds);
                }

                case HangPhase.Swinging:
                {
                    float cycle = FrameSeconds * SwingFrames;
                    float inCycle = time % cycle;
                    int swing = Clamp((int)Math.Floor(inCycle / FrameSeconds), 0, SwingFrames - 1);
                    float start = SwingToDropStart[swing];
                    if (start >= 0f)
                    {
                        return new HangDrop(false, start);
                    }

                    return hasLeftDrop ? new HangDrop(true, 0f) : new HangDrop(false, LeftFallbackStart);
                }

                default:
                    return new HangDrop(false, 0f);
            }
        }

        #endregion

        #region Private Helpers

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : value > max ? max : value;
        }

        #endregion
    }
}
