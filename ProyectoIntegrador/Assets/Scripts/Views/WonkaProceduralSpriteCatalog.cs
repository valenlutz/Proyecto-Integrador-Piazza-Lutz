using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using UnityEngine;

namespace IncrementalExplosions.Views
{
    /// <summary>
    /// Generates and owns the fallback 16x16 procedural pixel-art sprites used by <see cref="UnityGameView"/>
    /// when custom Inspector sprites are not assigned.
    /// </summary>
    internal sealed class WonkaProceduralSpriteCatalog : IDisposable
    {
        private const int SpriteResolution = 16;

        private readonly List<Texture2D> _generatedTextures = new List<Texture2D>();
        private readonly List<Sprite> _generatedSprites = new List<Sprite>();
        private readonly Dictionary<EnemyType, Sprite> _enemySprites = new Dictionary<EnemyType, Sprite>();
        private readonly Dictionary<CoinType, Sprite> _coinSprites = new Dictionary<CoinType, Sprite>();

        public Sprite FloorLight { get; }
        public Sprite FloorDark { get; }
        public Sprite Border { get; }
        public Sprite Player { get; }
        public Sprite CoinBronze { get; }
        public Sprite CoinSilver { get; }
        public Sprite CoinGold { get; }
        public Sprite GoldenTicket { get; }
        public Sprite Explosion { get; }
        public Sprite DetonationFlash { get; }
        public Sprite BookIcon { get; }

        public WonkaProceduralSpriteCatalog()
        {
            FloorLight = CreateTileSprite(
                new Color(0.45f, 0.26f, 0.14f, 1f),
                new Color(0.51f, 0.30f, 0.17f, 1f),
                new Color(0.36f, 0.20f, 0.10f, 1f));

            FloorDark = CreateTileSprite(
                new Color(0.34f, 0.18f, 0.10f, 1f),
                new Color(0.39f, 0.22f, 0.12f, 1f),
                new Color(0.26f, 0.13f, 0.07f, 1f));

            Border = CreateBorderSprite();
            Player = CreatePlayerSprite();
            CoinBronze = CreateCoinSprite(new Color(0.76f, 0.44f, 0.22f, 1f), new Color(0.92f, 0.65f, 0.40f, 1f), new Color(0.42f, 0.21f, 0.08f, 1f));
            CoinSilver = CreateCoinSprite(new Color(0.75f, 0.80f, 0.86f, 1f), new Color(0.95f, 0.98f, 1f, 1f), new Color(0.40f, 0.45f, 0.52f, 1f));
            CoinGold = CreateCoinSprite(new Color(0.95f, 0.74f, 0.08f, 1f), new Color(1f, 0.93f, 0.45f, 1f), new Color(0.60f, 0.42f, 0.02f, 1f));
            GoldenTicket = CreateGoldenTicketSprite();
            Explosion = CreateExplosionSprite();
            DetonationFlash = CreateDetonationFlashSprite();
            BookIcon = CreateBookIconSprite();

            _coinSprites[CoinType.Bronze] = CoinBronze;
            _coinSprites[CoinType.Silver] = CoinSilver;
            _coinSprites[CoinType.Gold] = CoinGold;
            _coinSprites[CoinType.GoldenTicket] = GoldenTicket;

            CreateFallbackEnemySprites();
        }

        public Sprite GetCoinSprite(CoinType coinType)
        {
            return _coinSprites.TryGetValue(coinType, out Sprite fallback) ? fallback : CoinBronze;
        }

        public Sprite GetEnemySprite(EnemyType enemyType)
        {
            if (_enemySprites.TryGetValue(enemyType, out Sprite fallback))
            {
                return fallback;
            }

            return _enemySprites.TryGetValue(EnemyType.Basic, out Sprite basicFallback) ? basicFallback : null;
        }

