# Website

Next.js 14 dashboard with five pages: Overview, Lanes, Violations, Reports and Settings.

## Run it locally

You need Node 18.17 or later and a running [backend](../Project%20Backend/README.md).

1. Copy `.env.example` to `.env.local` and fill it in.
2. Run:
   ```
   npm install
   npm run dev
   ```
3. Open `http://localhost:3000`.

| Command | Purpose |
|---|---|
| `npm run build` | Production build |
| `npm run typecheck` | TypeScript check |
| `npm run lint` | ESLint, where warnings also fail |
| `npm test` | Tests |

## Deploy to Vercel

Choose `Project Frontend` as the root directory and set the variables listed in `.env.example`. See [docs/deployment.md](../docs/deployment.md).

## What the figures mean

- **Signals and counts** come from the ESP32's latest report. If it is more than 30 seconds old, the page shows "Unknown" instead of the old state.
- **Vehicles** are arrivals counted by sensor A, not the length of a queue.
- **A gap in a chart** means there are no records. It does not mean zero vehicles.
- **"Not measured"** means the photos arrived without a valid speed.
- **The speed limit** is set in the Nano firmware, so the website only displays it.

If the backend cannot be reached, pages show the error and keep the last real data. They never show sample data.
