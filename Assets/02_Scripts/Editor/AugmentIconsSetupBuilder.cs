using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using FindTheLover.Augments.Data;

namespace FindTheLover.EditorTools
{
    /// <summary>
    /// Automatically removes outer white backdrop via border BFS flood-fill (preserving interior white highlights),
    /// detects the 6 horizontal icon clusters per tier strip, exports 18 clean square RGBA PNGs,
    /// and binds every icon directly to its matching AugmentDataSO blueprint (Bronze, Silver, Gold).
    /// </summary>
    public static class AugmentIconsSetupBuilder
    {
        private const string IconRootDir = "Assets/03_Art/Sprites/UI/AugmentIcons";
        private const string ExtractedDir = "Assets/03_Art/Sprites/UI/AugmentIcons/Extracted";

        private static readonly (string stripFile, string[] augmentIds, string[] iconNames)[] TierStrips =
        {
            (
                "Augment_Icons_Bronze_Strip.jpg",
                new[] { "aug_bronze_sneakers", "aug_bronze_stew", "aug_bronze_vamp", "aug_bronze_miner", "aug_bronze_wick", "aug_bronze_guard" },
                new[] { "Icon_Aug_Bronze_01_WindSneakers", "Icon_Aug_Bronze_02_HeartyStew", "Icon_Aug_Bronze_03_VampiricFang", "Icon_Aug_Bronze_04_MinerInstinct", "Icon_Aug_Bronze_05_EternalWick", "Icon_Aug_Bronze_06_ReinforcedGuard" }
            ),
            (
                "Augment_Icons_Silver_Strip.jpg",
                new[] { "aug_silver_lightning", "aug_silver_dash", "aug_silver_shield", "aug_silver_rebound", "aug_silver_partner", "aug_silver_windslash" },
                new[] { "Icon_Aug_Silver_01_ChainLightning", "Icon_Aug_Silver_02_BlazingDash", "Icon_Aug_Silver_03_GuardianSoul", "Icon_Aug_Silver_04_ToxicRebound", "Icon_Aug_Silver_05_PartnerRadiance", "Icon_Aug_Silver_06_WindSlash" }
            ),
            (
                "Augment_Icons_Gold_Strip.jpg",
                new[] { "aug_gold_immortal", "aug_gold_celestial", "aug_gold_midas", "aug_gold_ring", "aug_gold_berserker", "aug_gold_arcane" },
                new[] { "Icon_Aug_Gold_01_ImmortalBond", "Icon_Aug_Gold_02_CelestialWrath", "Icon_Aug_Gold_03_GoldenTouch", "Icon_Aug_Gold_04_EternalRing", "Icon_Aug_Gold_05_BerserkerFrenzy", "Icon_Aug_Gold_06_ArcaneOverdrive" }
            )
        };