        public void Dispose()
        {
            foreach (Sprite sprite in _generatedSprites)
            {
                if (sprite != null)
                {
                    UnityEngine.Object.Destroy(sprite);
                }
            }

            foreach (Texture2D texture in _generatedTextures)
            {
                if (texture != null)
                {
                    UnityEngine.Object.Destroy(texture);
                }
            }

            _generatedSprites.Clear();
            _generatedTextures.Clear();
            _enemySprites.Clear();
            _coinSprites.Clear();
        }

        private void CreateFallbackEnemySprites()
        {
            _enemySprites[EnemyType.Basic] = CreateCandyCreatureSprite(
                new Color(0.14f, 0.68f, 0.62f, 1f),
                new Color(0.85f, 0.22f, 0.34f, 1f),
                new Color(1f, 0.95f, 0.55f, 1f));

            _enemySprites[EnemyType.Evasive] = CreateCandyCreatureSprite(
                new Color(0.26f, 0.86f, 0.62f, 1f),
                new Color(0.95f, 0.98f, 0.95f, 1f),
                new Color(0.10f, 0.35f, 0.25f, 1f));

            _enemySprites[EnemyType.Greedy] = CreateCandyCreatureSprite(
                new Color(0.32f, 0.24f, 0.78f, 1f),
                new Color(0.98f, 0.76f, 0.16f, 1f),
                new Color(1f, 0.92f, 0.30f, 1f));

            _enemySprites[EnemyType.Tank] = CreateTankEnemySprite();
            _enemySprites[EnemyType.Ghost] = CreateGhostEnemySprite();

            _enemySprites[EnemyType.Fast] = CreateCandyCreatureSprite(
                new Color(0.96f, 0.88f, 0.18f, 1f),
                new Color(0.94f, 0.24f, 0.62f, 1f),
                new Color(0.18f, 0.08f, 0.14f, 1f));

            _enemySprites[EnemyType.Mimic] = CreateCandyCreatureSprite(
                new Color(0.42f, 0.16f, 0.48f, 1f),
                new Color(0.84f, 0.88f, 0.95f, 1f),
                new Color(0.95f, 0.32f, 0.82f, 1f));

            _enemySprites[EnemyType.Immolator] = CreateImmolatorEnemySprite();
            _enemySprites[EnemyType.ToothDecay] = CreateToothDecayEnemySprite();
            _enemySprites[EnemyType.Teleporter] = CreateTeleporterEnemySprite();
        }

