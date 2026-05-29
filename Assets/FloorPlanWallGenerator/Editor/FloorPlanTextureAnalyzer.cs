using System.Collections.Generic;
using UnityEngine;

namespace FloorPlanWallGen
{
    public static class FloorPlanTextureAnalyzer
    {
        private const int MergeGapPixels = 4;

        /// <summary>
        /// Detects wall segments using an EXACT pixel-color match (no tolerance).
        /// </summary>
        public static List<WallSegment> Analyze(
            Texture2D tex,
            float pixelsPerMetre,
            Color detectColor,
            float minLengthMetres)
        {
            int w = tex.width;
            int h = tex.height;

            Color32[] pixels = tex.GetPixels32();
            Color32 target = detectColor;

            bool[,] wallMap = BuildWallMap(pixels, w, h, target);

            int minRunPixels = Mathf.Max(1, Mathf.RoundToInt(minLengthMetres * pixelsPerMetre));

            var segments = new List<WallSegment>();
            segments.AddRange(ExtractHorizontalSegments(wallMap, w, h, minRunPixels, pixelsPerMetre, h));
            segments.AddRange(ExtractVerticalSegments  (wallMap, w, h, minRunPixels, pixelsPerMetre, h));
            return segments;
        }

        // ── Wall map (exact RGB match on bytes) ───────────────────────────
        private static bool[,] BuildWallMap(Color32[] pixels, int w, int h, Color32 target)
        {
            bool[,] map = new bool[w, h];
            for (int y = 0; y < h; y++)
            {
                int rowStart = y * w;
                for (int x = 0; x < w; x++)
                {
                    Color32 p = pixels[rowStart + x];
                    map[x, y] = (p.r == target.r && p.g == target.g && p.b == target.b);
                }
            }
            return map;
        }

        // ── Horizontal segments ───────────────────────────────────────────
        private static List<WallSegment> ExtractHorizontalSegments(
            bool[,] map, int w, int h, int minRun, float ppm, int texHeight)
        {
            var result = new List<WallSegment>();

            for (int y = 0; y < h; y++)
            {
                var runs = CollectRuns(map, w, y, horizontal: true);
                runs = MergeRuns(runs, MergeGapPixels);

                foreach (var (s, e) in runs)
                {
                    if (e - s + 1 < minRun) continue;

                    float worldZ      = (1f - (float)y / texHeight) * ((float)texHeight / ppm);
                    float worldXStart = (float)s       / ppm;
                    float worldXEnd   = (float)(e + 1) / ppm;

                    result.Add(new WallSegment
                    {
                        StartWorld   = new Vector3(worldXStart, 0, worldZ),
                        EndWorld     = new Vector3(worldXEnd,   0, worldZ),
                        Orientation  = WallOrientation.Horizontal,
                        LengthMetres = worldXEnd - worldXStart
                    });
                }
            }
            return result;
        }

        // ── Vertical segments ─────────────────────────────────────────────
        private static List<WallSegment> ExtractVerticalSegments(
            bool[,] map, int w, int h, int minRun, float ppm, int texHeight)
        {
            var result = new List<WallSegment>();

            for (int x = 0; x < w; x++)
            {
                var runs = CollectRuns(map, h, x, horizontal: false);
                runs = MergeRuns(runs, MergeGapPixels);

                foreach (var (s, e) in runs)
                {
                    if (e - s + 1 < minRun) continue;

                    float worldX      = (float)x / ppm;
                    float worldZStart = (1f - (float)(e + 1) / texHeight) * ((float)texHeight / ppm);
                    float worldZEnd   = (1f - (float)s       / texHeight) * ((float)texHeight / ppm);

                    result.Add(new WallSegment
                    {
                        StartWorld   = new Vector3(worldX, 0, worldZStart),
                        EndWorld     = new Vector3(worldX, 0, worldZEnd),
                        Orientation  = WallOrientation.Vertical,
                        LengthMetres = worldZEnd - worldZStart
                    });
                }
            }
            return result;
        }

        private static List<(int start, int end)> CollectRuns(bool[,] map, int length, int index, bool horizontal)
        {
            var runs = new List<(int, int)>();
            int runStart = -1;

            for (int i = 0; i < length; i++)
            {
                bool isWall = horizontal ? map[i, index] : map[index, i];
                if (isWall)
                {
                    if (runStart < 0) runStart = i;
                }
                else if (runStart >= 0)
                {
                    runs.Add((runStart, i - 1));
                    runStart = -1;
                }
            }

            if (runStart >= 0)
                runs.Add((runStart, length - 1));
            return runs;
        }

        private static List<(int, int)> MergeRuns(List<(int start, int end)> runs, int gap)
        {
            if (runs.Count == 0) return runs;

            var merged = new List<(int, int)>();
            var cur = runs[0];

            for (int i = 1; i < runs.Count; i++)
            {
                if (runs[i].start - cur.end <= gap)
                    cur = (cur.start, runs[i].end);
                else
                {
                    merged.Add(cur);
                    cur = runs[i];
                }
            }
            merged.Add(cur);
            return merged;
        }
    }
}
