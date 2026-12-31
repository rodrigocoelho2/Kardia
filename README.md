<p align="center">
  <img src="docs/images/banner.png" alt="Kardia — Wake up knowing how ready you are." width="100%">
</p>

<p align="center">
  A <b>self-hosted</b> recovery coach for the <b>Apple Watch</b> and <b>Garmin</b>: a morning <b>recovery</b> score, a <b>sleep</b> coach,<br>
  a daily <b>strain</b> target and a <b>biological age</b> you can move — on the phone and on the computer, on your own server.
</p>

<p align="center">
  <img alt=".NET 10" src="https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white">
  <img alt="ASP.NET Core" src="https://img.shields.io/badge/ASP.NET%20Core-WebApi%20%2B%20MVC-5C2D91">
  <img alt="SQL Server" src="https://img.shields.io/badge/SQL%20Server-Dapper%20%2B%20stored%20procedures-CC2927?logo=microsoftsqlserver&logoColor=white">
  <img alt="Apple Watch" src="https://img.shields.io/badge/Apple%20Watch-Health%20Auto%20Export%20%C2%B7%20Shortcuts-000000?logo=apple&logoColor=white">
  <img alt="Docker" src="https://img.shields.io/badge/Docker-UGREEN%20NAS-2496ED?logo=docker&logoColor=white">
  <img alt="CI" src="https://github.com/rodrigocoelho2/Kardia/actions/workflows/ci.yml/badge.svg?branch=main">
</p>

<p align="center">
  <a href="#features">Features</a> ·
  <a href="#screenshots">Screenshots</a> ·
  <a href="#quick-start-docker-on-the-nas">Quick start</a> ·
  <a href="#connecting-the-apple-watch">Apple Watch</a> ·
  <a href="#connecting-a-garmin">Garmin</a> ·
  <a href="#notifications-and-the-ai-coach">Notifications & AI</a> ·
  <a href="#how-the-scores-work">The scores</a> ·
  <a href="#development">Development</a>
</p>

<p align="center">
  <img src="docs/images/hero.png" alt="Kardia: Today on the computer and on the phone" width="100%">
</p>

> Kardia isn't a medical device. The scores are estimates for training and sleep, not a diagnosis.

---

## Features

**Every morning**

- **Recovery, 1–99%**: last night's heart rate variability, resting heart rate, sleep, breathing and wrist temperature
  against **your own 30-day normal**. Green (67+) means push, yellow means a steady day, red means take it easy.
  The Recovery screen shows what moved it, each part against your normal, and 30 days of HRV.
- **A coach that reads the numbers**: one headline and a few lines a day — how hard to go, how much sleep you owe,
  when to be in bed, and which habit has been costing you.
- **Today on one screen**: the three rings, calories, steps, active minutes, tonight's bedtime, the last 14 days of
  recovery against strain, the heart rate through the day, last night's stages and your vitals with sparklines.

**Sleep**

- **Stages** (awake, REM, light, deep) on a hypnogram, the number of 90-minute cycles, efficiency (asleep vs in bed)
  and consistency (how regular your bed and wake times are).
- **Sleep need that moves**: a base (7 h 30 by default, yours in Settings) plus extra after a hard day plus a part of
  the last three nights' debt. Kardia works out **when to be in bed** to wake at your usual time.

**Strain**

- **Strain, 0–21**: the load on your heart through the day (Banister TRIMP from heart rate per minute, on a curve so
  the last points are the hardest), with **five heart-rate zones** and every workout with its own strain and curve.
- **A target that follows recovery**: a green morning asks for more, a red one for less. Kardia tells you how many
  minutes in zone 2 would get you there.

**Biological age**

- **Your body against the calendar**: cardio fitness (VO₂ max), resting heart rate, HRV, sleep, sleep consistency,
  steps, active minutes and BMI, each compared with what's typical for your age and sex, each worth years up or down.
- **Pace of ageing** over the last three months (0.6× = ageing slower than the calendar), and six months of history.
- It needs two weeks of data and moves slowly on purpose: one bad week can't swing it.