        private Sprite CreateTileSprite(Color baseColor, Color highlightColor, Color bevelColor)
        {
            Texture2D tex = CreateBlankTexture();
            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    bool isOuter = x == 0 || y == 0 || x == SpriteResolution - 1 || y == SpriteResolution - 1;
                    bool isInnerHighlight = (x == 2 && y >= 2 && y <= 13) || (y == 13 && x >= 2 && x <= 13);
                    Color c = isOuter ? bevelColor : (isInnerHighlight ? highlightColor : baseColor);
                    tex.SetPixel(x, y, c);
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateBorderSprite()
        {
            Texture2D tex = CreateBlankTexture();
            Color baseCocoa = new Color(0.18f, 0.08f, 0.06f, 1f);
            Color darkRim = new Color(0.10f, 0.04f, 0.03f, 1f);
            Color goldRivet = new Color(0.86f, 0.67f, 0.20f, 1f);

            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    bool edge = x == 0 || y == 0 || x == SpriteResolution - 1 || y == SpriteResolution - 1;
                    bool rivet = (x == 3 || x == 12) && (y == 3 || y == 12);
                    Color c = rivet ? goldRivet : (edge ? darkRim : baseCocoa);
                    tex.SetPixel(x, y, c);
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreatePlayerSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outline = new Color(0.12f, 0.05f, 0.16f, 1f);
            Color purpleCoat = new Color(0.46f, 0.16f, 0.62f, 1f);
            Color darkPurple = new Color(0.32f, 0.10f, 0.45f, 1f);
            Color goldAccent = new Color(0.98f, 0.80f, 0.22f, 1f);
            Color skin = new Color(0.97f, 0.82f, 0.69f, 1f);
            Color eye = new Color(0.10f, 0.08f, 0.12f, 1f);

            FillRect(tex, 4, 2, 11, 7, purpleCoat);
            FillRect(tex, 4, 2, 11, 2, darkPurple);
            FillRect(tex, 7, 3, 8, 6, goldAccent);

            FillRect(tex, 5, 7, 10, 10, skin);
            tex.SetPixel(6, 9, eye);
            tex.SetPixel(9, 9, eye);

            FillRect(tex, 3, 11, 12, 11, outline);
            FillRect(tex, 5, 12, 10, 12, goldAccent);
            FillRect(tex, 5, 13, 10, 14, purpleCoat);

            FillRect(tex, 4, 1, 11, 1, outline);
            FillRect(tex, 5, 15, 10, 15, outline);
            tex.SetPixel(3, 3, outline);
            tex.SetPixel(3, 4, outline);
            tex.SetPixel(3, 5, outline);
            tex.SetPixel(12, 3, outline);
            tex.SetPixel(12, 4, outline);
            tex.SetPixel(12, 5, outline);

            return FinalizeSprite(tex);
        }

        private Sprite CreateCoinSprite(Color bodyColor, Color shineColor, Color rimColor)
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            float center = 7.5f;

            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= 5.6f)
                    {
                        if (dist >= 4.4f)
                        {
                            tex.SetPixel(x, y, rimColor);
                        }
                        else if (dx < -0.5f && dy > 0.5f && dist < 3.5f)
                        {
                            tex.SetPixel(x, y, shineColor);
                        }
                        else
                        {
                            tex.SetPixel(x, y, bodyColor);
                        }
                    }
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateGoldenTicketSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color gold = new Color(1f, 0.84f, 0.14f, 1f);
            Color brightGold = new Color(1f, 0.96f, 0.62f, 1f);
            Color border = new Color(0.65f, 0.42f, 0.04f, 1f);

            FillRect(tex, 2, 4, 13, 11, gold);
            FillRect(tex, 2, 4, 13, 4, border);
            FillRect(tex, 2, 11, 13, 11, border);
            FillRect(tex, 2, 4, 2, 11, border);
            FillRect(tex, 13, 4, 13, 11, border);

            tex.SetPixel(2, 4, Color.clear);
            tex.SetPixel(13, 4, Color.clear);
            tex.SetPixel(2, 11, Color.clear);
            tex.SetPixel(13, 11, Color.clear);

            FillRect(tex, 4, 9, 11, 9, brightGold);
            tex.SetPixel(5, 8, border);
            tex.SetPixel(5, 7, border);
            tex.SetPixel(6, 6, border);
            tex.SetPixel(7, 7, border);
            tex.SetPixel(8, 7, border);
            tex.SetPixel(9, 6, border);
            tex.SetPixel(10, 7, border);
            tex.SetPixel(10, 8, border);

            return FinalizeSprite(tex);
        }

        private Sprite CreateCandyCreatureSprite(Color bodyColor, Color trimColor, Color eyeColor)
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outline = new Color(0.10f, 0.07f, 0.12f, 1f);

            FillRect(tex, 4, 2, 11, 12, bodyColor);
            FillRect(tex, 4, 2, 11, 4, trimColor);
            FillRect(tex, 4, 1, 11, 1, outline);
            FillRect(tex, 5, 13, 10, 13, outline);
            tex.SetPixel(6, 9, eyeColor);
            tex.SetPixel(9, 9, eyeColor);

