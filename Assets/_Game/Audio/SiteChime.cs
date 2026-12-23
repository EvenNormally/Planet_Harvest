using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Synthesized sound of a ruin that wakes up, on the timeline of its animation (<see cref="RevealTimeline"/>): earth
    /// running off the hull, one bell for every water line, each higher than the last, and a deep chord with a stone
    /// rumble when the moving part comes out.
    /// </summary>
    public static class SiteChime
    {
        private const int Rate = 22050;
        private static readonly float[] Bells = { 293.7f, 392f, 523.3f };
        private static readonly float[] Chord = { 73.4f, 146.8f, 220f, 293.7f, 440f };

        /// <summary>Creates the clip (once per session; the owner destroys it).</summary>
        public static AudioClip Create()
        {
            var clip = AudioClip.Create("Freigelegt", (int)(RevealTimeline.Seconds * Rate), 1, Rate, false);
            clip.SetData(Samples(), 0);
            return clip;
        }

        /// <summary>The samples (−1 … 1), the same on every machine.</summary>
        public static float[] Samples()
        {
            var data = new float[(int)(RevealTimeline.Seconds * Rate)];
            var noise = new System.Random(41);
            float wash = 0, rumble = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, white = (float)noise.NextDouble() * 2 - 1;
                wash += (white - wash) * .25f;
                rumble += (white - rumble) * .02f;
                float sum = wash * .3f * Mathf.Clamp01(t * 3) * Mathf.Clamp01((RevealTimeline.DustEnd - t) / 1.2f);
                for (int b = 0; b < Bells.Length; b++)
                {
                    float since = t - RevealTimeline.LinesStart - b * RevealTimeline.LineSeconds;
                    if (since < 0) continue;
                    float ring = Mathf.Clamp01(since * 200) * Mathf.Exp(-since * 2.2f), angle = 2 * Mathf.PI * Bells[b] * since;
                    sum += ring * (.2f * Mathf.Sin(angle) + .08f * Mathf.Sin(angle * 2.76f) * Mathf.Exp(-since * 4));
                }
                float open = t - RevealTimeline.PartStart;
                if (open > 0)
                {
                    float swell = Mathf.Clamp01(open * 4) * Mathf.Exp(-open * .9f) * Mathf.Clamp01((RevealTimeline.Seconds - t) * 3);
                    for (int c = 0; c < Chord.Length; c++) sum += swell * .09f * Mathf.Sin(2 * Mathf.PI * Chord[c] * open);
                    sum += swell * rumble * 1.6f;
                }
                data[i] = Mathf.Clamp(sum, -1, 1);
            }
            return data;
        }
    }
}