        [MenuItem("Tools/Find The Lover/Slice & Wire All 18 TFT Augment Icons")]
        public static int SliceAndBindAll18AugmentIcons()
        {
            Directory.CreateDirectory(Path.GetFullPath(IconRootDir));
            Directory.CreateDirectory(Path.GetFullPath(ExtractedDir));

            // Build lookup of all AugmentDataSO assets by augmentId
            var augLookup = new Dictionary<string, AugmentDataSO>();
            string[] guids = AssetDatabase.FindAssets("t:AugmentDataSO", new[] { "Assets/01_Data" });
            foreach (string g in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                AugmentDataSO aug = AssetDatabase.LoadAssetAtPath<AugmentDataSO>(path);
                if (aug != null && !string.IsNullOrEmpty(aug.augmentId))
                {
                    augLookup[aug.augmentId] = aug;
                }
            }

            int boundCount = 0;

            foreach (var entry in TierStrips)
            {
                string stripPath = $"{IconRootDir}/{entry.stripFile}";
                if (!File.Exists(Path.GetFullPath(stripPath)))
                {
                    Debug.LogWarning($"[AugmentIconsSetupBuilder] Missing strip: {stripPath}");
                    continue;
                }

                List<Sprite> slicedSprites = LoadPreExtractedSpritesOrSlice(stripPath, entry.iconNames);
                for (int i = 0; i < slicedSprites.Count && i < entry.augmentIds.Length; i++)
                {
                    if (slicedSprites[i] == null) continue;
                    if (augLookup.TryGetValue(entry.augmentIds[i], out AugmentDataSO targetAug))
                    {
                        targetAug.icon = slicedSprites[i];
                        EditorUtility.SetDirty(targetAug);
                        boundCount++;
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.SaveOpenScenes();

            Debug.Log($"<color=#FFD700><b>[AugmentIconsSetupBuilder] Successfully sliced & wired {boundCount}/18 TFT Augment Icons!</b></color>");
            return boundCount;
        }

        private static List<Sprite> LoadPreExtractedSpritesOrSlice(string stripPath, string[] outNames)
        {
            var results = new List<Sprite>();
            bool allPreExtracted = true;
            for (int i = 0; i < outNames.Length; i++)
            {
                string outPath = $"{ExtractedDir}/{outNames[i]}.png";
                if (!File.Exists(Path.GetFullPath(outPath)))
                {
                    allPreExtracted = false;
                    break;
                }
            }

            if (allPreExtracted)
            {
                for (int i = 0; i < outNames.Length; i++)
                {
                    string outPath = $"{ExtractedDir}/{outNames[i]}.png";
                    AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
                    TextureImporter ti = AssetImporter.GetAtPath(outPath) as TextureImporter;
                    if (ti != null)
                    {
                        ti.textureType = TextureImporterType.Sprite;
                        ti.spriteImportMode = SpriteImportMode.Single;
                        ti.spritePixelsPerUnit = 100f;
                        ti.filterMode = FilterMode.Point;
                        ti.alphaIsTransparency = true;
                        ti.textureCompression = TextureImporterCompression.Uncompressed;
                        ti.SaveAndReimport();
                    }
                    results.Add(AssetDatabase.LoadAssetAtPath<Sprite>(outPath));
                }
                return results;
            }

            AssetDatabase.ImportAsset(stripPath, ImportAssetOptions.ForceUpdate);
            TextureImporter srcImp = AssetImporter.GetAtPath(stripPath) as TextureImporter;
            if (srcImp != null)
            {
                srcImp.isReadable = true;
                srcImp.textureCompression = TextureImporterCompression.Uncompressed;
                srcImp.npotScale = TextureImporterNPOTScale.None;
                srcImp.SaveAndReimport();
            }

            Texture2D sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(stripPath);
            return sheet != null ? ExtractSixIconsFromStrip(sheet, outNames) : results;
        }

        private static List<Sprite> ExtractSixIconsFromStrip(Texture2D sheet, string[] outNames)
        {
            int w = sheet.width;
            int h = sheet.height;
            Color32[] pixels = sheet.GetPixels32();

            // 1. Border BFS flood-fill to mark ONLY connected exterior light/white background
            bool[] isBg = new bool[w * h];
            Queue<int> queue = new Queue<int>();

            System.Action<int, int> trySeed = (sx, sy) =>
            {
                int idx = sy * w + sx;
                if (isBg[idx]) return;
                Color32 c = pixels[idx];
                if (c.a < 25 || (c.r >= 225 && c.g >= 225 && c.b >= 225))
                {
                    isBg[idx] = true;
                    queue.Enqueue(idx);
                }
            };

            for (int x = 0; x < w; x++) { trySeed(x, 0); trySeed(x, h - 1); }
            for (int y = 0; y < h; y++) { trySeed(0, y); trySeed(w - 1, y); }

            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % w;
                int cy = cur / w;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + dx[d];
                    int ny = cy + dy[d];
                    if (nx < 0 || nx >= w || ny < 0 || ny >= h) continue;
                    int nIdx = ny * w + nx;
                    if (isBg[nIdx]) continue;

                    Color32 c = pixels[nIdx];
                    // Generous white/near-white anti-aliased fringe threshold
                    int maxDiff = Mathf.Max(Mathf.Abs(c.r - c.g), Mathf.Max(Mathf.Abs(c.g - c.b), Mathf.Abs(c.r - c.b)));
                    if (c.a < 25 || (c.r >= 228 && c.g >= 228 && c.b >= 228 && maxDiff <= 18))
                    {
                        isBg[nIdx] = true;
                        queue.Enqueue(nIdx);
                    }
                }
            }

            // Clear background pixels to pure transparent & detect non-empty columns
            bool[] colHasFg = new bool[w];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int idx = y * w + x;
                    if (isBg[idx])
                    {
                        pixels[idx] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        colHasFg[x] = true;
                    }
                }
            }

