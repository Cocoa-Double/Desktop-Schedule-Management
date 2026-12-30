using System;
using Net.Codecrete.QrCodeGenerator;
using UnityEngine;

namespace DesktopSchedule.App
{
    /// <summary>
    /// 글을 QR 코드 텍스처로 만듭니다(검은 칸·흰 바탕, 둘레 여백 4칸). 휴대폰 카메라로 찍게 화면에 보일 때 씁니다.
    /// </summary>
    /// <remarks>
    /// QR 계산은 App/ThirdParty/QrCodeGenerator(MIT). 칸 하나를 scale 픽셀로 키우고 점 필터로 그려 흐려지지 않게 합니다.
    /// 화면 테마와 상관없이 흰 바탕·검은 칸입니다(카메라가 읽는 대비, 어두운 테마에서도 같음).
    /// </remarks>
    public static class QrTexture
    {
        #region Constants

        private const int QuietZone = 4;

        #endregion

        #region Public API

        /// <summary>text 를 담은 QR 텍스처. 너무 길면 null. 다 쓴 텍스처는 호출한 쪽이 Destroy 합니다.</summary>
        public static Texture2D Create(string text, int scale = 6)
        {
            if (string.IsNullOrEmpty(text))
            {
                return null;
            }

            QrCode code;
            try
            {
                code = QrCode.EncodeText(text, QrCode.Ecc.Medium);
            }
            catch (DataTooLongException)
            {
                return null;
            }

            int modules = code.Size + QuietZone * 2;
            int size = modules * Math.Max(1, scale);
            Color32[] pixels = new Color32[size * size];
            Color32 dark = new Color32(0, 0, 0, 255);
            Color32 light = new Color32(255, 255, 255, 255);
            for (int y = 0; y < size; y++)
            {
                //== 텍스처는 아래 줄부터라 QR 의 위쪽(0행)이 텍스처 맨 위에 오게 뒤집는다
                int moduleY = modules - 1 - y / scale - QuietZone;
                for (int x = 0; x < size; x++)
                {
                    int moduleX = x / scale - QuietZone;
                    bool isDark = moduleX >= 0 && moduleY >= 0 && moduleX < code.Size && moduleY < code.Size && code.GetModule(moduleX, moduleY);
                    pixels[y * size + x] = isDark ? dark : light;
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        #endregion
    }
}
