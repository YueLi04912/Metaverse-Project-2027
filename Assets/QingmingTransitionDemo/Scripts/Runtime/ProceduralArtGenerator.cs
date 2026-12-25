using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Pure C# procedural texture generators for placeholder scroll art (with left Xuan-paper colophon tail
    /// and right brocade opening), peaceful hotspot patches, Tab reference close-up vignettes,
    /// seamless aged silk grain, hotspot vermilion glow, and carved square seal stamp.
    /// Zero external assets or third-party plugins required.
    /// </summary>
    public static class ProceduralArtGenerator
    {
        // Canonical normalized hotspot UV positions (u left->right, v bottom->top) on the 4:1 handscroll.
        // Leaves u = 0.03..0.21 for the traditional left colophon paper tail (题跋拖尾) and u = 0.90..0.97 for right opening brocade (迎首).
        public static readonly Vector2 SlopeCartUV = new Vector2(0.40f, 0.56f);
        public static readonly Vector2 BridgeTopUV = new Vector2(0.55f, 0.62f);
        public static readonly Vector2 BoatUV = new Vector2(0.70f, 0.42f);

        private static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(edge1 - edge0, 0.0001f));
            return t * t * (3f - 2f * t);
        }

        private static float Hash2D(int x, int y, int seed = 0)
        {
            int n = x * 374761393 + y * 668265263 + seed * 1442695041;
            n = (n ^ (n >> 13)) * 1274126177;
            n = n ^ (n >> 16);
            return (n & 0x7FFFFFFF) / 2147483647f;
        }

        private static float ValueNoise2D(float x, float y, int seed = 0)
        {
            int xi = Mathf.FloorToInt(x);
            int yi = Mathf.FloorToInt(y);
            float xf = x - xi;
            float yf = y - yi;
            float u = xf * xf * (3f - 2f * xf);
            float v = yf * yf * (3f - 2f * yf);

            float a = Hash2D(xi, yi, seed);
            float b = Hash2D(xi + 1, yi, seed);
            float c = Hash2D(xi, yi + 1, seed);
            float d = Hash2D(xi + 1, yi + 1, seed);

            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        private static float PeriodicNoise2D(float u, float v, int periodX, int periodY, int seed)
        {
            float fx = u * periodX;
            float fy = v * periodY;
            int x0 = Mathf.FloorToInt(fx) % periodX;
            int y0 = Mathf.FloorToInt(fy) % periodY;
            if (x0 < 0) x0 += periodX;
            if (y0 < 0) y0 += periodY;
            int x1 = (x0 + 1) % periodX;
            int y1 = (y0 + 1) % periodY;

            float tx = fx - Mathf.Floor(fx);
            float ty = fy - Mathf.Floor(fy);
            float sx = tx * tx * (3f - 2f * tx);
            float sy = ty * ty * (3f - 2f * ty);

            float n00 = Hash2D(x0, y0, seed);
            float n10 = Hash2D(x1, y0, seed);
            float n01 = Hash2D(x0, y1, seed);
            float n11 = Hash2D(x1, y1, seed);

            return Mathf.Lerp(Mathf.Lerp(n00, n10, sx), Mathf.Lerp(n01, n11, sx), sy);
        }

        public static Texture2D GenerateSilkGrainTexture(int size = 256)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "SilkGrain_Seamless";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                float weft = 0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 2f * 64f);
                float weftVar = PeriodicNoise2D(0.13f, v, 4, 64, 17);

                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    float warp = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 48f);
                    float fine = PeriodicNoise2D(u, v, 64, 64, 31);
                    float coarse = PeriodicNoise2D(u, v, 12, 12, 73);
                    float speck = PeriodicNoise2D(u, v, 128, 128, 97);

                    float lum = 0.60f
                        + (weft - 0.5f) * 0.16f
                        + (weftVar - 0.5f) * 0.10f
                        + (warp - 0.5f) * 0.08f
                        + (fine - 0.5f) * 0.22f
                        + (coarse - 0.5f) * 0.14f
                        + (speck - 0.5f) * 0.08f;

                    float r = Mathf.Clamp01(lum * 1.04f);
                    float g = Mathf.Clamp01(lum * 0.96f);
                    float b = Mathf.Clamp01(lum * 0.80f);
                    pixels[y * size + x] = new Color(r, g, b, 1f);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D GeneratePlaceholderScrollTexture(int width = 4096, int height = 1024)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true);
            tex.name = "PlaceholderScroll_4x1";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;

            Color silkBase = new Color(0.894f, 0.835f, 0.718f, 1f);     // #E4D5B7
            Color silkDark = new Color(0.792f, 0.722f, 0.584f, 1f);
            Color colophonPaper = new Color(0.929f, 0.886f, 0.784f, 1f); // #EDE2C8
            Color rulingRed = new Color(0.640f, 0.455f, 0.375f, 1f);
            Color brocade = new Color(0.678f, 0.600f, 0.459f, 1f);
            Color riverFill = new Color(0.624f, 0.690f, 0.675f, 1f);    // #9FB0AC
            Color riverEdge = new Color(0.455f, 0.514f, 0.494f, 1f);
            Color inkDark = new Color(0.240f, 0.205f, 0.175f, 1f);
            Color inkMid = new Color(0.430f, 0.370f, 0.300f, 1f);
            Color timber = new Color(0.557f, 0.416f, 0.278f, 1f);       // #8E6A47
            Color timberLight = new Color(0.710f, 0.576f, 0.412f, 1f);
            Color roofGrey = new Color(0.388f, 0.404f, 0.400f, 1f);
            Color wallWarm = new Color(0.808f, 0.737f, 0.604f, 1f);
            Color foliageSage = new Color(0.545f, 0.604f, 0.510f, 1f);
            Color vermilion = new Color(0.722f, 0.220f, 0.145f, 1f);

            Color[] pixels = new Color[width * height];

            // 1. Base silk painting, left Xuan-paper colophon tail (u: 0.02..0.22), right opening brocade (u: 0.90..0.98)
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / (height - 1);
                float weaveH = Mathf.Sin(y * 0.85f) * 0.010f;

                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / (width - 1);
                    float n = ValueNoise2D(u * 30f, v * 8f, 5) * 0.6f + ValueNoise2D(u * 108f, v * 28f, 19) * 0.4f;
                    Color c = Color.Lerp(silkDark, silkBase, 0.50f + (n - 0.5f) * 0.60f + weaveH);

                    // Top & bottom brocade borders
                    if (v < 0.042f || v > 0.958f)
                    {
                        c = Color.Lerp(brocade, inkDark, 0.14f + (n - 0.5f) * 0.10f);
                    }
                    else if (v < 0.049f || v > 0.951f)
                    {
                        c = Color.Lerp(c, inkMid, 0.55f);
                    }
                    // Left & right silk mounting ends
                    else if (u < 0.022f || u > 0.910f)
                    {
                        float diamond = Mathf.Abs(Mathf.Sin(u * 160f)) * Mathf.Abs(Mathf.Sin(v * 40f));
                        c = Color.Lerp(brocade, silkDark, 0.24f + diamond * 0.18f + (n - 0.5f) * 0.10f);
                    }
                    // Left colophon Xuan-paper tail (拖尾题跋纸笺)
                    else if (u < 0.225f)
                    {
                        c = Color.Lerp(colophonPaper * 0.94f, colophonPaper, 0.52f + (n - 0.5f) * 0.35f);
                        if (u > 0.218f)
                        {
                            c = Color.Lerp(c, brocade, 0.72f); // Mounting divider strip
                        }
                        else if (u > 0.040f && u < 0.205f && v > 0.14f && v < 0.86f)
                        {
                            // Subtle vertical calligraphy ruling lines (乌丝栏/朱丝栏)
                            float spacing = (u - 0.040f) / 0.0205f;
                            float fracLine = Mathf.Abs(spacing - Mathf.Round(spacing));
                            if (fracLine < 0.016f)
                            {
                                c = Color.Lerp(c, rulingRed, 0.26f);
                            }
                            // Horizontal top/bottom border rule
                            if (Mathf.Abs(v - 0.14f) < 0.004f || Mathf.Abs(v - 0.86f) < 0.004f)
                            {
                                c = Color.Lerp(c, rulingRed, 0.34f);
                            }
                        }
                    }
                    else
                    {
                        // Main painted Bian River section (u: 0.225..0.910)
                        float pU = (u - 0.225f) / (0.910f - 0.225f);
                        float riverCenter = 0.42f + (pU - 0.50f) * 0.58f + Mathf.Sin(pU * 9.0f) * 0.032f;
                        float riverHalfW = 0.155f + Mathf.Cos(pU * 5.0f) * 0.016f;
                        float dRiver = Mathf.Abs(v - riverCenter);

                        if (dRiver < riverHalfW)
                        {
                            float edgeT = Mathf.Clamp01((riverHalfW - dRiver) / 0.025f);
                            float ripple = Mathf.Sin((pU * 90f + n * 4f)) * Mathf.Sin((v * 56f + pU * 20f));
                            Color wCol = Color.Lerp(riverEdge, riverFill, 0.35f + 0.55f * edgeT);
                            if (ripple > 0.72f)
                            {
                                wCol = Color.Lerp(wCol, silkBase, 0.25f);
                            }
                            else if (ripple < -0.78f)
                            {
                                wCol = Color.Lerp(wCol, riverEdge, 0.28f);
                            }
                            c = Color.Lerp(c, wCol, edgeT * 0.92f);
                        }
                        else if (dRiver < riverHalfW + 0.020f)
                        {
                            float bankT = 1f - (dRiver - riverHalfW) / 0.020f;
                            c = Color.Lerp(c, inkMid, bankT * 0.38f);
                        }
                        else
                        {
                            float hillLine = 0.80f + Mathf.Sin(pU * 14f) * 0.045f + Mathf.Sin(pU * 31f) * 0.020f;
                            if (v > hillLine - 0.04f && v < 0.95f)
                            {
                                float hT = Mathf.Clamp01((v - (hillLine - 0.04f)) / 0.08f);
                                c = Color.Lerp(c, Color.Lerp(riverEdge, silkDark, 0.55f), hT * 0.26f);
                            }
                        }

                        // Subtle seam along right brocade border
                        if (u > 0.903f)
                        {
                            c = Color.Lerp(c, brocade, 0.72f);
                        }
                    }

                    pixels[y * width + x] = c;
                }
            }

            // 2. Song riverbank shop silhouettes framed around the Rainbow Bridge
            DrawShop(pixels, width, height, 0.255f, 0.28f, 0.048f, 0.095f, wallWarm, roofGrey, inkDark);
            DrawShop(pixels, width, height, 0.310f, 0.64f, 0.056f, 0.115f, wallWarm, roofGrey, inkDark);
            DrawShop(pixels, width, height, 0.368f, 0.70f, 0.044f, 0.096f, wallWarm, roofGrey, inkDark);
            DrawShop(pixels, width, height, 0.645f, 0.72f, 0.058f, 0.120f, wallWarm, roofGrey, inkDark);
            DrawShop(pixels, width, height, 0.725f, 0.75f, 0.052f, 0.108f, wallWarm, roofGrey, inkDark);
            DrawShop(pixels, width, height, 0.782f, 0.31f, 0.058f, 0.105f, wallWarm, roofGrey, inkDark);
            DrawShop(pixels, width, height, 0.845f, 0.35f, 0.048f, 0.115f, wallWarm, roofGrey, inkDark);

            // 3. Soft ink foliage clusters
            float[] treeU = { 0.245f, 0.295f, 0.345f, 0.445f, 0.630f, 0.705f, 0.765f, 0.828f, 0.885f };
            float[] treeV = { 0.62f, 0.72f, 0.24f, 0.22f, 0.26f, 0.81f, 0.78f, 0.66f, 0.62f };
            for (int i = 0; i < treeU.Length; i++)
            {
                DrawSoftDisc(pixels, width, height, treeU[i], treeV[i], 0.018f, 0.062f, foliageSage, 0.72f);
                DrawSoftDisc(pixels, width, height, treeU[i] + 0.006f, treeV[i] + 0.014f, 0.012f, 0.042f, inkMid, 0.30f);
                DrawLine(pixels, width, height, treeU[i], treeV[i] - 0.058f, treeU[i] + 0.002f, treeV[i], 4.5f, inkDark, 0.68f);
            }

            // 4. Schematic Rainbow Bridge spanning u = 0.37 .. 0.74
            int archSteps = 72;
            for (int i = 0; i < archSteps; i++)
            {
                float t0 = (float)i / archSteps;
                float t1 = (float)(i + 1) / archSteps;
                float u0 = Mathf.Lerp(0.37f, 0.74f, t0);
                float u1 = Mathf.Lerp(0.37f, 0.74f, t1);
                float arch0 = 0.43f + Mathf.Sin(t0 * Mathf.PI) * 0.19f;
                float arch1 = 0.43f + Mathf.Sin(t1 * Mathf.PI) * 0.19f;

                DrawLine(pixels, width, height, u0, arch0 - 0.045f, u1, arch1 - 0.045f, 18f, timber, 0.92f);
                DrawLine(pixels, width, height, u0, arch0 - 0.056f, u1, arch1 - 0.056f, 5f, inkDark, 0.78f);

                DrawLine(pixels, width, height, u0, arch0 + 0.005f, u1, arch1 + 0.005f, 34f, timberLight, 0.94f);
                DrawLine(pixels, width, height, u0, arch0 + 0.024f, u1, arch1 + 0.024f, 5f, inkDark, 0.75f);
                DrawLine(pixels, width, height, u0, arch0 - 0.015f, u1, arch1 - 0.015f, 5f, inkDark, 0.75f);

                if (i % 5 == 0)
                {
                    DrawLine(pixels, width, height, u0, arch0 - 0.048f, u0 + 0.011f, arch0 - 0.012f, 4f, inkDark, 0.68f);
                }
                if (i % 4 == 0)
                {
                    DrawLine(pixels, width, height, u0, arch0 + 0.022f, u0, arch0 + 0.058f, 4f, inkDark, 0.68f);
                }
            }

            // 5. Boats on the Bian River
            DrawBoatSilhouette(pixels, width, height, BoatUV.x, BoatUV.y - 0.02f, 0.078f, 0.048f, timber, inkDark, true);
            DrawBoatSilhouette(pixels, width, height, 0.28f, 0.24f, 0.052f, 0.036f, timber, inkDark, false);
            DrawBoatSilhouette(pixels, width, height, 0.84f, 0.56f, 0.056f, 0.038f, timber, inkDark, false);

            // 6. Bridge top standoff silhouettes
            DrawFilledRect(pixels, width, height, BridgeTopUV.x - 0.018f, BridgeTopUV.y - 0.002f, 0.013f, 0.034f, inkDark, 0.82f);
            DrawFilledRect(pixels, width, height, BridgeTopUV.x + 0.006f, BridgeTopUV.y - 0.002f, 0.011f, 0.030f, inkMid, 0.85f);
            DrawLine(pixels, width, height, BridgeTopUV.x - 0.024f, BridgeTopUV.y + 0.005f, BridgeTopUV.x + 0.024f, BridgeTopUV.y + 0.005f, 3.8f, vermilion, 0.45f);

            // 7. Slope cart silhouette on left approach
            DrawFilledRect(pixels, width, height, SlopeCartUV.x - 0.011f, SlopeCartUV.y - 0.014f, 0.022f, 0.030f, timber, 0.90f);
            DrawSoftDisc(pixels, width, height, SlopeCartUV.x - 0.007f, SlopeCartUV.y - 0.021f, 0.0042f, 0.018f, inkDark, 0.90f);
            DrawSoftDisc(pixels, width, height, SlopeCartUV.x + 0.007f, SlopeCartUV.y - 0.015f, 0.0042f, 0.018f, inkDark, 0.90f);
            DrawLine(pixels, width, height, SlopeCartUV.x - 0.018f, SlopeCartUV.y - 0.024f, SlopeCartUV.x + 0.018f, SlopeCartUV.y + 0.003f, 4f, inkDark, 0.82f);

            // 8. Decorative subtle vermilion guiding rings beneath the 3 hotspots
            DrawRing(pixels, width, height, SlopeCartUV.x, SlopeCartUV.y, 0.014f, 0.056f, 0.002f, vermilion, 0.35f);
            DrawRing(pixels, width, height, BridgeTopUV.x, BridgeTopUV.y, 0.014f, 0.056f, 0.002f, vermilion, 0.35f);
            DrawRing(pixels, width, height, BoatUV.x, BoatUV.y, 0.014f, 0.056f, 0.002f, vermilion, 0.35f);

            // 9. Traditional square collector seal ornament in upper right opening corner
            DrawFilledRect(pixels, width, height, 0.880f, 0.80f, 0.014f, 0.056f, vermilion, 0.72f);

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D GeneratePeacefulPatchTexture(int hotspotIndex, int size = 320)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = hotspotIndex == 0 ? "Peaceful_Boat" : hotspotIndex == 1 ? "Peaceful_BridgeTop" : "Peaceful_SlopeCart";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;

            Color silkWarm = new Color(0.922f, 0.875f, 0.761f, 1f);
            Color jadeCalm = new Color(0.560f, 0.675f, 0.635f, 1f);
            Color timber = new Color(0.565f, 0.431f, 0.294f, 1f);
            Color inkSoft = new Color(0.285f, 0.255f, 0.220f, 1f);
            Color goldAccent = new Color(0.760f, 0.615f, 0.365f, 1f);

            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);
                    float dx = (u - 0.5f) * 2f;
                    float dy = (v - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - SmoothRange(0.68f, 0.96f, r);

                    float n = ValueNoise2D(u * 12f, v * 12f, 41 + hotspotIndex * 7);
                    Color bg = Color.Lerp(silkWarm, jadeCalm, 0.26f + 0.14f * (1f - v) + (n - 0.5f) * 0.14f);

                    float halo = Mathf.Exp(-Mathf.Pow((r - 0.60f) / 0.055f, 2f));
                    bg = Color.Lerp(bg, goldAccent, halo * 0.32f);

                    pixels[y * size + x] = new Color(bg.r, bg.g, bg.b, alpha);
                }
            }

            if (hotspotIndex == 0)
            {
                DrawLine(pixels, size, size, 0.18f, 0.32f, 0.82f, 0.32f, 3.8f, jadeCalm, 0.85f);
                DrawLine(pixels, size, size, 0.24f, 0.26f, 0.76f, 0.26f, 3.0f, inkSoft, 0.35f);
                DrawLine(pixels, size, size, 0.28f, 0.44f, 0.72f, 0.44f, 20f, timber, 0.92f);
                DrawLine(pixels, size, size, 0.32f, 0.49f, 0.68f, 0.49f, 10f, goldAccent, 0.65f);
                DrawLine(pixels, size, size, 0.30f, 0.52f, 0.74f, 0.53f, 6f, inkSoft, 0.90f);
            }
            else if (hotspotIndex == 1)
            {
                DrawLine(pixels, size, size, 0.16f, 0.40f, 0.84f, 0.40f, 12f, timber, 0.85f);
                DrawLine(pixels, size, size, 0.20f, 0.48f, 0.80f, 0.48f, 3.6f, goldAccent, 0.65f);
                DrawFilledRect(pixels, size, size, 0.31f, 0.45f, 0.08f, 0.16f, inkSoft, 0.82f);
                DrawFilledRect(pixels, size, size, 0.61f, 0.45f, 0.08f, 0.16f, inkSoft, 0.82f);
            }
            else
            {
                DrawLine(pixels, size, size, 0.18f, 0.34f, 0.82f, 0.56f, 11f, timber, 0.82f);
                DrawFilledRect(pixels, size, size, 0.42f, 0.49f, 0.18f, 0.13f, timber, 0.92f);
                DrawSoftDisc(pixels, size, size, 0.46f, 0.47f, 0.045f, 0.045f, inkSoft, 0.92f);
                DrawSoftDisc(pixels, size, size, 0.57f, 0.51f, 0.045f, 0.045f, inkSoft, 0.92f);
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D GenerateOriginalDetailCropTexture(int hotspotIndex, int size = 320)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = hotspotIndex == 0 ? "DetailCrop_Boat" : hotspotIndex == 1 ? "DetailCrop_BridgeTop" : "DetailCrop_SlopeCart";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color silk = new Color(0.890f, 0.825f, 0.695f, 1f);
            Color silkEdge = new Color(0.765f, 0.682f, 0.535f, 1f);
            Color river = new Color(0.585f, 0.665f, 0.648f, 1f);
            Color timber = new Color(0.525f, 0.388f, 0.258f, 1f);
            Color ink = new Color(0.220f, 0.185f, 0.155f, 1f);
            Color vermilion = new Color(0.745f, 0.215f, 0.145f, 1f);

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);
                    float n = ValueNoise2D(u * 18f, v * 18f, 200 + hotspotIndex * 11);
                    float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    Color c = Color.Lerp(silkEdge, silk, SmoothRange(0f, 0.18f, edge) * (0.65f + (n - 0.5f) * 0.4f));

                    if (hotspotIndex == 0 && v < 0.45f)
                    {
                        c = Color.Lerp(c, river, 0.55f);
                    }
                    if (edge < 0.02f)
                    {
                        c = Color.Lerp(ink, silkEdge, 0.35f);
                    }
                    pixels[y * size + x] = c;
                }
            }

            if (hotspotIndex == 0)
            {
                // Arch curve above, boat with tall leaning mast threatening collision
                DrawLine(pixels, size, size, 0.06f, 0.62f, 0.56f, 0.90f, 14f, timber, 0.9f);
                DrawLine(pixels, size, size, 0.06f, 0.57f, 0.56f, 0.85f, 4f, ink, 0.85f);
                DrawBoatSilhouette(pixels, size, size, 0.56f, 0.30f, 0.58f, 0.24f, timber, ink, true);
                DrawRing(pixels, size, size, 0.40f, 0.72f, 0.12f, 0.12f, 0.014f, vermilion, 0.85f);
            }
            else if (hotspotIndex == 1)
            {
                // Narrow bridge crest: sedan chair vs horseman standoff
                DrawLine(pixels, size, size, 0.06f, 0.36f, 0.94f, 0.36f, 16f, timber, 0.88f);
                DrawLine(pixels, size, size, 0.06f, 0.42f, 0.94f, 0.42f, 3f, ink, 0.75f);
                DrawFilledRect(pixels, size, size, 0.16f, 0.40f, 0.24f, 0.26f, ink, 0.85f);
                DrawLine(pixels, size, size, 0.10f, 0.46f, 0.46f, 0.46f, 4f, timber, 0.95f);
                DrawFilledRect(pixels, size, size, 0.60f, 0.40f, 0.22f, 0.16f, timber, 0.92f);
                DrawSoftDisc(pixels, size, size, 0.66f, 0.62f, 0.055f, 0.055f, ink, 0.88f);
                DrawRing(pixels, size, size, 0.50f, 0.50f, 0.14f, 0.14f, 0.014f, vermilion, 0.85f);
            }
            else
            {
                // Steep approach slope: overloaded cart slipping downhill
                DrawLine(pixels, size, size, 0.06f, 0.22f, 0.94f, 0.66f, 18f, timber, 0.85f);
                DrawLine(pixels, size, size, 0.06f, 0.28f, 0.94f, 0.72f, 3f, ink, 0.80f);
                DrawFilledRect(pixels, size, size, 0.36f, 0.45f, 0.28f, 0.20f, timber, 0.92f);
                DrawSoftDisc(pixels, size, size, 0.42f, 0.41f, 0.065f, 0.065f, ink, 0.92f);
                DrawSoftDisc(pixels, size, size, 0.58f, 0.49f, 0.065f, 0.065f, ink, 0.92f);
                DrawRing(pixels, size, size, 0.50f, 0.50f, 0.16f, 0.16f, 0.014f, vermilion, 0.85f);
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D GenerateHotspotGlowTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Hotspot_Glow";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color vermilion = new Color(0.78f, 0.22f, 0.15f, 1f);
            Color coreGold = new Color(0.98f, 0.85f, 0.64f, 1f);

            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);

                    float core = Mathf.Exp(-r * r * 14f);
                    float ring = Mathf.Exp(-Mathf.Pow((r - 0.56f) / 0.11f, 2f));
                    float outerHalo = Mathf.Exp(-r * r * 3.8f) * 0.42f;

                    float a = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(ring * 0.92f, outerHalo)));
                    a *= 1f - SmoothRange(0.86f, 1.0f, r);

                    Color c = Color.Lerp(vermilion, coreGold, Mathf.Clamp01(core * 0.9f));
                    c.a = a;
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        public static Texture2D GenerateSealTexture(int size = 128)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Seal_An";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color sealRed = new Color(0.722f, 0.176f, 0.122f, 1f); // #B82D1F
            Color[] pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / (size - 1);
                    float n = ValueNoise2D(u * 24f, v * 24f, 113);

                    float edgeDist = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                    bool inRounded = u > 0.04f && u < 0.96f && v > 0.04f && v < 0.96f;
                    bool cornerClip = (u < 0.09f || u > 0.91f) && (v < 0.09f || v > 0.91f);
                    bool inBorder = edgeDist >= 0.04f && edgeDist <= 0.135f;

                    float alpha = 0f;
                    if (inRounded && !cornerClip)
                    {
                        if (inBorder)
                        {
                            alpha = 0.95f - (n > 0.84f ? 0.28f : 0f);
                        }
                        else
                        {
                            alpha = 0.86f - (n > 0.80f ? 0.22f : 0.04f);
                        }
                    }

                    Color c = Color.Lerp(sealRed * 0.92f, sealRed, n);
                    c.a = Mathf.Clamp01(alpha);
                    pixels[y * size + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static void BlendPixel(Color[] pixels, int w, int h, int x, int y, Color src, float alpha)
        {
            if (x < 0 || x >= w || y < 0 || y >= h || alpha <= 0.001f)
            {
                return;
            }
            int idx = y * w + x;
            Color dst = pixels[idx];
            float a = Mathf.Clamp01(alpha);
            pixels[idx] = new Color(
                Mathf.Lerp(dst.r, src.r, a),
                Mathf.Lerp(dst.g, src.g, a),
                Mathf.Lerp(dst.b, src.b, a),
                Mathf.Clamp01(Mathf.Max(dst.a, a))
            );
        }

        private static void DrawFilledRect(Color[] pixels, int w, int h, float u0, float v0, float uw, float vh, Color col, float alpha)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt(u0 * w), 0, w - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((u0 + uw) * w), 0, w - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt(v0 * h), 0, h - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((v0 + vh) * h), 0, h - 1);
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    BlendPixel(pixels, w, h, x, y, col, alpha);
                }
            }
        }

        private static void DrawSoftDisc(Color[] pixels, int w, int h, float cu, float cv, float ru, float rv, Color col, float alpha)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((cu - ru) * w), 0, w - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((cu + ru) * w), 0, w - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((cv - rv) * h), 0, h - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((cv + rv) * h), 0, h - 1);
            for (int y = y0; y <= y1; y++)
            {
                float dy = ((float)y / h - cv) / Mathf.Max(rv, 0.0001f);
                for (int x = x0; x <= x1; x++)
                {
                    float dx = ((float)x / w - cu) / Mathf.Max(ru, 0.0001f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= 1f)
                    {
                        float t = 1f - SmoothRange(0.45f, 1.0f, d);
                        BlendPixel(pixels, w, h, x, y, col, alpha * t);
                    }
                }
            }
        }

        private static void DrawRing(Color[] pixels, int w, int h, float cu, float cv, float ru, float rv, float thickness, Color col, float alpha)
        {
            int x0 = Mathf.Clamp(Mathf.FloorToInt((cu - ru - 0.01f) * w), 0, w - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt((cu + ru + 0.01f) * w), 0, w - 1);
            int y0 = Mathf.Clamp(Mathf.FloorToInt((cv - rv - 0.02f) * h), 0, h - 1);
            int y1 = Mathf.Clamp(Mathf.CeilToInt((cv + rv + 0.02f) * h), 0, h - 1);
            float tNorm = thickness / Mathf.Max(ru, 0.001f);
            for (int y = y0; y <= y1; y++)
            {
                float dy = ((float)y / h - cv) / Mathf.Max(rv, 0.0001f);
                for (int x = x0; x <= x1; x++)
                {
                    float dx = ((float)x / w - cu) / Mathf.Max(ru, 0.0001f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ring = 1f - SmoothRange(0f, tNorm, Mathf.Abs(d - 1f));
                    if (ring > 0.01f)
                    {
                        BlendPixel(pixels, w, h, x, y, col, alpha * ring);
                    }
                }
            }
        }

        private static void DrawLine(Color[] pixels, int w, int h, float u0, float v0, float u1, float v1, float thicknessPx, Color col, float alpha)
        {
            float px0 = u0 * w;
            float py0 = v0 * h;
            float px1 = u1 * w;
            float py1 = v1 * h;
            float len = Mathf.Sqrt((px1 - px0) * (px1 - px0) + (py1 - py0) * (py1 - py0));
            int steps = Mathf.Max(1, Mathf.CeilToInt(len));
            int rad = Mathf.Max(1, Mathf.CeilToInt(thicknessPx * 0.5f));

            for (int i = 0; i <= steps; i++)
            {
                float t = (float)i / steps;
                int cx = Mathf.RoundToInt(Mathf.Lerp(px0, px1, t));
                int cy = Mathf.RoundToInt(Mathf.Lerp(py0, py1, t));
                for (int oy = -rad; oy <= rad; oy++)
                {
                    for (int ox = -rad; ox <= rad; ox++)
                    {
                        float d = Mathf.Sqrt(ox * ox + oy * oy);
                        if (d <= thicknessPx * 0.5f + 0.5f)
                        {
                            float edge = 1f - Mathf.Clamp01(d - thicknessPx * 0.5f + 0.5f);
                            BlendPixel(pixels, w, h, cx + ox, cy + oy, col, alpha * edge);
                        }
                    }
                }
            }
        }

        private static void DrawShop(Color[] pixels, int w, int h, float u, float v, float uw, float vh, Color wall, Color roof, Color ink)
        {
            DrawFilledRect(pixels, w, h, u, v, uw, vh * 0.65f, wall, 0.90f);
            DrawFilledRect(pixels, w, h, u - 0.005f, v + vh * 0.62f, uw + 0.010f, vh * 0.34f, roof, 0.92f);
            DrawLine(pixels, w, h, u - 0.006f, v + vh * 0.96f, u + uw + 0.006f, v + vh * 0.96f, 4f, ink, 0.80f);
            DrawLine(pixels, w, h, u, v, u + uw, v, 3f, ink, 0.72f);
            DrawLine(pixels, w, h, u, v, u, v + vh * 0.65f, 3f, ink, 0.70f);
            DrawLine(pixels, w, h, u + uw, v, u + uw, v + vh * 0.65f, 3f, ink, 0.70f);
        }

        private static void DrawBoatSilhouette(Color[] pixels, int w, int h, float u, float v, float uw, float vh, Color timber, Color ink, bool raisedMast)
        {
            DrawLine(pixels, w, h, u - uw * 0.5f, v + vh * 0.25f, u - uw * 0.28f, v - vh * 0.2f, 15f, timber, 0.92f);
            DrawLine(pixels, w, h, u - uw * 0.28f, v - vh * 0.2f, u + uw * 0.30f, v - vh * 0.2f, 18f, timber, 0.94f);
            DrawLine(pixels, w, h, u + uw * 0.30f, v - vh * 0.2f, u + uw * 0.5f, v + vh * 0.28f, 15f, timber, 0.92f);
            DrawFilledRect(pixels, w, h, u - uw * 0.22f, v - vh * 0.05f, uw * 0.44f, vh * 0.52f, Color.Lerp(timber, ink, 0.18f), 0.86f);
            if (raisedMast)
            {
                DrawLine(pixels, w, h, u + uw * 0.08f, v + vh * 0.35f, u - uw * 0.36f, v + vh * 2.55f, 7.5f, ink, 0.92f);
                DrawLine(pixels, w, h, u - uw * 0.34f, v + vh * 2.45f, u + uw * 0.32f, v + vh * 0.40f, 3f, ink, 0.65f);
            }
            else
            {
                DrawLine(pixels, w, h, u - uw * 0.25f, v + vh * 0.50f, u + uw * 0.25f, v + vh * 0.55f, 5f, ink, 0.72f);
            }
        }
    }
}
