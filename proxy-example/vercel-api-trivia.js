/**
 * Vercel Serverless Function proxy for Incremental Explosions (Wonka Edition).
 *
 * Place this file at `api/trivia.js` in a Vercel project and set the
 * `GEMINI_API_KEY` environment variable in Vercel Project Settings.
 *
 * Request (POST JSON):
 *   { "difficulty": 1..50, "language": "es"|"en"|..., "theme": "..." }
 *
 * Response (200 JSON):
 *   { "question": "...", "options": ["A","B","C","D"], "correctIndex": 0..3, "difficulty": 1..50 }
 */

const MODEL_NAME = "gemini-3.1-flash-lite";

const SUBTOPICS = [
  "world geography and capitals",
  "astronomy and space exploration",
  "human biology and nature",
  "world history and ancient civilizations",
  "physics, chemistry, and everyday science",
  "famous inventions and technology",
  "classic and modern cinema",
  "music, instruments, and composers",
  "international sports and Olympics",
  "world literature and famous novels",
  "mythology and folklore",
  "visual arts, painting, and architecture",
  "history of cacao, chocolate, and confectionery",
  "animals and marine life",
  "mathematics, logic, and numbers",
  "landmarks and wonders of the world",
  "Charlie and the Chocolate Factory: the five ticket-winning children and their fates",
  "Charlie and the Chocolate Factory: Oompa-Loompas, Loompaland, and factory rooms",
  "Charlie and the Chocolate Factory: Wonka's strange candies, inventions, and the Great Glass Elevator",
  "food science and famous dishes around the world",
];

const LANGUAGE_NAMES = {
  es: "Spanish",
  en: "English",
  de: "German",
  fr: "French",
  it: "Italian",
  pt: "Portuguese",
  ru: "Russian",
  "zh-CN": "Simplified Chinese",
  ja: "Japanese",
  ko: "Korean",
};

export default async function handler(req, res) {
  res.setHeader("Access-Control-Allow-Origin", "*");
  res.setHeader("Access-Control-Allow-Methods", "POST, OPTIONS");
  res.setHeader("Access-Control-Allow-Headers", "Content-Type, Accept");

  if (req.method === "OPTIONS") {
    return res.status(204).end();
  }

  if (req.method !== "POST") {
    return res.status(405).json({ error: "Method not allowed. Use POST." });
  }

  const apiKey = process.env.GEMINI_API_KEY;
  if (!apiKey) {
    return res.status(500).json({ error: "Server missing GEMINI_API_KEY environment variable." });
  }

  const payload = typeof req.body === "string" ? safeJsonParse(req.body) : req.body;
  if (!payload || typeof payload !== "object") {
    return res.status(400).json({ error: "Invalid JSON request body." });
  }

  const difficulty = clampInt(payload.difficulty, 1, 50, 1);
  const language = typeof payload.language === "string" && payload.language.trim()
    ? payload.language.trim()
    : "es";
  const languageName = LANGUAGE_NAMES[language] || "Spanish";
  const theme = typeof payload.theme === "string" && payload.theme.trim()
    ? payload.theme.trim()
    : "Charlie and the Chocolate Factory and general knowledge";

  const subtopic = SUBTOPICS[Math.floor(Math.random() * SUBTOPICS.length)];
  const variationSeed = Math.random().toString(36).slice(2, 8);

  const prompt = [
    `Generate exactly ONE original, specific multiple-choice trivia question (variation #${variationSeed}).`,
    `Write BOTH the question and ALL 4 options strictly in ${languageName} (${language}). Do not mix languages.`,
    `Specific focus category for this question: ${subtopic} (overall game theme context: ${theme}).`,
    `Target difficulty: ${difficulty} on a 1 (very easy) to 50 (expert) scale.`,
    `Avoid repetitive cliché questions (never ask who owns the chocolate factory or who wrote Charlie and the Chocolate Factory).`,
    `Return strictly valid JSON with keys: "question" (string), "options" (array of exactly 4 distinct concise strings), "correctIndex" (integer 0..3), and "difficulty" (integer ${difficulty}).`,
  ].join(" ");

  const geminiUrl =
    `https://generativelanguage.googleapis.com/v1beta/models/${MODEL_NAME}:generateContent?key=${encodeURIComponent(apiKey)}`;

  const geminiBody = {
    contents: [{ role: "user", parts: [{ text: prompt }] }],
    generationConfig: {
      temperature: 1.1,
      maxOutputTokens: 256,
      thinkingConfig: { thinkingLevel: "minimal" },
      responseMimeType: "application/json",
      responseSchema: {
        type: "OBJECT",
        properties: {
          question: { type: "STRING" },
          options: {
            type: "ARRAY",
            items: { type: "STRING" },
            minItems: 4,
            maxItems: 4,
          },
          correctIndex: { type: "INTEGER" },
          difficulty: { type: "INTEGER" },
        },
        required: ["question", "options", "correctIndex", "difficulty"],
      },
    },
  };

  try {
    const upstream = await fetch(geminiUrl, {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify(geminiBody),
    });

    if (!upstream.ok) {
      return res.status(502).json({ error: `Gemini upstream error (${upstream.status})` });
    }

    const data = await upstream.json();
    const rawText = data?.candidates?.[0]?.content?.parts?.[0]?.text;
    if (!rawText) {
      return res.status(502).json({ error: "Empty response from Gemini." });
    }

    const trivia = safeJsonParse(rawText);
    if (!isValidTrivia(trivia)) {
      return res.status(502).json({ error: "Malformed trivia schema from Gemini." });
    }

    const cleanedOptions = trivia.options.map((opt) => String(opt).trim());
    const shuffled = shuffleOptions(cleanedOptions, trivia.correctIndex);

    return res.status(200).json({
      question: trivia.question.trim(),
      options: shuffled.options,
      correctIndex: shuffled.correctIndex,
      difficulty: clampInt(trivia.difficulty, 1, 50, difficulty),
    });
  } catch (err) {
    return res.status(500).json({ error: err?.message || "Unexpected proxy error." });
  }
}

function shuffleOptions(options, correctIndex) {
  const indexed = options.map((text, idx) => ({ text, isCorrect: idx === correctIndex }));
  for (let i = indexed.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1));
    const tmp = indexed[i];
    indexed[i] = indexed[j];
    indexed[j] = tmp;
  }
  return {
    options: indexed.map((item) => item.text),
    correctIndex: indexed.findIndex((item) => item.isCorrect),
  };
}

function safeJsonParse(str) {
  try {
    return JSON.parse(str);
  } catch {
    return null;
  }
}

function clampInt(value, min, max, fallback) {
  const num = Number(value);
  if (!Number.isFinite(num)) return fallback;
  return Math.max(min, Math.min(max, Math.round(num)));
}

function isValidTrivia(obj) {
  return (
    obj &&
    typeof obj.question === "string" &&
    obj.question.trim().length > 0 &&
    Array.isArray(obj.options) &&
    obj.options.length === 4 &&
    obj.options.every((opt) => typeof opt === "string" && opt.trim().length > 0) &&
    Number.isInteger(obj.correctIndex) &&
    obj.correctIndex >= 0 &&
    obj.correctIndex <= 3
  );
}
