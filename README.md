# BrixCMS

> Open-source, block-based CMS for .NET 10. Build pages visually, ship AI-powered chatbots, and run everything on a single SQLite file.

[![NuGet](https://img.shields.io/nuget/v/BrixCMS.Open.Templates?label=nuget)](https://www.nuget.org/packages/BrixCMS.Open.Templates)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![GitHub Stars](https://img.shields.io/github/stars/Learsi23/BrixCMS?style=social)](https://github.com/Learsi23/BrixCMS/stargazers)

---

## What is BrixCMS?

BrixCMS is a free, self-hosted CMS built on ASP.NET Core 10 + Blazor. No Docker required, no managed cloud, no SaaS subscription. Drop it on any server with .NET installed and you're live in minutes.

**Who is it for?**
- .NET developers who don't want to reach for WordPress
- Agencies building client sites on a familiar stack
- Teams that need GDPR-compliant hosting (no data leaves your server by default)

---

## Features

| | |
|---|---|
| **Starter sites** | Begin with a blank, portfolio, restaurant, shop or blog site |
| **50+ content blocks** | Hero, cards, testimonials, FAQs, galleries, maps, video, countdown, tabs, and more |
| **AI chatbot** | Embed a PDF-trained chatbot on any page — Ollama (local, free, private) or Gemini (cloud, free tier) |
| **Visual editor** | Drag-and-drop block builder in the admin panel — no code required |
| **Live text editing** | Double-click any highlighted text directly on the live preview to edit it in place — saves in the background, no reload |
| **Device preview** | Toggle Desktop / Tablet / Mobile on the preview page — a real iframe, so Tailwind's responsive breakpoints actually re-trigger |
| **Page history** | Every publish is snapshotted automatically; roll back to any prior version from the editor in one click |
| **Multi-admin** | Invite team members; the owner manages access |
| **PDF semantic search** | Drop PDFs in `wwwroot/Data/` and the chatbot answers questions about them |
| **SEO ready** | Meta, OG tags, canonical URLs, XML sitemap |
| **GDPR-friendly** | AI defaults to local Ollama — zero data to external services |
| **Single SQLite file** | No Postgres, no Redis, no infra overhead |
| **Headless API** | `GET /api/content/pages/{slug}` — serve content to Next.js, Nuxt or any frontend |
| **Newsletter** | Built-in subscriber capture and API endpoint |
| **Cookie banner** | GDPR cookie consent block out of the box |

---

## Tech Stack

| Layer | Technology |
|---|---|
| Framework | ASP.NET Core 10 |
| UI | Blazor Server + Razor Views |
| Database | SQLite via EF Core 10 |
| AI | Microsoft.Extensions.AI (Ollama local · Gemini cloud) |
| Semantic search | In-memory vector store (Semantic Kernel) |
| Styling | Tailwind CSS (CDN) + Alpine.js |
| Rich text | TinyMCE |

---

## Quick Start

**Prerequisites:** [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Option A — dotnet new (recommended)
```bash
dotnet new install BrixCMS.Open.Templates
dotnet new brixcms -n MyWebsite
cd MyWebsite
dotnet run
```

**Starter sites.** Choose what your site begins with:

```bash
dotnet new brixcms -n MyWebsite --StarterSite restaurant
```

| Name | What you get |
|---|---|
| `blank` (default) | One welcome page to replace with your own |
| `portfolio` | Work, about and contact pages |
| `restaurant` | Menu with prices, opening hours and table requests |
| `shop` | A product catalogue. Visitors order by message; there is no online payment |
| `blog` | Articles, about page and newsletter |

Texts and pictures are samples: change them in the admin panel. If you cloned the repo, set `"StarterSite"` in `appsettings.json` before the first run.

### Option B — clone the repo
```bash
git clone https://github.com/Learsi23/BrixCMS
cd BrixCMS/BrixCMS.Open
dotnet run
```

Open `https://localhost:5001` — your site is running.

Admin panel: `https://localhost:5001/Manager`  
First login: `admin@brix.com` with the one-time password printed in the console the first time the site starts. You choose your own right after.

Lost the password? Stop the site, start it once with a temporary one, sign in with it and choose your own:

```bash
dotnet run -- --AdminRecoveryPassword NewPassword
```

> ⚠️ **Don't `dotnet add package BrixCMS.Open.Core` expecting the admin panel.** That package is headless-only — DbContext, services and the Content API, with no MVC Controllers or Razor Views — so `/Manager` (and any `MapBrixCmsAdmin()` route) will 404 if it's the only BrixCMS package in your project. Use Option A or B above for the full CMS with the visual admin panel; reach for `BrixCMS.Open.Core` only if you're embedding the headless engine into an app that brings its own admin UI.

---

## AI Chatbot Setup

BrixCMS.Open supports two AI modes: **local** (Ollama, free, zero data leaves your server) and **cloud** (Gemini — BYOK). You can switch between them from the admin panel at **Configuration → Chatbot & Security**, no code changes needed.

### Option A — Ollama (local, default)

```bash
# Install Ollama from https://ollama.com, then:
ollama pull llama3.1:8b   # chat model
ollama pull all-minilm    # embeddings for PDF search
```

No configuration needed — BrixCMS connects to `http://localhost:11434` automatically. You can also download models directly from the admin panel.

### Option B — Gemini (cloud, free tier available)

1. Get a free API key at [aistudio.google.com/app/apikey](https://aistudio.google.com/app/apikey) — Gemini 2.5 Flash Lite is free (60 req/min, 1 M tokens/day).
2. Open the admin panel → **Configuration → Chatbot & Security**.
3. Paste your key in the Gemini section and click **Save**.
4. Pick a model (`gemini-2.5-flash-lite` / `gemini-2.5-flash` / `gemini-2.5-pro`) and click **Set Active**.

The key is stored encrypted at rest (AES-256-GCM) and never leaves your server. If Gemini is unavailable the system falls back to Ollama automatically.

### PDF-trained chatbot

Drop any PDF into `wwwroot/Data/` (or upload via the admin panel). On startup BrixCMS ingests it into the local vector store and the `ChatBlock` answers questions about it with source citations. Works with both Ollama and Gemini.

---

## Block Reference

### Layout
`GridColumn` · `FullColumnBlock` · `SpacerBlock` · `DividerBlock` · `BannerBlock`

### Content
`HeroBlock` · `HeroFlexibleBlock` · `TextBlock` · `MarkdownBlock` · `ImageBlock` · `CardBlock` · `IconCardBlock` · `StatsBlock` · `CTABannerBlock` · `LogoStripBlock` · `TimelineBlock` · `TestimonialsBlock` · `SocialProofBlock` · `TeamBlock` · `FeatureGridBlock` · `FeatureListBlock` · `MenuBlock` · `OpeningHoursBlock` · `TableBlock` · `CodeBlock`

### Media
`GalleryBlock` · `VideoBlock` · `FlexibleImageTextBlock` · `MapBlock` · `BeforeAfterBlock` · `AudioBlock` · `LottieBlock` · `QRCodeBlock`

### Interactive
`ButtonLinkBlock` · `AccordionBlock` · `TabsBlock` · `FAQBlock` · `CountdownBlock` · `NewsletterBlock` · `CookieBannerBlock` · `DropdownBlock`

### AI / Blazor
`ChatBlock` · `FloatingChatBlock` · `ContactFormBlock`

---

## Headless API

BrixCMS exposes a read-only JSON API so you can use it as a backend for any frontend — Next.js, Nuxt, React, Vue, Flutter, or anything that speaks HTTP.

All endpoints return JSON. No authentication required for published content.

---

### `GET /api/content/pages`

Returns all published pages with their SEO metadata. Use this to build navigation, sitemaps, or a page list in your frontend.

**Response**
```json
[
  {
    "id": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
    "title": "Home",
    "slug": "",
    "metaDescription": "Welcome to my site — built with BrixCMS.",
    "ogImage": "/images/og-home.jpg",
    "metaKeywords": "cms, dotnet, open source",
    "publishedAt": "2025-01-15T10:30:00Z",
    "sortOrder": 0,
    "pageType": "standard"
  },
  {
    "id": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
    "title": "About",
    "slug": "about",
    "metaDescription": "Learn more about us.",
    "ogImage": null,
    "metaKeywords": null,
    "publishedAt": "2025-01-16T08:00:00Z",
    "sortOrder": 1,
    "pageType": "standard"
  }
]
```

---

### `GET /api/content/pages/{slug}`

Returns a single published page with its full **nested block tree**. The home page has an empty slug (`""`).

```
GET /api/content/pages/about
GET /api/content/pages/        ← home page
```

**Response**
```json
{
  "id": "7c9e6679-7425-40de-944b-e07fc1f90ae7",
  "title": "About",
  "slug": "about",
  "metaDescription": "Learn more about us.",
  "ogImage": "/images/about-og.jpg",
  "metaKeywords": "about, team",
  "publishedAt": "2025-01-16T08:00:00Z",
  "pageType": "standard",
  "blocks": [
    {
      "id": "a1b2c3d4-0000-0000-0000-000000000001",
      "parentId": null,
      "type": "HeroBlock",
      "sortOrder": 0,
      "data": {
        "title": "We build great products",
        "subtitle": "A small team with big ambitions.",
        "buttonText": "Get started",
        "buttonUrl": "/contact",
        "backgroundImage": "/images/hero-bg.jpg"
      },
      "children": []
    },
    {
      "id": "a1b2c3d4-0000-0000-0000-000000000002",
      "parentId": null,
      "type": "GridColumn",
      "sortOrder": 1,
      "data": { "columns": 2 },
      "children": [
        {
          "id": "a1b2c3d4-0000-0000-0000-000000000003",
          "parentId": "a1b2c3d4-0000-0000-0000-000000000002",
          "type": "TextBlock",
          "sortOrder": 0,
          "data": { "content": "<p>Our mission is...</p>" },
          "children": []
        },
        {
          "id": "a1b2c3d4-0000-0000-0000-000000000004",
          "parentId": "a1b2c3d4-0000-0000-0000-000000000002",
          "type": "ImageBlock",
          "sortOrder": 1,
          "data": { "src": "/images/team.jpg", "alt": "Our team" },
          "children": []
        }
      ]
    }
  ]
}
```

Blocks that act as containers (e.g. `GridColumn`) nest their child blocks under `children`. Leaf blocks have an empty `children` array.

---

### `GET /api/content/pages/{slug}/blocks`

Returns a **flat list** of all blocks for a page, without nesting. Use this when you want to build your own tree or render blocks in a custom order.

```json
[
  {
    "id": "a1b2c3d4-0000-0000-0000-000000000001",
    "parentId": null,
    "type": "HeroBlock",
    "sortOrder": 0,
    "data": {
      "title": "We build great products",
      "buttonText": "Get started",
      "buttonUrl": "/contact"
    }
  },
  {
    "id": "a1b2c3d4-0000-0000-0000-000000000002",
    "parentId": null,
    "type": "GridColumn",
    "sortOrder": 1,
    "data": { "columns": 2 }
  },
  {
    "id": "a1b2c3d4-0000-0000-0000-000000000003",
    "parentId": "a1b2c3d4-0000-0000-0000-000000000002",
    "type": "TextBlock",
    "sortOrder": 0,
    "data": { "content": "<p>Our mission is...</p>" }
  }
]
```

---

### `POST /api/newsletter/subscribe`

Subscribe an email address to the newsletter.

**Request body**
```json
{ "email": "user@example.com", "name": "Alice" }
```

**Responses**

| Status | Body |
|--------|------|
| `200 OK` | `{ "ok": true }` |
| `400 Bad Request` | `{ "error": "Invalid email address." }` |
| `409 Conflict` | `{ "error": "You are already subscribed." }` |

---

### Error responses

All error responses follow the same shape:
```json
{ "error": "Page not found." }
```

404 is returned when a page does not exist or is unpublished.

---

### Consuming the API from Next.js

```ts
// lib/brixcms.ts
const BASE = process.env.BRIX_URL ?? 'https://your-brixcms-host.com';

export async function getPage(slug: string) {
  const res = await fetch(`${BASE}/api/content/pages/${slug}`, {
    next: { revalidate: 60 },   // ISR — revalidate every 60 seconds
  });
  if (!res.ok) return null;
  return res.json();
}

export async function getAllPages() {
  const res = await fetch(`${BASE}/api/content/pages`);
  return res.json();
}
```

```tsx
// app/[slug]/page.tsx
import { getPage, getAllPages } from '@/lib/brixcms';

export async function generateStaticParams() {
  const pages = await getAllPages();
  return pages.map((p: any) => ({ slug: p.slug || '' }));
}

export default async function CmsPage({ params }: { params: { slug: string } }) {
  const page = await getPage(params.slug);
  if (!page) notFound();
  // render page.blocks however you like
}
```

---

## Configuration

**`appsettings.json`** — set before deploying:

```json
{
  "EncryptionKey": "your-32-char-minimum-secret-key!!",
  "SmtpSettings": {
    "SmtpServer": "smtp.resend.com",
    "SmtpPort": 465,
    "SmtpUsername": "resend",
    "SmtpPassword": "YOUR_API_KEY",
    "FromEmail": "hello@yourdomain.com"
  },
  "Ollama": {
    "ChatModel": "llama3.1:8b",
    "EmbeddingModel": "all-minilm:latest"
  }
}
```

Use [User Secrets](https://learn.microsoft.com/en-us/aspnet/core/security/app-secrets) or environment variables for all sensitive values in production.

---

## Deployment

BrixCMS runs on any server with .NET 10. No Docker required.

```bash
dotnet publish -c Release -o ./publish
# Copy ./publish to your server and run:
dotnet BrixCMS.Open.dll
```

Works on: **Azure App Service** · **DigitalOcean** · **Hetzner** · **VPS with systemd**

For Azure Sweden North (recommended for Swedish GDPR compliance), use the standard App Service Linux plan.

---

## Project Structure

```
BrixCMS.Open/
├── Areas/Manager/          # Admin panel (login, pages, media, team, backup)
├── Components/             # Blazor components (chat UI, contact form, interactive blocks)
├── Controllers/            # CMS, API, sitemap
├── Data/                   # EF Core context + entity models
├── Models/                 # 50+ block type definitions
├── Services/               # Auth, AI, PDF ingestion, email, encryption
├── Views/                  # Razor views (blocks, layouts, admin)
├── wwwroot/                # Static assets + PDF data folder
├── Program.cs              # App startup
└── appsettings.json        # Configuration
```

---

## vs BrixCMS Pro

| Feature | Open | Pro |
|---|---|---|
| All 50+ blocks | ✅ | ✅ |
| AI chatbot (Ollama local) | ✅ | ✅ |
| Cloud AI — Gemini (BYOK, free tier) | ✅ | ✅ |
| Multi-admin with role-based permissions | ✅ | ✅ |
| Visual drag-and-drop editor | ✅ | ✅ |
| Headless REST API | ✅ | ✅ |
| PDF semantic search | ✅ | ✅ |
| SQLite / SQL Server / PostgreSQL | ✅ | ✅ |
| Figma import | — | ✅ |
| AI page generator | — | ✅ |
| E-commerce (Stripe) | — | ✅ |
| White-label admin panel | — | ✅ |
| Priority support | — | ✅ |

BrixCMS Pro is in development and not available yet.

---

## Security Notes

- Passwords: PBKDF2-SHA256, 100,000 iterations
- API keys: AES-256-GCM encrypted at rest
- 2FA: TOTP (RFC 6238) — works with Google Authenticator, Authy, Microsoft Authenticator; 5 wrong codes discard the half-finished login
- Admin sessions: cookie auth re-validated against the database on every request — deleting an admin, changing a password or toggling 2FA revokes existing sessions immediately; permission changes apply on the next request
- Authorization: every `/Manager` controller requires a signed-in admin by default; Pages, Media, Navbar & Footer, Chatbot and Backup actions each require their permission (not just their index page)
- Rate limiting (per client IP): 5 logins/min, 5 2FA codes/min, 120 Content API calls/min, 5 newsletter sign-ups/min, 300 `/img` resizes/min, 600 requests/min overall. Behind a reverse proxy, enable [forwarded headers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer) so the real client IP is used
- User content: HTML fields are sanitized on render (HtmlSanitizer), link URLs with `javascript:`/`data:` schemes are dropped, and filesystem paths from requests are confined to their folder
- Uploads: extension and MIME type must both be allowed; SVGs are served with a sandboxing Content-Security-Policy
- Security headers (static files included): X-Frame-Options, X-Content-Type-Options, Referrer-Policy, Permissions-Policy, baseline Content-Security-Policy (`frame-ancestors`, `base-uri`, `object-src`)
- First login: the first admin gets a random one-time password, shown once in the startup log; it (or an `AdminRecoveryPassword` reset) has to be changed before the rest of the admin panel opens
- `EncryptionKey`: outside Development the app refuses to start while it is the appsettings.json placeholder or shorter than 32 characters. Changing it makes previously saved AI keys unreadable — re-enter them afterwards
- AI chatbot: 10 messages/min per visitor (`Chat:MessagesPerMinute`), 2,000 characters per message, the last 20 messages sent as context

---

## Changelog

### v1.6.1
- The first login is easy to find in the console, and the sign-in page explains how to get in or set a new password
- Missing pages show a proper "Page not found" page with status 404

### v1.6.0
- **Starter sites**: blank, portfolio, restaurant, shop or blog. The old demo pages are gone
- Site name in the menu (when there is no logo) and in the browser tab
- "Built with Brix" in the footer can be turned off in Configuration
- Fixed: a page called Home could be removed after a restart when another page was published
- Fixed: Sticky, Shadow and other boxes in Configuration can be turned off

### v1.5.2
- **Upgrade note**: pages now need the new `pages` permission. The owner has to grant it to existing team members under Security; until then they cannot edit pages
- The first admin gets a random one-time password instead of `admin123`
- `AddBrixCms()` protects the whole Manager area by default, also in hosts that copy the admin UI
- Fixed script injection through the Card, Countdown, Video, Tabs, Hero, Full Column and Grid Column blocks. The Video block only accepts YouTube and Vimeo links
- The template package no longer contains a `.git` folder
- Image resizing uses SkiaSharp (MIT) instead of ImageSharp; vulnerable dependencies updated or removed

### v1.4.0 (2026-05-31)
- **Navbar auto-shows published pages**: Unhandled top-level published pages now appear automatically alongside configured menu items, with dropdown children support
- **Seed items auto-clear**: First real page publish removes seed menu items and footer page links
- **Fixed 404 on root URL**: `MapFallbackToController` replaces the broken `pattern: ""` route
- **Fixed admin anti-forgery**: Save Settings page no longer shows the anti-forgery class name
- **Improved route ordering**: CMS catch-all route now registered before `MapRazorComponents<App>()`
- **Full changelog**: [GitHub Releases](https://github.com/Learsi23/BrixCMS/releases)

---

## Support the Project

If BrixCMS saves you time or helps your project, please **[give it a star on GitHub](https://github.com/Learsi23/BrixCMS/stargazers)** ⭐ — it takes two seconds and helps others discover it.

[![Star on GitHub](https://img.shields.io/github/stars/Learsi23/BrixCMS?style=for-the-badge&logo=github&label=Star%20on%20GitHub&color=22c55e)](https://github.com/Learsi23/BrixCMS/stargazers)

You can also help by:
- Sharing on social media / dev communities (tag `#BrixCMS`)
- Writing a blog post or tutorial
- Opening issues and PRs — all contributions welcome!

---

## License

MIT — free to use, modify, and distribute, including commercially. Keep the copyright and license notice in copies of the code. The "BrixCMS" credit in the site footer is appreciated, not required.

