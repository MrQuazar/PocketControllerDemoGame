using UnityEngine;

namespace ColourTeller
{
    public enum ColourMatchTier { None, Close, Correct }

    /// Tunable knobs for ColourMatcher.Evaluate, exposed on the game manager so
    /// they can be tweaked per-palette without touching code.
    [System.Serializable]
    public struct ColourMatcherSettings
    {
        [Tooltip("Sample every Nth pixel in both x and y - higher is faster but coarser. 4 is a good default for phone-camera-sized JPEGs.")]
        public int sampleStride;

        [Tooltip("Pixels below this saturation read as grey/white/black (walls, shadows, skin highlights) and are ignored entirely - hue is meaningless on them.")]
        [Range(0f, 1f)] public float minSaturation;
        [Tooltip("Pixels darker than this are ignored (shadowed/underexposed - hue is unreliable).")]
        [Range(0f, 1f)] public float minValue;
        [Tooltip("Pixels brighter than this are ignored (blown-out highlights read as white regardless of the object's real colour).")]
        [Range(0f, 1f)] public float maxValue;

        [Tooltip("Max hue distance (as a fraction of the colour wheel, 0.5 = opposite side) for a pixel to count toward a solid Correct match.")]
        [Range(0f, 0.5f)] public float hueToleranceCorrect;
        [Tooltip("Max hue distance for a pixel to count toward a looser Close match. Must be >= hueToleranceCorrect.")]
        [Range(0f, 0.5f)] public float hueToleranceClose;

        [Tooltip("Fraction of ALL sampled pixels (not just colourful ones) that must land in the correct-hue band for a Correct result. Low on purpose - a red mug in a grey room only covers a small part of the frame.")]
        [Range(0f, 1f)] public float correctCoverage;
        [Tooltip("Fraction of sampled pixels that must land in the close-hue band for a Close result.")]
        [Range(0f, 1f)] public float closeCoverage;

        public static ColourMatcherSettings Default => new ColourMatcherSettings
        {
            sampleStride = 4,
            minSaturation = 0.25f,
            minValue = 0.15f,
            maxValue = 0.97f,
            hueToleranceCorrect = 0.055f,
            hueToleranceClose = 0.11f,
            correctCoverage = 0.04f,
            closeCoverage = 0.012f,
        };
    }

    /// Decides whether a captured photo contains the target colour, by hue
    /// coverage rather than average colour (an average would wash out a small
    /// coloured object against a grey background).
    public static class ColourMatcher
    {
        public static ColourMatchTier Evaluate(Texture2D photo, Color target, ColourMatcherSettings settings)
        {
            if (photo == null) return ColourMatchTier.None;

            Color.RGBToHSV(target, out float targetHue, out _, out _);

            Color32[] pixels;
            try { pixels = photo.GetPixels32(); }
            catch (UnityException) { return ColourMatchTier.None; }

            int width = photo.width;
            int height = photo.height;
            int stride = Mathf.Max(1, settings.sampleStride);

            int sampled = 0;
            int closeCount = 0;
            int correctCount = 0;

            for (int y = 0; y < height; y += stride)
            {
                int row = y * width;
                for (int x = 0; x < width; x += stride)
                {
                    var p = pixels[row + x];
                    Color.RGBToHSV(new Color(p.r / 255f, p.g / 255f, p.b / 255f), out float h, out float s, out float v);

                    sampled++;
                    if (s < settings.minSaturation || v < settings.minValue || v > settings.maxValue) continue;

                    float dist = HueDistance(h, targetHue);
                    if (dist > settings.hueToleranceClose) continue;

                    closeCount++;
                    if (dist <= settings.hueToleranceCorrect) correctCount++;
                }
            }

            if (sampled == 0) return ColourMatchTier.None;

            float correctFraction = (float)correctCount / sampled;
            float closeFraction = (float)closeCount / sampled;

            if (correctFraction >= settings.correctCoverage) return ColourMatchTier.Correct;
            if (closeFraction >= settings.closeCoverage) return ColourMatchTier.Close;
            return ColourMatchTier.None;
        }

        // Hue wraps at 1.0 -> 0.0, so take the shorter way around the wheel.
        static float HueDistance(float a, float b)
        {
            float d = Mathf.Abs(a - b);
            return Mathf.Min(d, 1f - d);
        }
    }
}
