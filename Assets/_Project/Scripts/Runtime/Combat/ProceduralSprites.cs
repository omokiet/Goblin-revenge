using System.Collections.Generic;
using UnityEngine;

namespace GoblinRevenge.Combat
{
    /// <summary>
    /// Sprite hiệu ứng vẽ bằng code (không cần file ảnh): vòng cảnh báo, hào quang, sóng lửa, vương miện...
    /// Dùng cho Boss King khi chưa có asset riêng. Tạo 1 lần rồi cache.
    /// </summary>
    public static class ProceduralSprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Hình tròn mềm (tâm đặc, mép mờ dần) – dùng cho hào quang, bóng đổ.</summary>
        public static Sprite SoftCircle => GetOrCreate("soft_circle", () => Build(128, 128, new Vector2(0.5f, 0.5f), 128f, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            float a = Mathf.Clamp01(1f - d);
            return new Color(1f, 1f, 1f, a * a);
        }));

        /// <summary>Vòng tròn viền dày (cảnh báo vùng đánh) – 1 world unit đường kính ở scale 1.</summary>
        public static Sprite Ring => GetOrCreate("ring", () => Build(128, 128, new Vector2(0.5f, 0.5f), 128f, (u, v) =>
        {
            float d = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f)) * 2f;
            float edge = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.1f);
            float fill = d < 0.9f ? 0.28f : 0f;
            return new Color(1f, 1f, 1f, Mathf.Max(edge, fill));
        }));

        /// <summary>Hình chữ nhật mờ 2 đầu (đường lướt của Sovereign Thrust) – pivot mép trái, dài 1 unit.</summary>
        public static Sprite Beam => GetOrCreate("beam", () => Build(128, 16, new Vector2(0f, 0.5f), 128f, (u, v) =>
        {
            float across = 1f - Mathf.Abs(v - 0.5f) * 2f;
            float along = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 8f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(across * 1.5f) * along);
        }));

        /// <summary>Sóng lửa: lưỡi lửa cao dần về phía trước, pivot chân giữa. Rộng 1.6 unit, cao 1.2 unit.</summary>
        public static Sprite FlameWave => GetOrCreate("flame_wave", () => Build(128, 96, new Vector2(0.5f, 0f), 80f, (u, v) =>
        {
            float height = Mathf.Lerp(0.35f, 1f, u) * (0.85f + 0.15f * Mathf.Sin(u * 31f));
            if (v > height)
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            float k = v / Mathf.Max(0.01f, height);
            Color hot = new Color(1f, 0.95f, 0.55f, 1f);
            Color mid = new Color(1f, 0.55f, 0.12f, 1f);
            Color tip = new Color(0.85f, 0.15f, 0.05f, 1f);
            Color c = k < 0.5f ? Color.Lerp(hot, mid, k * 2f) : Color.Lerp(mid, tip, (k - 0.5f) * 2f);
            float sideFade = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 6f);
            c.a = Mathf.Clamp01((1f - k * k) * 1.2f) * sideFade;
            return c;
        }));

        /// <summary>Vương miện vàng gai nhọn, pivot chân giữa. Rộng ~0.8 unit.</summary>
        public static Sprite Crown => GetOrCreate("crown", () => Build(64, 40, new Vector2(0.5f, 0f), 80f, (u, v) =>
        {
            Color gold = new Color(1f, 0.8f, 0.25f, 1f);
            Color dark = new Color(0.55f, 0.36f, 0.05f, 1f);
            float bandTop = 0.38f;
            if (v <= bandTop)
            {
                bool gem = Mathf.Abs(u - 0.5f) < 0.07f && v > 0.1f && v < 0.3f;
                Color band = v < 0.08f ? dark : gold;
                return gem ? new Color(0.85f, 0.1f, 0.15f, 1f) : band;
            }

            // 5 gai nhọn.
            float spikes = 5f;
            float local = (u * spikes) % 1f;
            float spikeHeight = bandTop + (1f - bandTop) * (1f - Mathf.Abs(local - 0.5f) * 2f);
            if (u < 0.04f || u > 0.96f || v > spikeHeight)
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            return Color.Lerp(gold, dark, (v - bandTop) * 0.6f);
        }));

        private static Sprite GetOrCreate(string key, System.Func<Sprite> factory)
        {
            if (Cache.TryGetValue(key, out Sprite sprite) && sprite != null)
            {
                return sprite;
            }

            sprite = factory();
            Cache[key] = sprite;
            return sprite;
        }

        private static Sprite Build(int width, int height, Vector2 pivot, float pixelsPerUnit, System.Func<float, float, Color> shader)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "Procedural"
            };

            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                for (int x = 0; x < width; x++)
                {
                    float u = (x + 0.5f) / width;
                    pixels[y * width + x] = shader(u, v);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, width, height), pivot, pixelsPerUnit);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Cache.Clear();
        }
    }
}