**Health Monitor** (like WHOOP's)

- Last night's **HRV, resting heart rate, respiratory rate, blood oxygen and wrist temperature**, each against **your
  own typical range** (your 30-day mean ± 1.5 spreads, learnt from a week of nights): green in range, orange outside,
  red far outside. Two or more outside at once shows on Today and can send a notification.
- A **30-day or 6-month report** with every night, the range and the days outside, to **print or save as PDF** for a
  conversation with your doctor. It shows numbers, never a diagnosis.

**Stress monitor and energy bank** (like WHOOP's and Bevel's)

- **Stress, 0–3, through the day**: your heart rate above its resting level in 10-minute blocks while you're **still**
  — workouts, walking (timed steps) and the minutes your heart settles after them are left out. Low, medium and high
  minutes, the day's average and the stress right now.
- **Energy bank, 0–100**: you wake up with your recovery; being awake, moving and stress spend it through the day —
  with what went where.

**Heart-rate recovery**

- After every workout that gets your heart above 110 bpm, how many beats it falls in the **first one and two minutes**
  (using the Watch's minutes after you stop), on each workout and over 60 days. It climbs as your fitness builds.

**Cardio load** (like Bevel's)

- The last **7 days of heart load against the last 28**: detraining below 0.8, maintaining, **productive 1.0–1.3**,
  overreaching, overtraining above 1.5 — with the daily strain that keeps you productive this week and 8 weeks of history.

**Weekly plan and sleep goal** (like WHOOP's)

- Four targets for **Monday to Sunday**: nights on your sleep goal, nights **in bed on time** (within 30 minutes of
  your usual bedtime), **active minutes** and **steps a day** — progress day by day, what it takes from here, last
  week's recap, and the targets your last four weeks suggest (one tap to take them).
- **Sleep goal Peak 100 % · Perform 85 % · Get by 70 %**: tonight's bedtime is planned for it.
- **Time in daylight** (Apple Watch, watchOS 10+) on the Sleep screen and in Trends, against 30 minutes a day: morning
  light sets your body clock.

**Trends and reports**

- **Trends** over 30 days, 90 days (with a 7-day average) or a year (weekly): recovery, HRV, resting heart rate, time
  asleep, sleep performance, strain, active minutes, steps, time in daylight and VO₂ max.
- A **recovery calendar**: every day of the month coloured green, yellow or red, with its strain, and the month's
  averages.
- A **weekly and monthly performance assessment**: a 0–100 score (strain matched to recovery, sleep against need,
  consistency) — Peak, Strong, Fair or Off track — what stood out, every number against the period before, and the
  days one by one.

**Notifications**

- **Morning recovery** once last night is in, a **bedtime** reminder before tonight's bedtime, a **Health Monitor**
  alert, the **weekly and monthly report**, and (off by default) the **strain target**. Web Push from your own server,
  no third party; on iPhone add Kardia to the Home Screen first.

**AI coach** (optional)

- One tap and an AI reads your last 30 days and writes a short report: how you're doing, what went well, what to watch
  and **three things to do this week**. **Every screen has its own**: Recovery explains what moved it, Sleep the night
  and tonight, Strain how hard to go, Age which factors to work on, Health Monitor what the signs say, the plan how to
  hit it, Trends the last 90 days, the report why it scored as it did, Stress what raised it, and the Journal which habits
  matter. Bring a **Claude** API key, or run a **local model with Ollama** so nothing
  leaves your network. Only numbers are sent — never your name or account.

**Breathe**

- **Guided breathing** for 1, 3 or 5 minutes — coherent (5½ breaths a minute), box (4-4-4-4) or 4-7-8 — with an orb
  that grows and shrinks with your breath; one tap logs it as meditation in the journal.

**Journal**

- Tap what happened yesterday — alcohol, late caffeine, screens in bed, a late meal, stretching, sauna, meditation,
  cold, magnesium, travel, stress, being sick.
- After a few weeks, **what moves your recovery**: next-morning recovery with and without each habit, from your own
  data ("after days with alcohol, your recovery is 21 points lower").

**Built to self-host**

- One `docker-compose.yml`: **SQL Server 2022 Express**, a one-shot **database deploy** (tables and stored procedures
  from a dacpac, applied again on every update), the **WebApi** and the **Website**.
- **Accounts for the house**: everyone sees only their own data; the first account (protected by a setup key) is the
  admin. Sign-ups can be closed.
- **Sign in with Discord**: link it to your account in Settings (the password keeps working), or sign up with it.
- **Phone and computer**: the same pages and the same floating tab bar on both; adds to the Home Screen like an app. The
  rest of the screens are behind your initials at the top.
- **A living sky**: one painted sky stays behind every screen and changes with it (day on Today, hills on Recovery, night
  on Sleep, sunset on Strain, sea on Energy) while the rings fly to their new place. **Dark** by default, **light** with
  the button at the top, or **automatic** in Settings › Appearance; still when the device asks for less motion.
- **Demo mode**: four months of believable sample data in memory, no SQL Server needed — to try it, or to take
  screenshots.
- **Nothing from the internet at runtime**: the font (Figtree) and the icons ship with the app.

## Screenshots

### Every morning
<img src="docs/images/morning.png" alt="Phone: Today, Recovery, Sleep and Strain">

### Age, journal and settings
<img src="docs/images/body.png" alt="Phone: biological age, the journal, settings and sign-in">

### Insights
<img src="docs/images/insights.png" alt="Phone: Health Monitor, weekly plan, weekly report and the AI coach">

### Stress, calendar and breathing
<img src="docs/images/everyday.png" alt="Phone: energy and stress, the recovery calendar, guided breathing and trends">

### On the computer
<table>
<tr>
<td width="50%"><b>Recovery</b><br><img src="docs/images/desktop-recovery.png" alt="Recovery: the ring, what moved it, HRV over 30 days"></td>
<td width="50%"><b>Sleep</b><br><img src="docs/images/desktop-sleep.png" alt="Sleep: the ring, the stages, tonight's need and bedtime, the last 7 nights"></td>
</tr>
<tr>
<td width="50%"><b>Strain</b><br><img src="docs/images/desktop-strain.png" alt="Strain: the ring with its target, heart-rate zones, the day's heart rate and workouts"></td>
<td width="50%"><b>Biological age</b><br><img src="docs/images/desktop-age.png" alt="Biological age: the number, the scale, what makes it and six months of history"></td>
</tr>
<tr>
<td width="50%"><b>Health Monitor</b><br><img src="docs/images/desktop-health.png" alt="Health Monitor: five overnight signs against your typical range, with 30 days of each"></td>
<td width="50%"><b>Weekly plan</b><br><img src="docs/images/desktop-plan.png" alt="Weekly plan: sleep, bedtime, active minutes and steps for the week, suggested targets and last week"></td>
</tr>
<tr>
<td width="50%"><b>Trends</b><br><img src="docs/images/desktop-trends.png" alt="Trends: 90 days of recovery, HRV, resting heart rate, sleep, strain, steps and VO2 max"></td>
<td width="50%"><b>Weekly report</b><br><img src="docs/images/desktop-report.png" alt="Weekly report: the assessment, what stood out, every number against the week before"></td>
</tr>
<tr>
<td width="50%"><b>Stress &amp; energy</b><br><img src="docs/images/desktop-stress.png" alt="Stress and energy: stress through the day in 10-minute blocks and the energy bank"></td>
<td width="50%"><b>Recovery calendar</b><br><img src="docs/images/desktop-calendar.png" alt="Recovery calendar: every day of the month coloured by recovery"></td>
</tr>
<tr>
<td width="50%"><b>AI coach</b> (an example report on the demo data)<br><img src="docs/images/desktop-coach.png" alt="AI coach: a short report on the last 30 days and three things to do this week"></td>
<td width="50%"><b>Dark theme</b><br><img src="docs/images/desktop-dark.png" alt="Today in the dark theme"></td>
</tr>
<tr>
<td width="50%"><b>Journal</b><br><img src="docs/images/desktop-journal.png" alt="Journal: today's habits and what moves your recovery"></td>
<td width="50%"><b>Settings</b><br><img src="docs/images/desktop-settings.png" alt="Settings: profile, the Apple Watch key and setup, password and accounts"></td>
</tr>
</table>

### Welcome
<img src="docs/images/welcome.png" alt="The landing page on the computer and the phone, and creating an account">

<details>
<summary>Design mocks</summary>

The first HTML mocks of the interface are in [`docs/mocks`](docs/mocks) (in Portuguese, before the app went
English); open them in a browser:

- `kardia-today-desktop.html`: Today on the computer
- `kardia-today-phone.html`, `kardia-recovery-phone.html`, `kardia-sleep-phone.html`, `kardia-strain-phone.html`: the phone
</details>

## Quick start (Docker on the NAS)

```bash
git clone https://github.com/rodrigocoelho2/Kardia.git && cd Kardia
cp .env.example .env          # then set SQL_SA_PASSWORD, KARDIA_API_KEY and KARDIA_SETUP_KEY
docker network create nas-net # once, if it doesn't exist yet
docker compose up -d --build
```

Four containers start: **kardia-sql** (SQL Server 2022 Express), **kardia-db-deploy** (publishes the database
project — creates the `Kardia` database the first time, applies schema changes on later deploys — and exits),
**kardia-webapi** (the scores; no port, only the website reaches it) and **kardia-website** (the app). Open
`http://<nas-ip>:5090`, create the first account with the setup key: it becomes the admin. Then
**Settings › Your device**.

> The stack is called `kardia` whatever the folder is called, so its volumes are always `kardia_sql` and `kardia_keys`.

| Setting (`.env`) | Default | What it does |
| --- | --- | --- |
| `SQL_SA_PASSWORD` | — | SQL Server `sa` password (8+ characters, three of upper, lower, digits, symbols). |
| `KARDIA_API_KEY` | — | Internal key between the website and the WebApi (any long random string). |
| `KARDIA_SETUP_KEY` | — | Asked for only when creating the first account, so nobody else on the network can claim it. |
| `KARDIA_PUBLIC_URL` | the address you opened | Public address (e.g. `https://kardia.example.com`), shown in Settings for Health Auto Export. |
| `KARDIA_ALLOW_REGISTRATION` | `true` | `false` once everyone has an account. |
| `TIME_ZONE` | `Europe/Lisbon` | Days start at midnight here (both containers use it). |
| `KARDIA_PORT` | `5090` | Host port of the website. |
| `SQL_PORT` | `1435` | Host port for SSMS / Azure Data Studio (`<nas-ip>,1435`, user `sa`). |
| `SQL_MEMORY_LIMIT_MB` | `1024` | Keeps SQL Server from taking most of the NAS memory. |
| `SQL_CPUS` · `KARDIA_CPUS` | `2` · `1.5` | CPU cores SQL Server and each Kardia container may use, so a big Apple Watch export never takes the whole NAS. |
| `KARDIA_WEBAPI_MEMORY` · `KARDIA_WEBSITE_MEMORY` | `1g` · `512m` | Memory caps of the WebApi and the website. |
| `KARDIA_PUSH_ENABLED` | `true` | Push notifications (morning recovery, bedtime, Health Monitor, reports). Needs Kardia on HTTPS. |
| `KARDIA_PUSH_SUBJECT` | the GitHub page | A contact the push services see: `mailto:you@example.com` or your https address. |
| `KARDIA_AI_PROVIDER` | — (off) | `anthropic` (Claude), `claude-cli` (my own Claude plan, through the `claude-cli` container) or `openai` (OpenAI, **Ollama**, LM Studio — anything OpenAI-compatible). Empty hides the AI coach. |
| `KARDIA_AI_API_KEY` | — | The provider's API key (not needed for a local Ollama). |
| `KARDIA_AI_MODEL` | `claude-haiku-5-5` · `sonnet` · `gpt-4o-mini` | The model, e.g. `claude-sonnet-5-5` or `llama3.1:8b`. |
| `KARDIA_AI_BASE_URL` | OpenAI | For `openai`: e.g. `http://192.168.1.10:11434/v1` for Ollama on the NAS. |
| `KARDIA_AI_LANGUAGE` | `English` | The language the AI writes in, e.g. `Portuguese (Portugal)`. |
| `KARDIA_DEMO_MODE` | `false` | `true` runs on sample data in memory (sign in as `demo` / `kardia-demo`; every new account gets the data too). |

**Nginx Proxy Manager:** the website joins `nas-net`, so a proxy host can forward to `http://kardia-website:8080`
(with your wildcard certificate). Health Auto Export needs HTTPS from outside the house, so this is the address to give
it; set `KARDIA_PUBLIC_URL` to it.

**Updating:** `git pull && docker compose up -d --build`. The database deploy runs again and only applies what changed.

**Backups:** the data lives in the `kardia_sql` volume; back up the database (`BACKUP DATABASE Kardia TO DISK = …`
from SSMS) or the volume. Heart rate per minute is the biggest table (about 1 440 rows per person per day,
page-compressed).

## Connecting the Apple Watch

The watch writes everything to **Apple Health** on the iPhone; an app there sends it to Kardia. In
**Settings › Your device** you'll find the address (`https://<your-kardia>/api/sync`) and a button to make your
**personal key** (shown once, revocable; only its SHA-256 is kept). Every sync is a `POST` with the key in the
`X-Kardia-Key` header (or `Authorization: Bearer …`).

### Health Auto Export (recommended)

[Health Auto Export – JSON+CSV](https://apps.apple.com/app/health-auto-export-json-csv/id1115567069) syncs in the
background; REST API automations are part of its premium plan.

1. **Automations › New automation › REST API**, the URL is your address.
2. **Headers**: `X-Kardia-Key` = your key.
3. **Export format: JSON**, **Export version: 2**, data **Health metrics** and **Workouts**, **Time grouping: Minutes**
   (so heart rate comes minute by minute).
4. Metrics: heart rate, heart rate variability, resting heart rate, respiratory rate, blood oxygen, sleep analysis,
   sleeping wrist temperature, step count, active and resting energy, **time in daylight**, VO₂ max, weight.
   Workouts bring their heart-rate recovery with them (Export version 2).
5. **Date range: Since last sync**, every 15–60 minutes. Run a **Manual export** of the last 30 days once to fill
   your baselines.

### The Kardia Shortcut (free)

A Shortcut can send daily values as a flat JSON dictionary — `hrv`, `restingHeartRate`, `respiratoryRate`, `steps`,
`activeEnergy`, `date` (`yyyy-MM-dd`) — with **Get Contents of URL** (POST, JSON, the same header). Shortcuts is loose
with types, so `"68 ms"` and `"14,8"` are fine. Run it from an automation after waking up and in the evening. For sleep
stages and minute heart rate (strain), use Health Auto Export.

What a sync does: values are converted to the app's time zone and metric units, a night is built from the sleep
segments (naps are skipped) and **joined** with what was already saved for it, so a partial "since last sync" export
never shortens a night. **HRV, respiratory rate and blood oxygen** are kept as timed readings and the day's value is the
average of those taken **during that night** (like WHOOP), so readings from later in the day never move the morning's
recovery. **Steps, energy, exercise minutes and daylight** sent with times are kept per reading too and the day's total
is their sum, so overlapping exports never count twice (and timed steps tell the stress monitor when you were walking).
Other values sent again replace the old ones (totals keep the larger one), and the heart load of each touched day and
the heart-rate recovery of its workouts are worked out again. The answer says what it brought:
`1 day · 1 440 heart-rate minutes · 1 night · 1 workout · 9 daily values`.

### Helio Strap (iPhone)

Let **Zepp** write to Apple Health, then follow the Health Auto Export steps above. Android isn't supported yet.

## Connecting a Garmin

No app and no iPhone needed: Kardia reads Garmin's official, read-only
[Personal API](https://connect.garmin.com/app/settings/personalApiToken).

1. In Garmin Connect (in a browser), open **Personal API Key** and create one, for a year if you can.
2. In Kardia, **Settings › Your device › Garmin**, paste it and say how long it lasts.

Kardia asks Garmin about the key before saving it, reads the last days, then brings in **90 days of history** and looks for
new data **every 30 minutes** (one small request when the watch hasn't synced). It gets heart rate (a reading every two
minutes, and every second or so in workouts, from the watch's own file), nights, HRV, breathing, blood oxygen, steps, energy,
VO₂ max and workouts. Good to know:

- **The key** is encrypted (AES-256-GCM) with a key made from `KARDIA_API_KEY` and a random value in the database, so a copy
  of the database can't open it. If you change `KARDIA_API_KEY`, paste the Garmin keys again. Whoever runs the server could
  read them: Garmin's terms say a key is for its owner's use only, and the screen says so before you paste it.
- **A week before it ends** Kardia says so on Today and in a notification. Without a key the days already in stay.
- **Sleep** comes as time in each stage, without the hour by hour chart. Wrist temperature and daylight stay empty.
- **HRV** is RMSSD on a Garmin and SDNN on an Apple Watch. The two aren't comparable, so your normal starts again if you
  change watches, and a Garmin's HRV is left out of the biological age.
- Use **one watch per account**: with two sending data, workouts count twice.

## Sign in with Discord

Optional:

1. At [discord.com/developers/applications](https://discord.com/developers/applications) make an application (one is
   enough for all your apps). In **OAuth2**, copy the **Client ID**, **Reset Secret** and copy the **Client Secret**,
   and under **Redirects** add `https://<where you open Kardia>/signin-discord` (one per address).
2. Put them in `.env` as `DISCORD_CLIENT_ID` and `DISCORD_CLIENT_SECRET`, and update Kardia.
3. Already have an account? Sign in with your password, open **Settings → Discord → Link Discord**. From then on
   **Sign in with Discord** opens that same account, with everything in it.
4. Someone new presses **Sign in with Discord** (or **Sign up with Discord**), picks a user name, and has an account
   with no password. They can add one in Settings; until then Discord can't be unlinked, so nobody gets locked out.

Kardia only asks Discord who you are (the `identify` scope). New accounts through Discord follow `KARDIA_ALLOW_REGISTRATION`:
with it off, a Discord account that isn't linked can't sign in and doesn't create one.

## Notifications and the AI coach

**Notifications** are Web Push from your own server (the keys are made on first use and kept in the database). They
need Kardia on **HTTPS** — your Cloudflare / Nginx Proxy Manager address, not the IP:

- **iPhone / iPad** (iOS 16.4+): open Kardia in Safari, **Share › Add to Home Screen**, open it from the new icon, then
  **Settings › Notifications › Turn on for this device** and allow.
- **Android, Windows, Mac**: Settings › Notifications › Turn on for this device.

Choose what you get in the same card: morning recovery (once last night is in), bedtime (0–90 minutes before),
Health Monitor (two or more signs outside), the weekly report (Sunday 19:00) and the monthly one (the 1st, 10:00),
and the strain target. The server checks every five minutes and sends each one once.

The **AI coach** is off until you add a provider to `.env` and run `docker compose up -d` again:

```env
# Claude
KARDIA_AI_PROVIDER=anthropic
KARDIA_AI_API_KEY=sk-ant-...
KARDIA_AI_LANGUAGE=Portuguese (Portugal)

# …or a local model with Ollama (on the NAS or another machine)
KARDIA_AI_PROVIDER=openai
KARDIA_AI_BASE_URL=http://192.168.1.10:11434/v1
KARDIA_AI_MODEL=llama3.1:8b
```

Then an **AI coach** card appears on every screen (and **Analyse with AI** on Today), each with a report about that
screen and that day. What's sent: the day's scores, the last 30 days as one line
each (recovery, strain, hours asleep, bedtime, HRV, resting heart rate, steps, active minutes, daylight), the day's
stress and energy bank, workouts' heart-rate recovery, the Health Monitor, the
cardio load, the weekly plan and the weekly assessment — no name, no account, no minute-by-minute heart rate. The
report is kept until the WebApi restarts.

## How the scores work

Everything compares you with **yourself**: a baseline is the mean and spread of your last 30 days (at least 4 days;
until then, typical values for adults).

| Score | How |
| --- | --- |
| **Recovery** | z-scores against your baseline — HRV on a log scale (45%: three quarters last night, one quarter the average of the last seven), heart rate asleep (25%, lower is better; final when you wake up, unlike Apple's resting heart rate, which is only used without it), the sleep score (20%), respiratory rate (5%, only a clear change counts), wrist temperature (5%) — weighted and put through a logistic curve: `100 / (1 + e^(−1.3·(signal + 0.35)))`, 1–99. |
| **Strain** | Banister TRIMP over the day's heart rate per minute (heart-rate reserve from your resting HR, averaged over the two weeks before, to your maximum — yours, or 208 − 0.7 × age), counted from 20% of the reserve, then `21 × (1 − e^(−TRIMP/118))`. Zones 1–5 start at 50/60/70/80/90% of the same reserve (Karvonen). When your maximum changes, the whole history is worked out again. |
| **Active minutes** | a minute in zone 1 counts once, from zone 2 up twice (like the WHO's 150 moderate or 75 vigorous minutes a week). |
| **Strain target** | centred on `5.5 + 0.115 × recovery` (4–19), ± 1. |
| **Sleep need** | base (7 h 30 or yours) + 4 min per strain point above 8 (max 40) + 55% of what the night before missed of its whole need, its own catching up included, so a short night weighs most on the next one and fades (under 10 min counts as nothing, max 90). |
| **Sleep** | score = asleep / need × (0.7 + 0.3 × quality), quality = 40% consistency + 30% efficiency + 30% calm heart (the share of the night less than a tenth of your reserve above your usual heart rate asleep). The weights are Kardia's own. A night is its longest stretch of sleep: naps and sleep hours later never stretch it; efficiency = asleep / in bed; consistency = 100 − 0.85 × the spread (in minutes) of your bed and wake times. Bedtime = your usual wake-up − need − 15 min to fall asleep. |
| **Biological age** | each factor adds or takes off years against the typical value for your age and sex (e.g. VO₂ max: 0.45 years per ml/kg/min, up to ±5), the total is damped (× 0.85) and capped at ±12 years. Pace compares now with 90 days ago. |
| **Health Monitor** | each sign against your last 30 days: mean ± 1.5 standard deviations is your typical range (blood oxygen only counts when low); beyond 2.5 is far outside. Only the side that can be a warning is flagged (HRV and oxygen down, the others up). When what you marked the day before, or a strain well past its target, accounts for every sign that's off, Kardia says so and doesn't send a notification unless two of them are far outside. Needs 7 nights of your own values. |
| **Stress** | 10-minute blocks from waking up: share of the heart-rate reserve above resting, `(HR − rest) / (max − rest)`, mapped from 6% (0, calm) to 34% (3, high). Blocks overlapping a workout, with 150+ steps or above 40% of the reserve are movement and skipped, and so is the block after. |
| **Energy bank** | starts at recovery (50 without one); every awake minute spends 0.03 (0.015 when calm), stress 0.015 × level more, moving 0.03 + 0.35 × the share of the reserve. |
| **Heart-rate recovery** | the higher of the last two minutes of the workout minus the heart rate exactly 60 and 120 seconds after the end, read between the minutes around it (workouts ending above 110 bpm). |
| **Cardio load** | mean daily TRIMP of the last 7 days ÷ that of the last 28 (needs 21 days with heart rate; days without the Watch are left out, and today only counts once it raises the ratio). Productive strain = the strain of 1.0–1.3 × your 28-day daily load. |
| **Weekly plan** | Monday to Sunday. Sleep: asleep ≥ goal % × the night's need. On time: in bed within 30 min of the median bedtime of the 14 nights before. Suggested targets: your last four weeks, one step up. |
| **Tomorrow's recovery** | a ridge regression on your last 90 mornings (at least 7): today's strain, today's recovery and the share of the need you sleep, pulled towards typical effects until your own data outweighs them. The spread is how far real mornings landed from it. |
| **Workout cost** | mean recovery the morning after each kind of workout (at least 5 days) against mornings after days without one; faded when it could be chance (Welch, 5%). Back to normal = the first morning within 3 points, only from workouts followed by rest days. |
| **Body clock** | the method of the Munich ChronoType Questionnaire over 60 nights: the middle of your weekend sleep, less half the extra weekend sleep. Before 03:15 early bird, after 05:15 night owl. The shift is the distance between the middle of working-day and weekend sleep. |
| **Assessment** | 40 % strain on target (within the day's target ± 1, finished days), 40 % sleep performance, 20 % sleep consistency. 85+ Peak, 70+ Strong, 55+ Fair. |
| **Journal** | mean next-morning recovery after days with a habit vs without, once there are at least 5 of each in the last 90 days. The coach only speaks of it when the difference passes Welch's t-test at 1%; the rest says it could be chance. |

The formulas live in `Kardia.WebApi/Features/Days/Services/Scoring` and `Features/Ages/Services/BiologicalAge.cs`,
each with its unit tests.

## Development

### Solution layout

```
Kardia.slnx
├── Kardia.Database/           SQL Server project (SDK-style .sqlproj → dacpac)
│   ├── Tables/                User, UserProfile, UserSetting, SyncKey, GarminConnection, DailyMetric, HeartRateMinute, SleepNight, Workout,
│   │                          DayLoad, MetricSample, JournalEntry, PushSubscription, PushSent, AppSecret
│   ├── StoredProcedures/      Users, Profiles, Settings, Syncs, Garmin, Health, Journals, Push — the only way the WebApi touches data
│   └── Scripts/               post-deployment script and deploy.sh (used by the db-deploy container)
├── Kardia.Library/            enums, ServiceApiResponse, validation types, header names (no ASP.NET)
├── Kardia.WebApi/             ASP.NET Core API (x-api-key): the scores and the data
│   ├── Extensions/            API-key authentication, data (Dapper over stored procedures, memory store), time, messages
│   └── Features/              Users, Profiles, Settings, Syncs, Garmin, Days, Ages, Journals, Plans, Reports, Push, AiCoach, Demo, Health
│       └── <Feature>/         Controllers, Models (Entities, DTOs), Repositories (SQL + memory), Services, Http samples
├── Kardia.Sdk/                typed client of the WebApi and copies of its DTOs (the Website never references the WebApi)
├── Kardia.Website/            ASP.NET Core MVC: the landing page, sign-in, the app, and /api/sync for the iPhone
│   ├── Controllers/           thin: fill the shell, call the model, return the view
│   ├── Model/                 page models that call the Sdk
│   ├── Helpers/               SVG charts (rings, hypnogram, heart rate, trends), icons, formatting, the clock
│   ├── Views/                 Razor views, one folder per screen
│   └── wwwroot/               css/app.css (the app) and css/public.css (landing, sign-in), js, fonts, icons
├── Kardia.UnitTest/           xUnit: scores, the Apple Health parser, the services on the demo data, the Sdk contract
└── docs/                      README images and the HTML mocks
```

WebApi controllers only map HTTP to services; services hold the rules and answer with `ServiceApiResponse<T>`;
repositories only call stored procedures. The Website's controllers stay thin and its models call the WebApi through
`Kardia.Sdk`. All user-facing text is English.

### Running it on the PC

- Visual Studio (or `dotnet`) with the .NET 10 SDK. Start **Kardia.WebApi** (`http://localhost:5091`, Swagger at
  `/swagger`) and **Kardia.Website** (`http://localhost:5090`) together (multiple startup projects).
- No SQL Server? Copy `Kardia.WebApi/appsettings.Development.json.example` to `appsettings.Development.json` with
  `"DemoMode": true` and sign in as `demo` / `kardia-demo`.
- With SQL Server: `docker compose up -d sqlserver db-deploy`, then the connection string in
  `appsettings.Development.json` (`Server=localhost,1435;Database=Kardia;…`).
- Both projects need the same API key (`Kardia:ApiKey` in the WebApi, `KardiaApi:ApiKey` in the Website):
  `Kardia.Website/appsettings.Development.json.example` has the matching one (user secrets work too).
- `Kardia.WebApi/Features/*/Http/*.http` have a request for every endpoint, including sample Health Auto Export and
  Shortcut payloads.

### Tests

```bash
dotnet test Kardia.UnitTest
```

GitHub Actions (`.github/workflows/ci.yml`) builds everything, publishes the dacpac to SQL Server twice (the second
publish must change nothing) and runs the tests; then it starts the Compose stack, smoke-tests it, creates the first
account with the setup key, makes an Apple Watch key, posts a Health Auto Export payload through `/api/sync` into SQL
Server and screenshots every page (also on the demo data). Logs and screenshots are pushed to the `ci-output-build`
and `ci-output-compose` branches.

### API (Kardia.WebApi)

JSON, every call with the `x-api-key` header. `userId` is the account's id (32 hex characters).

| | |
| --- | --- |
| `GET user/status`, `GET user/list`, `GET user?identifier=`, `POST user`, `POST user/signin`, `POST user/password`, `DELETE user?identifier=` | accounts |
| `GET profile?userId=`, `POST profile` | birth date, sex, height, weight, maximum heart rate, sleep need |
| `GET day?userId=&date=`, `GET day/range?userId=&from=&to=` | a day (recovery, sleep, strain, heart rate, coach), or a summary per day |
| `GET age?userId=` | biological age, factors, pace and history |
| `GET journal?userId=&date=`, `POST journal` | habits of a day and what they do to recovery |
| `GET`/`POST`/`DELETE sync/key?userId=`, `POST sync/ingest` | the Apple Watch key; what the Website forwards from `/api/sync` (with `X-Kardia-Key`) |
| `GET`/`POST`/`DELETE garmin?userId=`, `POST garmin/sync?userId=` | the Garmin connection (connect or change the key, disconnect, read now) |
| `GET day/health?userId=&days=30\|180` | the Health Monitor over 30 days or 6 months |
| `GET`/`POST setting` | goals (sleep goal, weekly targets) and notification choices |
| `GET plan?userId=` | this week's plan |
| `GET report?userId=&period=Week\|Month&date=` | weekly or monthly assessment |
| `GET push?userId=`, `POST push/subscribe`, `POST push/unsubscribe`, `POST push/test?userId=` | notification devices |
| `GET aicoach?userId=&topic=&date=`, `POST aicoach/analyse?userId=&topic=&date=` | the AI coach for a screen (Overview, Recovery, Sleep, Strain, Age, Health, Plan, Trends, Report, Journal); runs in the background, poll GET |
| `GET health` | status (no key needed) |

## Licences

Font: Figtree, SIL Open Font License (`Kardia.Website/wwwroot/fonts`).
The catching up on sleep, the workout cost, the recovery forecast and the health alert's everyday reasons build on
[NOOP](https://github.com/ryanbr/noop) (PolyForm Noncommercial 1.0.0; Required Notice: Copyright 2026 NoopApp), so this
part of Kardia is for non-commercial use only.

Not affiliated with Apple, Garmin, WHOOP or Bevel; Apple Watch and Apple Health are trademarks of Apple Inc.
