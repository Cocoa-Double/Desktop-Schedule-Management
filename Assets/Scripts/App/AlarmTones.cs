using System;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 기본 알람 소리를 코드로 만듭니다(소리 파일 없이도 울리게). 맑은 2음 차임, 짧은 삐삐삐, 부드러운 종.
    /// </summary>
    /// <remarks>
    /// 사인파에 배음과 감쇠를 얹은 단순한 합성입니다. 더 좋은 소리는 SoundLibrary 에 SoundDefinition 으로 넣으면 목록에 함께 나옵니다.
    /// </remarks>
    public static class AlarmTones
    {
        #region Constants

        public const string Chime = "alarm.chime";
        public const string Beep = "alarm.beep";
        public const string Bell = "alarm.bell";

        public static readonly string[] Ids = { Chime, Beep, Bell };

        private const int SampleRate = 44100;
        private const float Amplitude = 0.35f;

        #endregion

        #region Public API

        public static AudioClip Create(string id)
        {
            switch (id)
            {
                case Chime:
                    return Build(id, 0.9f, (t, samples) =>
                    {
                        //== 미(E6) → 도(C6) 두 음
                        Note(samples, t, 0f, 0.4f, 1318.5f, 3.5f);
                        Note(samples, t, 0.35f, 0.55f, 1046.5f, 3f);
                    });
                case Beep:
                    return Build(id, 0.6f, (t, samples) =>
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            Note(samples, t, i * 0.18f, 0.11f, 1760f, 0.5f);
                        }
                    });
                case Bell:
                    return Build(id, 1.6f, (t, samples) => Note(samples, t, 0f, 1.6f, 784f, 2.2f));
                default:
                    return null;
            }
        }

        #endregion

        #region Private Helpers

        private static AudioClip Build(string name, float seconds, Action<float, float[]> write)
        {
            float[] samples = new float[Mathf.CeilToInt(seconds * SampleRate)];
            write(seconds, samples);
            AudioClip clip = AudioClip.Create(name, samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        //== start 초부터 length 초 동안 freq 음. decay 가 클수록 빨리 잦아든다. 배음 2·3배를 살짝 섞고 앞뒤를 짧게 페이드
        private static void Note(float[] samples, float total, float start, float length, float freq, float decay)
        {
            int from = Mathf.Clamp(Mathf.RoundToInt(start * SampleRate), 0, samples.Length);
            int to = Mathf.Clamp(Mathf.RoundToInt((start + length) * SampleRate), 0, samples.Length);
            float fade = 0.005f * SampleRate;
            for (int i = from; i < to; i++)
            {
                float t = (i - from) / (float)SampleRate;
                float envelope = Mathf.Exp(-decay * t) * Mathf.Min(1f, (i - from) / fade) * Mathf.Min(1f, (to - i) / fade);
                float phase = 2f * Mathf.PI * freq * t;
                float wave = Mathf.Sin(phase) + 0.3f * Mathf.Sin(phase * 2f) + 0.12f * Mathf.Sin(phase * 3f);
                samples[i] = Mathf.Clamp(samples[i] + wave * envelope * Amplitude, -1f, 1f);
            }
        }

        #endregion
    }
}