            // 2. Find contiguous horizontal spans (each icon), merging tiny internal gaps <= 6px
            var rawSpans = new List<Vector2Int>();
            int start = -1;
            int gap = 0;
            for (int x = 0; x < w; x++)
            {
                if (colHasFg[x])
                {
                    if (start < 0) start = x;
                    gap = 0;
                }
                else if (start >= 0)
                {
                    gap++;
                    if (gap > 36)
                    {
                        int end = x - gap;
                        if (end - start >= 32) rawSpans.Add(new Vector2Int(start, end));
                        start = -1;
                        gap = 0;
                    }
                }
            }
            if (start >= 0)
            {
                int end = w - 1 - gap;
                if (end - start >= 16) rawSpans.Add(new Vector2Int(start, end));
            }

            // If AI placed exactly 6 spans use them; if more/fewer, fallback cleanly to equal 6 columns
            List<Vector2Int> spans;
            if (rawSpans.Count == outNames.Length)
            {
                spans = rawSpans;
            }
            else if (rawSpans.Count > outNames.Length)
            {
                // Keep the 6 widest spans sorted left-to-right
                rawSpans.Sort((a, b) => (b.y - b.x).CompareTo(a.y - a.x));
                spans = rawSpans.GetRange(0, outNames.Length);
                spans.Sort((a, b) => a.x.CompareTo(b.x));
            }
            else
            {
                spans = new List<Vector2Int>();
                int cellW = w / outNames.Length;
                for (int i = 0; i < outNames.Length; i++)
                {
                    spans.Add(new Vector2Int(i * cellW, Mathf.Min(w - 1, (i + 1) * cellW - 1)));
                }
            }

            // 3. Crop each icon into a clean padded square PNG & import as Sprite
            var results = new List<Sprite>();
            for (int i = 0; i < spans.Count && i < outNames.Length; i++)
            {
                int sx = spans[i].x;
                int ex = spans[i].y;

                int minX = ex, maxX = sx, minY = h, maxY = 0;
                for (int y = 0; y < h; y++)
                {
                    for (int x = sx; x <= ex; x++)
                    {
                        if (pixels[y * w + x].a > 10)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }

                if (maxX < minX || maxY < minY)
                {
                    results.Add(null);
                    continue;
                }

                int contentW = maxX - minX + 1;
                int contentH = maxY - minY + 1;
                int pad = Mathf.Max(8, Mathf.RoundToInt(Mathf.Max(contentW, contentH) * 0.08f));
                int square = Mathf.Max(contentW, contentH) + pad * 2;
                int offX = (square - contentW) / 2;
                int offY = (square - contentH) / 2;

                Color32[] outPixels = new Color32[square * square];
                for (int y = 0; y < contentH; y++)
                {
                    for (int x = 0; x < contentW; x++)
                    {
                        outPixels[(y + offY) * square + (x + offX)] = pixels[(minY + y) * w + (minX + x)];
                    }
                }

                Texture2D outTex = new Texture2D(square, square, TextureFormat.RGBA32, false);
                outTex.SetPixels32(outPixels);
                outTex.Apply();

                string outPath = $"{ExtractedDir}/{outNames[i]}.png";
                File.WriteAllBytes(Path.GetFullPath(outPath), outTex.EncodeToPNG());
                Object.DestroyImmediate(outTex);

                AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
                TextureImporter ti = AssetImporter.GetAtPath(outPath) as TextureImporter;
                if (ti != null)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = 100f;
                    ti.filterMode = FilterMode.Point;
                    ti.alphaIsTransparency = true;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.SaveAndReimport();
                }

                results.Add(AssetDatabase.LoadAssetAtPath<Sprite>(outPath));
            }

            return results;
        }
    }
}
