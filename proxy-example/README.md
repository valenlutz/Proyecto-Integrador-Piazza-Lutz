# Gemini Trivia Proxy Example (Server-Side)

To keep your Google Gemini API key completely out of Unity WebGL builds and Git history, `GeminiTriviaService` sends a `POST` request to a lightweight serverless proxy that holds `GEMINI_API_KEY` as a server secret.

If no proxy URL is configured (or if the proxy fails/times out), `FallbackTriviaService` automatically falls back to `Resources/Data/trivia_bank.json` (60 curated ES/EN questions).

---

## Option A: Deploy to Cloudflare Workers (2 minutes)

1. Install Wrangler CLI and log in:
   ```bash
   npm install -g wrangler
   wrangler login
   ```
2. Create a minimal `wrangler.toml` next to `cloudflare-worker.js`:
   ```toml
   name = "wonka-trivia-proxy"
   main = "cloudflare-worker.js"
   compatibility_date = "2025-01-01"
   ```
3. Store your Gemini API key securely as a Worker secret:
   ```bash
   wrangler secret put GEMINI_API_KEY
   ```
4. Deploy:
   ```bash
   wrangler deploy
   ```
5. Copy the printed URL (e.g. `https://wonka-trivia-proxy.<your-subdomain>.workers.dev`).

---

## Option B: Deploy to Vercel Serverless Functions (2 minutes)

1. Create a folder with `api/trivia.js` containing the code from `vercel-api-trivia.js`.
2. Deploy with Vercel CLI (or link a repo in the Vercel dashboard):
   ```bash
   npx vercel
   ```
3. Add `GEMINI_API_KEY` under **Project Settings → Environment Variables** and redeploy (`npx vercel --prod`).
4. Copy the endpoint URL (e.g. `https://<your-project>.vercel.app/api/trivia`).

---

## Verify the Proxy Endpoint

```bash
curl -X POST https://<your-proxy-url> \
  -H "Content-Type: application/json" \
  -d '{"difficulty":12,"language":"es","theme":"Charlie and the Chocolate Factory and general knowledge"}'
```

Expected response:
```json
{
  "question": "...",
  "options": ["...", "...", "...", "..."],
  "correctIndex": 0,
  "difficulty": 12
}
```

---

## Wire the URL in Unity

1. Open `ProyectoIntegrador/Assets/Resources/Config/GameConfig.asset` in the Unity Inspector.
2. Paste your proxy URL into **Gemini Proxy Url** (or enable **Use Inspector Api Overrides** on `GameBootstrapper` in `SampleScene.unity`).
3. Ensure **Simulate Offline** is unchecked, press Play, and complete a round to see **Fuente: IA Gemini / Source: Gemini AI** on the Trivia result screen.
