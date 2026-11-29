using System;
using System.Collections.Generic;
using IncrementalExplosions.Model;
using IncrementalExplosions.ViewContracts;

namespace IncrementalExplosions.Presenters
{
    internal static class EnemyCatalogText
    {
        private readonly struct EnemyTextMetadata
        {
            public readonly string NameKey;
            public readonly string FallbackName;
            public readonly string DescKey;
            public readonly string FallbackDesc;
            public readonly string RewardKey;
            public readonly string FallbackReward;

            public EnemyTextMetadata(
                string nameKey,
                string fallbackName,
                string descKey,
                string fallbackDesc,
                string rewardKey,
                string fallbackReward)
            {
                NameKey = nameKey;
                FallbackName = fallbackName;
                DescKey = descKey;
                FallbackDesc = fallbackDesc;
                RewardKey = rewardKey;
                FallbackReward = fallbackReward;
            }
        }

        private static readonly Dictionary<EnemyType, EnemyTextMetadata> Catalog =
            new Dictionary<EnemyType, EnemyTextMetadata>
            {
                {
                    EnemyType.Basic,
                    new EnemyTextMetadata(
                        "enemy.basic.name", "Básico",
                        "enemy.basic.desc", "Patrulla al azar por la fábrica (HP 20).",
                        "enemy.basic.reward", "1 moneda (5–50 ₩)")
                },
                {
                    EnemyType.Evasive,
                    new EnemyTextMetadata(
                        "enemy.evasive.name", "Evasivo",
                        "enemy.evasive.desc", "Huye del jugador cuando se acerca a 6 celdas o menos (HP 30).",
                        "enemy.evasive.reward", "1–2 monedas (5–100 ₩)")
                },
                {
                    EnemyType.Greedy,
                    new EnemyTextMetadata(
                        "enemy.greedy.name", "Codicioso",
                        "enemy.greedy.desc", "Persigue y devora monedas del tablero antes de que las recojas (HP 30).",
                        "enemy.greedy.reward", "1–2 monedas (5–100 ₩)")
                },
                {
                    EnemyType.Tank,
                    new EnemyTextMetadata(
                        "enemy.tank.name", "Tanque",
                        "enemy.tank.desc", "Lento y muy resistente (HP 90); avanza hacia el centro.",
                        "enemy.tank.reward", "3–4 monedas (15–200 ₩, más Plata/Oro)")
                },
                {
                    EnemyType.Ghost,
                    new EnemyTextMetadata(
                        "enemy.ghost.name", "Fantasma",
                        "enemy.ghost.desc", "Alterna 3s visible y 2s invisible, volviéndose invulnerable al daño (HP 40).",
                        "enemy.ghost.reward", "2 monedas (10–100 ₩)")
                },
                {
                    EnemyType.Fast,
                    new EnemyTextMetadata(
                        "enemy.fast.name", "Veloz",
                        "enemy.fast.desc", "Se mueve a gran velocidad cambiando de dirección al azar (HP 20).",
                        "enemy.fast.reward", "1–2 monedas (5–100 ₩)")
                },
                {
                    EnemyType.Mimic,
                    new EnemyTextMetadata(
                        "enemy.mimic.name", "Mímico",
                        "enemy.mimic.desc", "Solo se mueve cuando tú te mueves, en dirección opuesta (HP 45).",
                        "enemy.mimic.reward", "2 monedas (10–100 ₩)")
                },
                {
                    EnemyType.Immolator,
                    new EnemyTextMetadata(
                        "enemy.immolator.name", "Inmolador",
                        "enemy.immolator.desc", "Explota en cruz tras 5s eliminando enemigos cercanos sin dejar monedas (HP 40).",
                        "enemy.immolator.reward", "2 monedas al abatirlo (10–100 ₩) / 0 si detona")
                },
                {
                    EnemyType.ToothDecay,
                    new EnemyTextMetadata(
                        "enemy.toothdecay.name", "Caries",
                        "enemy.toothdecay.desc", "Busca monedas y vuelve quebradizas las adyacentes para que se rompan con explosiones (HP 50).",
                        "enemy.toothdecay.reward", "2–3 monedas (10–150 ₩)")
                },
                {
                    EnemyType.Teleporter,
                    new EnemyTextMetadata(
                        "enemy.teleporter.name", "Teletransportador",
                        "enemy.teleporter.desc", "Huye de cerca y se teletransporta a otra celda al recibir daño (HP 55).",
                        "enemy.teleporter.reward", "3 monedas (15–150 ₩)")
                }
            };

        public static string GetName(EnemyType type, Func<string, string> translate)
        {
            return Catalog.TryGetValue(type, out EnemyTextMetadata meta)
                ? Resolve(translate, meta.NameKey, meta.FallbackName)
                : type.ToString();
        }

        public static string GetDescription(EnemyType type, Func<string, string> translate)
        {
            return Catalog.TryGetValue(type, out EnemyTextMetadata meta)
                ? Resolve(translate, meta.DescKey, meta.FallbackDesc)
                : string.Empty;
        }

        public static string GetReward(EnemyType type, Func<string, string> translate)
        {
            return Catalog.TryGetValue(type, out EnemyTextMetadata meta)
                ? Resolve(translate, meta.RewardKey, meta.FallbackReward)
                : string.Empty;
        }

        public static List<TutorialEnemyEntryDto> BuildTutorialEntries(
            IReadOnlyList<Enemy> orderedPrototypes,
            Func<string, string> translate)
        {
            var entries = new List<TutorialEnemyEntryDto>(orderedPrototypes != null ? orderedPrototypes.Count : 0);
            if (orderedPrototypes == null)
            {
                return entries;
            }

            for (int i = 0; i < orderedPrototypes.Count; i++)
            {
                EnemyType type = orderedPrototypes[i].Type;
                entries.Add(new TutorialEnemyEntryDto(
                    type,
                    GetName(type, translate),
                    GetDescription(type, translate),
                    GetReward(type, translate)));
            }

            return entries;
        }

        private static string Resolve(Func<string, string> translate, string key, string fallback)
        {
            if (translate == null || string.IsNullOrEmpty(key))
            {
                return fallback;
            }

            string result = translate(key);
            return string.IsNullOrEmpty(result) || result == key ? fallback : result;
        }
    }
}