            return FinalizeSprite(tex);
        }

        private Sprite CreateTankEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color armor = new Color(0.36f, 0.34f, 0.42f, 1f);
            Color cocoaCore = new Color(0.24f, 0.14f, 0.12f, 1f);
            Color rim = new Color(0.14f, 0.12f, 0.18f, 1f);
            Color visor = new Color(1f, 0.42f, 0.18f, 1f);

            FillRect(tex, 2, 2, 13, 13, armor);
            FillRect(tex, 4, 4, 11, 11, cocoaCore);
            FillRect(tex, 2, 1, 13, 1, rim);
            FillRect(tex, 2, 14, 13, 14, rim);
            FillRect(tex, 1, 2, 1, 13, rim);
            FillRect(tex, 14, 2, 14, 13, rim);
            FillRect(tex, 5, 9, 10, 10, visor);

            return FinalizeSprite(tex);
        }

        private Sprite CreateGhostEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color wisp = new Color(0.88f, 0.84f, 0.98f, 0.95f);
            Color shade = new Color(0.66f, 0.60f, 0.88f, 0.95f);
            Color eye = new Color(0.24f, 0.10f, 0.40f, 1f);

            FillRect(tex, 4, 4, 11, 12, wisp);
            FillRect(tex, 5, 13, 10, 13, wisp);
            FillRect(tex, 4, 2, 5, 3, shade);
            FillRect(tex, 7, 2, 8, 3, shade);
            FillRect(tex, 10, 2, 11, 3, shade);
            tex.SetPixel(6, 9, eye);
            tex.SetPixel(9, 9, eye);

            return FinalizeSprite(tex);
        }

        private Sprite CreateImmolatorEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color fieryRed = new Color(0.92f, 0.20f, 0.12f, 1f);
            Color hotOrange = new Color(1f, 0.56f, 0.10f, 1f);
            Color spark = new Color(1f, 0.95f, 0.45f, 1f);
            Color dark = new Color(0.22f, 0.05f, 0.04f, 1f);

            float center = 7.5f;
            for (int y = 1; y < 13; y++)
            {
                for (int x = 2; x < 14; x++)
                {
                    float dist = Mathf.Sqrt((x - center) * (x - center) + (y - 6.5f) * (y - 6.5f));
                    if (dist <= 5.2f)
                    {
                        tex.SetPixel(x, y, dist <= 3.0f ? hotOrange : fieryRed);
                    }
                }
            }

            tex.SetPixel(6, 7, dark);
            tex.SetPixel(9, 7, dark);
            tex.SetPixel(7, 12, dark);
            tex.SetPixel(8, 13, dark);
            tex.SetPixel(9, 14, spark);
            tex.SetPixel(10, 14, spark);
            tex.SetPixel(9, 15, hotOrange);

            return FinalizeSprite(tex);
        }

        private Sprite CreateToothDecayEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color enamel = new Color(0.94f, 0.92f, 0.84f, 1f);
            Color decay = new Color(0.56f, 0.84f, 0.20f, 1f);
            Color cavity = new Color(0.22f, 0.16f, 0.12f, 1f);

            FillRect(tex, 4, 6, 11, 13, enamel);
            FillRect(tex, 4, 2, 6, 5, enamel);
            FillRect(tex, 9, 2, 11, 5, enamel);
            FillRect(tex, 6, 9, 9, 11, decay);
            tex.SetPixel(5, 11, cavity);
            tex.SetPixel(10, 11, cavity);
            FillRect(tex, 6, 7, 9, 7, cavity);

            return FinalizeSprite(tex);
        }

        private Sprite CreateTeleporterEnemySprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outerMagenta = new Color(0.76f, 0.18f, 0.88f, 1f);
            Color innerCyan = new Color(0.32f, 0.92f, 0.96f, 1f);
            Color coreWhite = new Color(0.98f, 0.92f, 1f, 1f);

            float center = 7.5f;
            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    float dist = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    if (dist <= 5.8f)
                    {
                        if (dist <= 2.1f)
                        {
                            tex.SetPixel(x, y, coreWhite);
                        }
                        else if (dist <= 3.8f)
                        {
                            tex.SetPixel(x, y, innerCyan);
                        }
                        else
                        {
                            tex.SetPixel(x, y, outerMagenta);
                        }
                    }
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateExplosionSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color outerCaramel = new Color(0.92f, 0.42f, 0.10f, 0.92f);
            Color midGold = new Color(1f, 0.74f, 0.12f, 0.96f);
            Color hotCore = new Color(1f, 0.96f, 0.74f, 1f);

            float center = 7.5f;
            for (int y = 0; y < SpriteResolution; y++)
            {
                for (int x = 0; x < SpriteResolution; x++)
                {
                    float dx = Mathf.Abs(x - center);
                    float dy = Mathf.Abs(y - center);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    bool onCrossArm = dx <= 2.2f || dy <= 2.2f;

                    if (dist <= 3.0f)
                    {
                        tex.SetPixel(x, y, hotCore);
                    }
                    else if (dist <= 5.4f || (onCrossArm && dist <= 7.4f))
                    {
                        tex.SetPixel(x, y, midGold);
                    }
                    else if (dist <= 7.2f)
                    {
                        tex.SetPixel(x, y, outerCaramel);
                    }
                }
            }

            return FinalizeSprite(tex);
        }

        private Sprite CreateDetonationFlashSprite()
        {
            Texture2D tex = CreateBlankTexture(new Color(1f, 0.36f, 0.10f, 0.85f));
            Color rim = new Color(1f, 0.82f, 0.25f, 1f);
            for (int i = 0; i < SpriteResolution; i++)
            {
                tex.SetPixel(i, 0, rim);
                tex.SetPixel(i, SpriteResolution - 1, rim);
                tex.SetPixel(0, i, rim);
                tex.SetPixel(SpriteResolution - 1, i, rim);
            }

            return FinalizeSprite(tex);
        }

        private Texture2D CreateBlankTexture()
        {
            return CreateBlankTexture(Color.black);
        }

        private Sprite CreateBookIconSprite()
        {
            Texture2D tex = CreateBlankTexture(Color.clear);
            Color cover = new Color(0.95f, 0.77f, 0.24f, 1f);
            Color spine = new Color(0.55f, 0.34f, 0.08f, 1f);
            Color page = new Color(1f, 0.95f, 0.84f, 1f);
            Color ink = new Color(0.32f, 0.14f, 0.24f, 1f);

            // Outer gold cover
            FillRect(tex, 1, 2, 14, 13, cover);
            // Spine shadow
            FillRect(tex, 7, 2, 8, 13, spine);
            // Left and right cream pages
            FillRect(tex, 2, 3, 6, 12, page);
            FillRect(tex, 9, 3, 13, 12, page);
            // Text lines on both pages
            FillRect(tex, 3, 10, 5, 10, ink);
            FillRect(tex, 3, 8, 5, 8, ink);
            FillRect(tex, 3, 6, 5, 6, ink);
            FillRect(tex, 10, 10, 12, 10, ink);
            FillRect(tex, 10, 8, 12, 8, ink);
            FillRect(tex, 10, 6, 12, 6, ink);

            return FinalizeSprite(tex);
        }

        private Texture2D CreateBlankTexture(Color fillColor)
        {
            var tex = new Texture2D(SpriteResolution, SpriteResolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            Color[] pixels = new Color[SpriteResolution * SpriteResolution];
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = fillColor;
            }

            tex.SetPixels(pixels);
            _generatedTextures.Add(tex);
            return tex;
        }

        private Sprite FinalizeSprite(Texture2D tex)
        {
            tex.Apply();
            Sprite sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, SpriteResolution, SpriteResolution),
                new Vector2(0.5f, 0.5f),
                SpriteResolution);
            _generatedSprites.Add(sprite);
            return sprite;
        }

        private static void FillRect(Texture2D tex, int xMin, int yMin, int xMax, int yMax, Color color)
        {
            for (int y = yMin; y <= yMax; y++)
            {
                for (int x = xMin; x <= xMax; x++)
                {
                    tex.SetPixel(x, y, color);
                }
            }
        }
    }
}
