# TitanFit Gym System: Plan

The single source of truth for this project. Any session that continues the work starts here.

## Status

| Step | What | Status |
|---|---|---|
| 1 | Design mockups | ✅ Done (`design/`, logo and name added) |
| 2 | Core: skeleton, CI, database, API, login, subscription logic, installers | ✅ Done (2.1–2.5) |
| B0 | App foundation: API abstraction + sample data, station.json, login and roles, page shell, shared controls, smoke screenshots per page | ✅ Done (see "App foundation") |
| 3 | Reception app | ✅ Done (see "Reception app"); the ID barcode parser is a placeholder until a real scan arrives (open item 1) |
| 4 | Cafeteria app | ✅ Done (see "Cafeteria app"); receipt printer and scanner still to test on site |
| 5 | Admin app + deployment | ✅ Done: Admin app, daily backups, final installers, release **v0.1.0** (see "Admin app", "Backups", "Installers"). Only the on-site hardware test is left |
| 6 | Money in US dollars + daily exchange rate (owner, 2026-11-28) | ✅ Done (see "Money and the exchange rate"): all amounts in USD, the manager's daily rate with history, payments in USD or SYP, SYP shown next to every price; migration `UsdAndExchangeRates`. Release v0.2.0 is cut by the coordinator |
| C1 | Input currency: Syrian pounds or US dollars, "Keep same rate", the 11:00 rate reminder (owner, 2026-12-01) | ✅ Done on branch `currency-mode` (see "Money and the exchange rate"): the rate moved into Admin > Settings (Currency & rate), prices in pounds or dollars with automatic conversion, reports over a switch in today's currency, `Gym.Admin.exe --rate-reminder` started at logon by the Server setup; migration `InputCurrency` |
| R1 | Responsive UI (owner, 2026-11-28: UI too small, buttons cut off at the bottom) | ✅ Done: windows open maximized, per-monitor DPI, UI drawn larger on big screens, every page fits 1366×768 at 125 %, Save / Pay / Check-in always visible; CI checks every page at 4 screen sizes (see "Screen sizes") |
| L1 | Local-first stations: Reception and Cafeteria work on their own encrypted database, also offline, and sync with the server (owner, 2026-12-01) | ✅ Done on branch `local-first` (see "Local-first storage and sync"): SQLCipher station databases built from the same EF model, change feed + idempotent outbox push, the owner's conflict rules with admin alerts and the member change log, offline login, offline receipts, the shift close rule; migration `LocalFirstSync` |
| RC1 | Repeat check-ins the same day (owner, 2026-12-02) | ✅ Done on branch `repeat-checkin` (see "Business rules", check-in): a member let in again the same day is always let in, recorded and marked repeat (orange card with today's earlier times, an orange "Repeat" mark in every check-in list); a second scan within 2 minutes is the same entry; "check-ins today" counts people; the same rule offline on the stations and on the server as of each scan's time; no migration (the marks are computed from the rows) |
| T1 | Light theme next to Deep Teal (owner, 2026-12-01) | ✅ Done: a theme switch (moon / sun) next to EN / عربي in the header and on the login screen, live (no restart), saved per PC as `theme` in station.json, Deep Teal by default; Light after the owner's mockups (sidebar and camera stay dark teal), contrast checked by unit tests; CI renders every page in both themes (see "Themes") |

**Next action:** the on-site test at the gym (follow "First install at the gym"; hardware in open items 2, 4, 13 and 14), and the owner's inputs: an ID card scan sample (open item 1), the receipt printer model (2), the fingerprint reader model (10), the backup drive (8), plan names and member deactivation (15). The owner said on 2026-11-26 to execute all steps without stopping; report at milestones.

## Requirements (from the gym)

- **Admin:** one PC. It stays on all day, but the admin account in the program stays logged out.
- **Reception (2 PCs):**
  - Take member photos with a camera.
  - Scan the Syrian ID card barcode to fill in the ID data.
  - Member info = ID data + phone number.
  - Subscription length in months, and a check for whether it has ended.
  - Check-in: the member shows a QR on their phone; the camera reads it.
- **Cafeteria (2 PCs):** stock management and selling items (cashier).
- **Language:** Arabic and English, switchable (Arabic is right-to-left).
- **Touchscreens:** maybe later (not bought yet). Design for touch and mouse.
- **UI:** a polished theme tied to the gym's identity (TITANFIT).

## Architecture

```
Admin PC (server, on all day)
 ├─ PostgreSQL
 ├─ Gym.Api  ← ASP.NET Core + SignalR, runs as a Windows service
 │             (keeps working while nobody is logged in to the admin app)
 └─ Admin app
        ▲  LAN only, HTTP + SignalR on port 5080 (HTTPS later, open item 12), no internet needed
        │
 ├─ Reception PC 1, Reception PC 2  → Reception app (webcam + ID scanner)
 └─ Cafeteria PC 1, Cafeteria PC 2  → Cafeteria app (barcode scanner + receipt printer)
```

- All apps talk only to the API, never directly to the server's database:
  - The business rules (subscription status, stock) live in one place.
  - The database password is not stored on every PC.
  - Changes show up live on every PC (SignalR), e.g. both cashiers see the same stock.
- **Local-first stations (owner, 2026-12-01):** each Reception and Cafeteria PC keeps a permanent, encrypted local copy of the data its app uses (SQLite + SQLCipher, the same tables and columns as the server's). Every read comes from that copy; every change is saved there and queued, and sent to the server at once, or when the connection comes back. The server's PostgreSQL stays the main database and the final authority: it applies each change once, with its rules, and every PC gets the result. The Admin app stays online-only (it runs on the server PC). See "Local-first storage and sync".

```
Reception PC / Cafeteria PC                                  Admin PC (server)
 ├─ app: pages ──► LocalFirstGymApi ──► local SQLCipher DB    ├─ Gym.Api ──► PostgreSQL (main, authority)
 │                       │   (reads; changes + outbox)        │     ▲  POST /api/sync/push  (outbox, once per op id)
 │                       └── SyncEngine ──────────────────────┼─────┘  GET  /api/sync/changes (change feed, paged)
 │                             ▲ live events / reconnect / 1 min   SignalR: SyncChanged after every write
```

## Stack

| Part | Technology |
|---|---|
| Language | C# on .NET 10 (LTS) |
| Database | PostgreSQL + EF Core (Npgsql) on the server; on the Reception and Cafeteria PCs the same EF model on SQLite, encrypted with SQLCipher (`SQLitePCLRaw.bundle_e_sqlcipher` 2.1.11), key protected with Windows DPAPI |
| Server | ASP.NET Core Web API + SignalR, hosted as a Windows service |
| Desktop apps | WPF + CommunityToolkit.Mvvm + WPF-UI, plus our own theme library |
| Camera | OpenCvSharp4 |
| QR | ZXing.Net (read), QRCoder (create) |
| ID card | USB 2D barcode scanner in keyboard (HID) mode; reads PDF417, QR, 1D |
| Charts | LiveCharts2 (admin dashboard) |
| Tests | xUnit |
| Build | GitHub Actions (Windows runner) + Inno Setup installers |

## Repository layout

```
src/
  Gym.Domain          entities + rules (subscription status, stock), pure C#
  Gym.Contracts       request/response types, roles, SignalR events (shared by API and client)
  Gym.Infrastructure  EF Core, PostgreSQL, migrations, data services
  Gym.Api             REST + SignalR + role-based auth
  Gym.Client          shared typed API client + SignalR connection for the apps; the local-first interfaces
  Gym.Station         local-first stations: the encrypted station database, outbox, sync engine, LocalFirstGymApi
  Gym.UI              shared app foundation: theme, styles, controls, fonts, logo, station settings,
                      login, page shell, localization, smoke screenshots
  Gym.Admin           WPF app (admin PC)
  Gym.Reception       WPF app (2 reception PCs)
  Gym.Cafeteria       WPF app (2 cafeteria PCs)
tests/
  Gym.Tests              xUnit: domain rules, API without a database (Windows job)
  Gym.IntegrationTests   xUnit: PostgreSQL + API tests, real station databases and the sync (Linux job, postgres service)
installer/            Inno Setup scripts (server.iss, station.iss), setup PowerShell scripts, CI build + install smoke test
design/               UI mockups (step 1)
docs/PLAN.md          this file
.github/workflows/    CI build; ef-migration (generates EF migrations on a runner)
```

## Business rules

- **Subscription:**
  - `EndDate = StartDate.AddMonths(months)`, by calendar months. A missing day clamps to the month's last day (31 Jan + 1 month = 28/29 Feb).
  - One domain function, `GetStatus(today)`, returns:
    - `Expired` when `today > EndDate` (overdue days = `today - EndDate`).
    - `ExpiringSoon` when 0 to 3 days are left (`EndDate - today`). The threshold of 3 is a setting.
    - `Active` otherwise.
  - The end date itself is still valid ("expires today").
  - Check-in, search and the admin lists all use `GetStatus`.
  - Unit tests must cover month-end and leap-year cases.
  - **Renewal (decided, open item 5):** while the current period is still valid (up to and including its end date), the new period starts the day after the old end date, so no paid day is lost or counted twice. After expiry (or for a first subscription) it starts today. The same rule chains private training services. Two stations renewing the same member at once still chain (the member row is locked).
    - Example: 1 month bought on 26 Nov → valid up to and including 26 Dec. Renewed on 20 Dec for 1 month → 27 Dec to 27 Jan. Renewed only on 5 Jan (expired) → 5 Jan to 5 Feb.
  - A member's status is the status of his latest membership end date. A member who never paid has no status (check-in result "no subscription").
- **Plans:** 1 / 3 / 6 / 12 months, prices editable by the admin. Sample prices: $20 / $55 / $100 / $180. The price paid is copied into the subscription; later price changes do not touch it.
- **Private trainer:** a member of type `PrivateTrainer`. He pays the normal membership, and for training clients the "private training service": price = months × one fixed monthly fee from the settings (default $25, sample; admin edits it). The fee is read at the time of payment and stored with it (decided). Only a private trainer can be linked as a client's trainer; each client keeps his own membership. A private trainer with linked clients cannot be changed to regular until they are unlinked.
- **Staff:** type Admin, Reception, Cashier or Club trainer. The login is optional per staff member (username + password + role Admin/Reception/Cashier); club trainers usually have none. Club trainers get one rating per month (1 to 5 stars + note); setting a month again replaces it; all months are kept.
- **Money (decided 2026-11-28 and 2026-12-01, see "Money and the exchange rate"):** prices are in the gym's **input currency**, chosen in Admin > Settings: **US dollars** (default; the manager enters the day's rate, screens and receipts show the SYP equivalent, a customer pays in USD or SYP, cash) or **Syrian pounds** (no rate, no dollars anywhere, everything paid in pounds). A switch converts every price; what was recorded stays as it was.
- **Member QR:**
  - Holds a random member code, never the national ID.
  - Reissuing a QR makes the old one invalid.
  - Shown on the reception screen with Copy image / Save image, so staff can send it by WhatsApp. No WhatsApp API, no internet.
- **Member number:** short sequential display number (e.g. #00412), separate from the database ID.
- **Check-in:** every scan is logged (member, time, station, result), with two rules (owner, 2026-12-02, open item 19):
  - **Repeat entry (a warning only, never a block):** an admitted check-in of a member who was already let in earlier the same local day is recorded and marked **repeat**. The member is let in as usual; the card turns orange (the warning colour) with today's earlier times ("Came in earlier today at 9:15, 2 h 10 min ago"; several: "at 9:15 · 12:40, last time 1 h 5 min ago"), so reception can tell a phone call outside from a second visit in the evening and deal with it later. Every list of check-ins shows the orange **Repeat** mark (Reception recent check-ins and member visits, Admin member history); the attendance report counts the repeat entries.
  - **Same entry:** a second admitted scan of the same member within **2 minutes** of an admitted entry (before or after it: an offline PC's scan may arrive late) is that entry (the camera read the QR twice): nothing new is recorded, no orange warning, the card shows that entry again (`sameEntry`). The 2 minutes count from the recorded entry, not from the double scans.
  - **"Entered"** means an admitted entry (Active or Expiring soon). A refused scan (expired, never paid, unknown code) is still logged but is never an earlier entry, never the same entry and never a repeat.
  - **Counting:** "check-ins today" counts **people** (different members let in that day), on the Reception page ("Members today: N") and the Admin dashboard; per hour a member counts once; the lists still show every entry.
  - **One rule everywhere:** `CheckInRules.EarlierSameDay` (Gym.Domain) gives each admitted entry the member's earlier admitted entries of its local day, by time then id; `CheckInRules.IsSameEntry` the 2-minute rule. The marks are **computed from the recorded rows, never stored** (no column, no migration): a station and the server hold the same rows after a sync, so they show the same marks, also when an offline PC's morning entry reaches the server after the evening one (then the evening one becomes the repeat). The check-in itself (`CheckInService`, the same on the server and, offline, on the Reception PCs) is applied as of the scan's own time: the earlier entries are those before that time, and the same-entry window looks both ways.
- **Stock:**
  - Every change is a stock movement row (sale, stock-in, adjustment). Current stock = sum of movements.
  - A sale saves its lines and stock movements in one transaction, so 2 tills can sell at the same time.
  - Low stock = stock below the item's minimum.
  - **Decided (step 2.2, the owner can change it):** stock never goes below zero. A sale line above the current stock is refused with the error `insufficient_stock` (listing each short item), and so is an adjustment that would leave a negative stock.
  - **Except offline (owner, 2026-12-01):** sales (and stock corrections) made on a cafeteria PC while it could not reach the server go through when they arrive, even below zero, and the admin gets an alert (see "Local-first storage and sync").
  - The product rows are locked during a sale, so 2 tills selling the last items at the same moment cannot oversell (tested).
  - A sale belongs to the cashier's open shift; selling without an open shift opens one.
- **Roles:** Admin, Reception, Cashier. Staff log in with a username and password. Admin can do everything; see "API overview".

## Features

**Reception**
- **New member:**
  1. Scan the ID, which fills in the fields.
  2. Add the phone number (+963).
  3. Take a photo with the webcam.
  4. Choose the number of months: the end date is calculated and the payment is saved.
  5. Save: the member's QR is created.
- **ID fields (guessed, must be checked against a real scan):** First name, Father's name, Surname, Mother's name, Birth date, Birth place, National number (الاسم، اسم الأب، النسبة، اسم الأم، تاريخ الولادة، مكان الولادة، الرقم الوطني).
- **Renew and search:** find a member by name, phone, national number or QR.
- **Check-in:** the camera reads the QR. A big result card shows the photo, name and status, with a sound:
  - Green: Active, N days left.
  - Amber: expires in N days.
  - Red: expired N days ago, with a Renew button.
  - Orange: let in again the same day (repeat entry), with today's earlier times; still let in.
- Manual entry of the member number as a fallback.

**Cafeteria**
- **Cashier:**
  - Product grid made for touch, with categories (Drinks, Shakes, Snacks, Supplements).
  - Barcode search, cart with +/-, Charge, then a thermal receipt.
- **Stock:** items, stock-in, adjustments, low-stock warnings.
- **Shift close:** sales summary per cashier and shift.

**Admin**
- **Dashboard:** today's check-ins (by hour), active / expiring / expired members, revenue, low stock, members expiring soon.
- **Management:** members, plans and prices, cafeteria items, staff users and roles, settings.
- **Reports:** subscriptions, attendance, sales.
- **Backups:** daily automatic database backup (to an external drive).

## Money and the exchange rate (step 6, input currency C1)

Owner decisions of 2026-11-28 (USD and the daily rate) and 2026-12-01 (input currency, rate in Settings, Keep same rate, 11:00 reminder), all confirmed. The system was not installed yet in 2026-11, so the old amounts were simply reinterpreted as dollars; the migration `InputCurrency` keeps every existing amount in US dollars.

- **Input currency** (`settings.input_currency`, `GymSettings.InputCurrency`; Admin > Settings > Currency & rate; default and existing data: US dollars):
  - **US dollars:** prices in USD with cents; the SYP equivalent at the day's rate next to them; payments in USD or SYP (below).
  - **Syrian pounds:** plan prices, the private training fee and cafeteria prices are entered, shown and paid in whole pounds. No exchange rate is needed or shown, no USD anywhere, the "Pay in" pickers and the header rate chip are hidden; receipts, reports, the dashboard and the shift close are in SYP. Every payment is taken in pounds (`currency = Syp`, `paid_amount = price`, no rate), whatever a station sends.
- **Storage:** amounts `numeric(14,2)` (`decimal`). Every price and every recorded amount carries its currency: `plans.price_currency`, `products.price_currency`, the fee in `settings.input_currency`, `subscriptions.price_currency` (of `price_paid`), `sales.price_currency` (of `total` and the lines), `shifts.cash_currency` (of the opening / counted cash and the shift summary). A payment also keeps `currency` (paid in), `paid_amount` (in that currency) and `exchange_rate` (the day's rate of a dollar price; none for a price in pounds). A sale refuses products in two currencies (`prices_changed`, only possible at the moment of a switch).
- **Switching** (`PUT /api/settings/currency`, `CurrencyService`, Admin role, one transaction with the settings row locked): to **SYP** at the newest rate (none at all: `exchange_rate_required`, then the rate typed in the same dialog is saved as today's rate); to **USD** a rate is required in the same save (`exchange_rate_required`) and saved as today's rate. Conversion (`CurrencyRules.ConvertPrice`): USD→SYP = × rate, rounded to the rounding step; SYP→USD = ÷ rate, rounded to cents. Converted: all plans (also inactive), the private training fee, all products, and the opening cash of **open** shifts (`Shift.ConvertCash`). Not touched: payments, sales, closed shifts. Each switch is a row in `currency_changes` (from, to, rate, who, when, how many plans and items). The same currency again: `currency_unchanged`. `PUT /api/settings` never changes the currency and answers 409 `currency_changed` when the request was made for the other one (a fee typed in dollars is never saved as pounds). The Settings page shows the conversion preview (every plan, the fee, three items: now → after, the same rounding as the server, `Logic/CurrencySwitch.cs`) and asks to confirm.
- **Totals over a switch** (`Gym.Domain.MoneyConverter`, used by the reports, the dashboard, the shift summary and the sample API): totals are in today's input currency (`SubscriptionReportDto.Currency`, `SalesReportDto.Currency`, `DashboardDto.Currency`; a shift summary is in the shift's `cash_currency`). A row in the same currency counts as recorded. A dollar payment taken in pounds counts in pounds at the pounds really taken. Any other row is converted at its own stored rate (the day's rate of a dollar payment), else at the rate of the currency change that ended its period (a pound payment, or a dollar payment from before any rate), else at the newest rate; pounds whole, dollars with cents. Example: $20 on the morning of the switch at 11,500 + 230,000 SYP after it = 460,000 SYP; after switching back at 12,000 the same day reads $20 + $19.17. `CurrencyTotals` gives what was taken per currency (`Usd`, `Syp`) and its value in the report currency (`UsdValue`, `SypValue`). Each past payment, receipt and sale is shown in its own recorded currency.
- **Daily rate (US dollars only):** the manager types today's rate (Syrian pounds for $1, above 0) in **Admin > Settings > Currency & rate** (the separate Exchange rate page is gone), or presses **Keep same rate**: today's entry with the value of the rate in use, entered by that admin, `kept = true` (`POST /api/exchange-rates/keep`; no rate yet: `no_exchange_rate`). After it today's rate counts as entered. Every entry is kept (`exchange_rates`: date = the server's local day, rate, entered by, entered at, kept); the history under it (newest first, who and when, "Kept (same rate)") covers 90 days. The rate in use is always the newest entry (`CurrencyRules.GetState`): entered or kept today → normal; from an earlier day → still used, the header chip turns amber, and the **Admin app only** shows an amber banner pointing to Settings; none at all → amounts in SYP are hidden, only USD can be taken (Admin banner "No exchange rate yet"). The Reception and Cafeteria apps show no banner, only the chip (owner, 2026-12-01). Warnings only: nothing is blocked.
- **Daily reminder at 11:00** (`Gym.Admin.exe --rate-reminder`, `src/Gym.Admin/Reminder`): the server is a Windows service without a screen, so a per-user helper of the Admin app runs in each logged-on session (no main window; one per session; started at every logon from `HKLM\Software\Microsoft\Windows\CurrentVersion\Run`, value `TitanFitRateReminder`, written by the Server setup when the Admin app is chosen). It asks the server every 5 minutes (`GET /api/exchange-rates/reminder`: the rate status **without a login, from the server PC itself only**, 403 `local_only` from another PC) and follows `RateReminderSchedule`: US dollars only; nothing when today's rate was entered or kept; at 11:00 PC time (or at the first start after 11:00 when the PC was off or logged out) a small window at the bottom right, on top of everything, with the Windows notification sound and without taking the focus: the rate in use and the day it was entered, **Update rate** and **Keep same rate**. Both ask for the admin username and password inline (the login is reused while the window stays open; another role: "Only an admin can change the exchange rate"); Update takes the new rate in the same window. Closed or ignored, it comes back every hour until someone updates or keeps the rate (on any PC: the window closes by itself then). Language and theme (Deep Teal or Light) from `station.json`. A log per user in `%ProgramData%\TitanFit\logs\rate-reminder-<user>.log`. `Gym.Admin.exe --rate-reminder --check` asks the server once and prints the status and what the reminder would do now (exit code 0; 1 when the server does not answer): the install smoke test runs it.
- **Conversion and rounding (US dollars):** SYP = USD × rate, rounded to the nearest multiple of the **rounding step** (Admin > Settings > Gym rules, whole pounds, default 1; a half goes up) (`CurrencyRules.ToSyp`). Each payment is converted on its own.
- **Payments (US dollars):** every payment place (new member, renew, private training service, cafeteria sale) has a "Pay in: $ / SYP" picker. Stored per payment as above; a sale also keeps `cash_received` and gives the change in the paid currency (`cash_received_too_low` against the amount due in that currency). The station sends the rate it showed (`PaymentRequest.ExchangeRateId`), so the pounds the customer saw are the pounds stored; without it the server uses the newest rate. SYP without any rate: `no_exchange_rate`.
- **Reports:** totals in the input currency (see "Totals over a switch"); subscriptions, sales and the shift summary also give `Paid` (`CurrencyTotals`). In dollars the report shows the pounds taken and the currency table (taken in each currency, value in USD); in pounds the currency table and "Taken in US dollars (before the switch)" appear only when the period has dollar payments. Shift expected cash = opening + sales, in the shift's cash currency.
- **Display:** `Money.Format` = USD ("$12.50", both languages; in Arabic wrapped in marks so it keeps its place in a sentence), `Money.FormatSyp` = whole pounds ("230,000 ل.س"), `Money.Format(currency, …)`, `Money.FormatWithSyp`, `Money.Parse` (USD, up to 2 decimals) / `Money.ParseSyp` / `Money.Parse(currency, …)`. Controls: `MoneyText` (the input currency unless `Currency` is set or bound, e.g. a past payment's currency), `SypText` (the SYP equivalent of a USD amount at the day's rate, hidden without a rate and in SYP mode), `CurrencyPicker` (hidden in SYP mode). `Gym.UI.ExchangeRates.Current` is the station's money state: the input currency (`InputCurrency`, `IsSypMode`, `Format`, `Parse`, `Due`, `Payment`) and the rate, loaded at login, updated by the live event `ExchangeRateChanged` (it carries the input currency) and reloaded every 5 minutes. When the input currency changes, the shell loads the page on screen again (`AppShell.ReloadForCurrencyAsync`); the other pages load their prices when they are shown. The header shows the rate chip (USD only); the banner only in apps with `AppDefinition.ShowsRateBanner` (Admin).
- **API:** `GET /api/exchange-rates/current` (A R C: `ExchangeRateStatusDto` today, newest rate, state, rounding step, input currency), `POST /api/exchange-rates` (A: `{ sypPerUsd }`), `POST /api/exchange-rates/keep` (A), `GET /api/exchange-rates?from=&to=` (A: history, newest first, with `kept`), `GET /api/exchange-rates/reminder` (anonymous, server PC only), `PUT /api/settings/currency` (A: `{ inputCurrency, sypPerUsd? }` → the new settings and the change), `GET /api/settings/currency-changes` (A). Payment bodies take `payment: { currency, exchangeRateId }`.
- **Migrations:** `UsdAndExchangeRates` (bigint → numeric(14,2), the new payment columns, `settings.syp_rounding_step`, `exchange_rates`; it copies the old amounts into `paid_amount` and moves the untouched default plan prices to the USD sample prices); `InputCurrency` (`settings.input_currency`, `price_currency` on plans, products, subscriptions and sales, `shifts.cash_currency`, all `'Usd'` for the existing rows; `exchange_rates.kept`; the table `currency_changes`).

## Local-first storage and sync (L1)

Owner decisions of 2026-12-01 (approved): the Reception and Cafeteria apps become **local-first**. Each station PC always has a permanent local database; the server's PostgreSQL stays the main database and the final authority. The Admin app stays online-only (it runs on the server PC).

- **What a station keeps** (the same design, only the data its app uses, complete: every row, not a window):
  - **Reception PC:** members (with their photos, cached inside the database), subscriptions (memberships and private training services), plans, check-ins, staff (for the names and the offline login; never a password hash), settings, exchange rates, currency changes.
  - **Cafeteria PC:** product categories, products, stock movements, sales and sale lines, shifts, staff, settings, exchange rates, currency changes. **No member data at all**: no member tables, no photo cache.
  - Files: `%ProgramData%\TitanFit\local\reception.db` and `cafeteria.db` (a PC with both apps has both).
- **Same schema:** the station database is built from the same EF Core model as the server's (`Gym.Infrastructure` configurations, `GymDbContext` with a station `ModelScope`) on the SQLite provider: the same tables, the same column names. Only what SQLite cannot do differs, without a different column: no sequences (a row made on the station has a provisional negative key, member number or receipt number until the server's copy replaces it), times read back as UTC. The station adds its own bookkeeping tables `local_*` (sync state, outbox, needs attention, local changes, offline logins, photos). Proof: `SchemaMatchTests` (integration: PostgreSQL `information_schema` against the station's SQLite file, for every synced table the same columns; the station has only its app's tables) and `RowCodecAndSchemaTests` (unit: both EF models, column names, types, nullability, lengths).
- **Change feed (server):** every synced table has `row_version` (bigint). A trigger gives it the next value of one sequence, `sync_versions`, on every insert and update; a delete leaves a tombstone (`sync_tombstones`). `GET /api/sync/changes?scope=reception|cafeteria&since=&limit=` returns the scope's rows changed after `since`, oldest change first, up to `limit` (500 by default, at most 2000), with `next` (the next `since`), `hasMore`, `maxVersion` and the database `epoch`. Nothing is missed: the API applies writes one request at a time (`WriteGate`, a few ms each at the gym), so the versions are committed in order, and one page reads all tables in one snapshot (repeatable read). Rows travel as canonical JSON `{ column: value }` (`RowCodec`: decimals without trailing zeros, UTC times to 100 ns, lower-case ids, enums by name), the same on both databases; `staff.password_hash` is never sent (empty on the stations).
- **First sync of a new PC:** at the first online login, everything of its scope page by page, then (Reception) every member photo, under a busy screen "Preparing this PC". Later logins only sync quickly.
- **When a station pulls:** the server sends the live event `SyncChanged` after every write; every live event and every reconnect starts a pull; also once a minute and after each change made on the station. When the live connection drops, the station counts as offline at once (the next change is saved locally without waiting for a timeout). A server that does not take the connection fails after 3 s (`StationHttp.ConnectTimeout`, owner 2026-12-02: the station API client, the live connection's connect step and "Test connection"), not the system's ~21 s; a server that is reached but answers slowly still gets 10 s per request. The pages get the server's live events only after the pull wrote the change (a page that reloads on it sees the new data).
- **Check-ins offline (owner, 2026-12-02):** the repeat rule and the 2-minute same entry run on the PC with the data it has (its own entries and what it synced), and again on the server as of each scan's time. A scan the server finds within 2 minutes of another PC's entry is answered "applied" with that entry (`checkInId`) and records nothing; the PC's own row goes away at the rebase. The repeat marks are computed from the rows, so after a sync every PC shows the server's marks (see "Business rules").
- **Writes (outbox):** every change (check-in, new member, member data, renewal, private training service, trainer link / unlink, photo, new QR, sale, stock in, stock correction, opening a shift) is applied to the local database with the same services the server uses (the same rules: renewal dates, check-in result, stock) and queued in `local_outbox` in one transaction, with an operation id made on the station, the time, the staff member and whether it was made offline. Online it is sent at once and the screen gets the server's answer: its member number, its receipt number, or its refusal shown as an error like before (a check-in at the door is sent right after, without waiting). Offline nothing waits: the work goes on locally and everything is sent in order when the server answers again. Once a change is saved on the PC the screen never gets an error for it: a server that does not answer, answers with an error page (any 5xx, e.g. while it restarts) or fails later in the round counts as offline (the change waits and is sent later), so the staff never do it twice.
- **Exactly once:** `POST /api/sync/push` applies each operation in its own transaction together with its record in `sync_operations` (server only). An operation id that was applied before is answered with its first result (`duplicate`) and changes nothing; tested by sending a whole outbox twice more. An operation is applied as of the time it was made (its "today" for a renewal; a station clock ahead of the server's is not trusted). The sending login needs the scope's role; the operation counts for the staff member who made it (when his role allows it). Any error of one operation (a rule, bad data, or an unexpected one) refuses only that operation (rolled back, recorded, alert) and the next one goes on, so one bad operation never blocks a station; only a database that cannot be reached right now fails the whole push (sent again later). Station names longer than 64 characters are cut (the settings box takes 64).
- **Rebase:** after a pull, in one transaction: the station's own changes are undone (`local_overlay`: rows it added are removed, rows it changed get the server's version back), the server's rows are written, the operations the server applied leave the outbox, and the ones still waiting are applied again on top. After a sync a station is exactly the server's copy plus its unsent work.
- **Nothing is dropped silently:** an operation the server refuses (a duplicate national number, an item no longer for sale, ...) leaves the outbox for that station's **needs-attention list** (what, who, when, the server's reason; "Handled" removes it) and the admin gets an alert. Only an operation made online and refused at once goes back to the screen as an error (nothing was saved), as before local-first.
- **Conflicts** (the server is final):
  - **Two receptions renew the same member while offline:** both payments count, chained by the renewal rule in arrival order. The station sends the start date it showed; another start on the server gives the admin the alert "Renewed on two PCs".
  - **The same member's data edited on two PCs:** the last edit (by the time it was made) wins. PCs are told apart by their database id (`member_changes.station_id`, migration `MemberChangeStationId`), not their name: two PCs may both be called "Reception 1". An edit carries the member's version from when the screen loaded him, so a change from another PC while the screen was open counts as a conflict. Every edit is kept in `member_changes` with the values before: applied, replaced by a later edit from another PC, or not applied because a later edit had already arrived. An edit made without seeing the other one alerts the admin; Admin > Members > **Change log** shows them.
  - **Offline sales of the last items on two tills:** they go through and the stock may go below zero; the admin gets the alert "Stock below zero". Online sales keep `insufficient_stock`. A stocktake is sent with both the counted quantity and the change counted against that PC's stock: applied at once the counted quantity is set; applied late (offline, or the server did not answer in time) the change is used, so the other till's sales meanwhile still count.
  - **Prices:** an offline payment keeps the price the station charged (sale lines, a new member's first month, a renewal, the private training service), so the money recorded is the money taken even when the admin changed a price meanwhile. Online payments use today's price.
  - **Shift close:** only online and with nothing of that PC waiting, so the cash count includes every sale. The Close button is off with the reason; the server path refuses with `shift_close_offline` / `shift_close_pending`. Offline sales of another till of the same cashier can still arrive after the close (that till was offline): nothing is blocked, the sales count in the cashier's next shift and the admin gets the alert "Offline sales arrived after the shift was closed" (cashier, till, how many, total; one alert per closed shift, till and currency).
  - **New member offline:** the station makes the member id and the member QR code (the same `TF1-` format, random), so the QR works at once; the member number comes with the sync ("No. pending" until then). The server keeps the station's QR; if it were already in use (practically impossible) it gives a new one and alerts the admin ("New QR code"). A duplicate national number found by the server goes to needs attention.
  - **Receipts printed offline:** every station database has a 4-character code (made once) and a counter; a sale gets `7KQ2-00042` at once and an offline receipt prints "Receipt no. 7KQ2-00042 (offline)". The server keeps it in `sales.local_number`; the official number (`sales.number`) comes on sync, and the Receipts page shows both ("Receipt 1042", "… · 7KQ2-00042").
- **Offline login:** only staff who signed in online on that PC before, with the same password. The PC keeps a salted PBKDF2 verifier (ASP.NET Identity hasher) in its encrypted database, never the password, and the role of that last online login. The next sync revokes it when the server deactivated him or changed his password, username or role (the security stamp, taken from the token of the online login, so a change between the login and the next sync is seen too), or his role may not use the app; a refused online login removes it too. A server that answers with an error page (5xx) counts as offline for the login too. Anyone else: "Only staff who signed in on this PC before can sign in while offline". Staff already signed in keep working when the connection drops (the session keeps the password in memory only, to get a new token when the server is back or the token ran out, also on an idle PC whose only call is the pull; a refused one goes back to the login).
- **Exchange rate offline:** the last rate the PC got is used (the chip shows its day as usual).
- **Protection at rest:** the station database is encrypted with SQLCipher (`SQLitePCLRaw.bundle_e_sqlcipher`, AES-256). The key is 32 random bytes made once per PC, in `%ProgramData%\TitanFit\local\station.key`, protected with Windows DPAPI for the local machine (useless on another PC). Reception and Cafeteria may start at the same moment (the setup starts both): each writes a new key to its own temporary file and moves it in place only when there is none yet; the second one uses the stored key. The folder does not inherit permissions: SYSTEM and Administrators full control, Interactive (the people signed in at the PC, who run the apps) modify; not Everyone, not network logons. The Station setup locks it (`station-config.ps1 -LocalFolder`); the app creates it the same way when it is missing. `--self-test` checks: SQLCipher loaded, the database opens (or is created) with the DPAPI key, the file has no plain SQLite header, a wrong key is refused, the folder is locked. `e_sqlcipher.dll` imports only KERNEL32 (CI native-dependency step): the Cafeteria app still needs no Visual C++ runtime.
- **Schema upgrades:** the station keeps a hash of its model's create script. When a new app version has another model, the server tables are rebuilt from it (their rows copied for the columns both versions have; a new required column gets the model's default written through its EF type mapping, e.g. a zero time or amount as text, so EF reads it back), the bookkeeping tables are not touched (the outbox and the needs-attention list survive), and the sync starts from 0: a full download fills the new columns; until then, also offline, the copied rows are used. Operation payloads stay backward compatible (new fields optional). A row from an older server (or a saved before-image) without a column gets the model's default for a required column, never NULL. A row with a value this version cannot read (an enum value a newer server added) is skipped and logged instead of stopping the sync, and the PC downloads everything again at its next start (after it is updated the row comes in). Tested: `A_schema_upgrade_keeps_the_unsent_operations_and_the_data` (integration), `A_changed_model_rebuilds_the_tables_keeping_rows_and_waiting_operations` (unit).
- **Server restore:** `restore-backup.ps1` gives the database a new `epoch` (`sync_meta`): every station then clears its copy and loads everything again at its next sync (its unsent work stays and is sent), also a station that was going to load from 0 anyway after an app upgrade. A station also reloads when the server's newest version is below its own.
- **What still needs the server:** a new or edited cafeteria item (it needs its id; the PC gets it right after), the admin's pages, closing a shift, changing one's password. Offline they answer "This needs the server".
- **UI:** the header chip says Online / Sending · N waiting / Offline · N waiting (tool tip: that text and the last sync); on a narrow window (1366 x 768 at 125 %) it is compact, the light and the number waiting, so the page title fits; a page title still too long there is drawn smaller (down to 19 px), then as the page's short name with the full title as tool tip (every app; the smoke layout check fails on a cut page title); a banner while offline ("Working offline: N changes are saved on this PC …"); a red banner "The server refused N changes made on this PC" with **Show the list**. Admin: the **Alerts from the stations** banner on the Dashboard with the list (Seen per alert), **Change log** in Members. Screenshots: `<App>-offline`, `Cafeteria-shift-close-offline`, `<App>-needs-attention-banner`, `<App>-needs-attention`, `Admin-dashboard-alerts`, `Admin-members-change-log`.
- **Code:** `src/Gym.Station` (`StationStore`, `SyncEngine`, `LocalOperations`, `Replica` and the overlay, `Bookkeeping`, `LocalFirstGymApi`, `StationLive`, `StationApp`, `StationKey`), `src/Gym.Infrastructure/Sync` (`SyncTables`, `RowCodec`, `ChangeFeedService`, `SyncApplyService`, `MemberEditService`, `AlertService`), `src/Gym.Api/Endpoints/SyncEndpoints.cs`, `src/Gym.Api/Live/WriteGate.cs`; migration `LocalFirstSync` (row versions, triggers, `sales.local_number`, the server-only tables).
- **Tests:** unit (Windows job): the row codec, the model schema match, encryption and a wrong key, receipt numbers, the outbox and needs attention, offline logins, the schema rebuild, the sync engine against a fake server (an offline sale replaced by the server's copy, a refusal undone and listed, waiting work kept on top of new data, a restored server reloaded, a 5xx after the local save never reaching the screen, an expired token renewed by the pull and the photo download, a restore seen after an upgrade, rows without new columns and with unknown values, the live echo by station id, an unreachable server failing in about 3 s and counting as offline), the key file race, the token stamp, the conflict texts. Integration (Linux job, PostgreSQL and real station files): the schema match, the change feed (paging, tombstones, no password hashes), the idempotent push and the alerts, scope rights, the change log, **the owner's scenario** `Two_receptions_and_two_cafeterias_work_offline_then_match_the_server_row_by_row` (2 Reception + 2 Cafeteria PCs offline, 259 mixed operations from a fixed seed including the conflict cases and the repeat check-ins (a double scan, the same member at both desks within 2 minutes, a refused scan before the first payment, a member back an hour and two hours later, an earlier entry reaching the server after a later one), the admin changing a price, the rate, the fee and a member meanwhile; reconnect, sync; every scoped table on every station equal to the server row by row: 1,202 rows, 100 % identical; today's check-ins (49 entries, 35 admitted, 20 repeats, 15 people) with the same repeat marks and earlier times on the server and both Reception PCs; Reception 1's outbox sent twice more changes nothing; a new station's first sync equals the server), the schema upgrade, the shift close, the offline login (also on a 5xx), a server error page and an expired token, two PCs with the same name, a long station name, a late stocktake, offline sales after the shift close; repeat check-ins (`RepeatCheckInTests`: online first entry, double scan, repeats with every earlier time, refused scans, the dashboard and the attendance report counting people; offline on one PC then synced; two PCs offline with a cross-desk double scan and a late earlier entry, server and both PCs identical).
- **Repeat check-in tests (unit):** the rule (`RepeatCheckInRulesTests`: first and repeat entries, several earlier times, refused scans, per member and local day, arrival order, the 2-minute window both ways, people), the real `CheckInService` on a Reception PC's encrypted database (`RepeatCheckInServiceTests`: double scan and its edge, a refused scan before an admitted one, a scan applied late, people today), the card texts in English and Arabic with the times in reading order and the counted hours and minutes (`CheckInCardTests`), the sample API.

## UI and theme (TITANFIT)

- **Design files:** `design/*.dc.html`.
  - Live canvas, private to the owner: https://claude.ai/artifact/XqK7rQgsHL4pqLxNmuB6LD
  - The files need the Design canvas runtime to render. Read them as the reference for layout, EN/AR text and colors.
- **Screens designed:**
  - Reception check-in (`Main`)
  - Reception new member (`Reception-Register`)
  - Cafeteria cashier (`Cafeteria-POS`)
  - Admin dashboard (`Admin-Dashboard`)
- **Name:** TITAN**FIT** ("FIT" in brand cyan).
- **Logo:** gold crown with cyan gems over a white "T" and gold steps.
  - Source: the inline SVG in the sidebar of each design file.
  - Convert it to XAML geometry in `Gym.UI`.
- **Colors ("Deep Teal", chosen by the owner in step 2.1; replaces the graphite of the mockups):**

| Token | Value |
|---|---|
| Background | `#0A1C22` |
| Sidebar | `#0C2830` (vertical gradient to `#0A1F26` at the bottom) |
| Panel | `#0F2731` |
| Panel 2 | `#133340` |
| Line | `#1B3E4A` |
| Border | `#24505D` |
| Text | `#EEF7F9` |
| Text secondary | `#9DBCC4` |
| Text tertiary | `#C4DCE1` |
| Brand / accent (aqua) | `#22D8F0` |
| Turquoise (secondary accent) | `#14C2B8` |
| Accent gradient | `#22D8F0` → `#14C2B8`, left to right: primary buttons, active nav item, thin top accent line |
| Accent soft fill | `#22D8F0` at 12 % opacity: selected rows, active nav background, info chips |
| Gold (money, renew, premium) | `#D6A93A` (gradient `#F2CF6B` → `#D6A93A` → `#B8892A`) |
| Text on accent | `#04181D` |
| Status good | `#3DD68C` |
| Status warning | `#F5B83D` |
| Status bad | `#F26D6D` |

- **Theme code:** all colours are tokens in `Gym.UI/Themes/Colors.xaml` (Deep Teal) and `Colors.Light.xaml` (Light, the same keys). Styles, controls and pages use them through `DynamicResource` (`SetResourceReference` in code), so the theme switch is live. No colour literals in XAML or code, except the logo, the paper of printouts and the receipt drawing. See "Themes".

- **Themes** (owner, 2026-12-01: both themes, each PC picks its own):
  - **Deep Teal** (dark, the table above) is the default on first run; **Light** follows the owner-viewed mockups (`titanfit-mockups.html`, palette `light`).
  - **Switch:** a small moon / sun toggle (`controls:ThemeSwitch`) next to EN / عربي in the shell header and at the top of the login screen. It is live: `UiTheme.Current = Light` merges `Themes/Light.xaml` (`Colors.Light.xaml` + `Logo.Light.xaml`) on top of the app resources (the last merged dictionary wins) and Deep Teal takes it off again; every `DynamicResource` follows at once. `StationWindow.SetTheme` saves it as `theme` in station.json (like the language). The Windows title bar follows (dark #111317 or light #F4F8F9, `TitleBarColors`). `--theme dark|light` on the command line overrides station.json for one run.
  - **Stays dark in Light, as in the mockups:** the sidebar (`AppShell`) and the camera picture (Reception `CameraView`) carry `Themes/DeepTeal.xaml` as a local resource, so their `DynamicResource`s find the Deep Teal values first. The logo keeps the white-T variant there; on light screens (login) `Image.Logo` / `Image.LogoMark` are the light-background variant (ink #0B0D10 "T", like `titanfit-logo-light.svg`) and the wordmark "TITAN" is ink (#0B0D10). The window icon (`Image.AppIcon`) never changes.
  - **Always black on white:** the member QR tile and the receipt / shift report paper use `Brush.Paper` (#FFFFFF in both themes); the receipt drawing keeps its own ink.
  - **Light tokens** (Deep Teal → Light):

| Token | Deep Teal | Light |
|---|---|---|
| Background | `#0A1C22` | `#F4F8F9` |
| Sidebar, SidebarBottom | `#0C2830`, `#0A1F26` | the same (dark teal) |
| Panel | `#0F2731` | `#FFFFFF` |
| Panel 2 (insets, secondary buttons) | `#133340` | `#EAF2F4` |
| Field (inputs, drop-downs, calendar, tool tips, toasts) | `#133340` (= Panel 2) | `#FFFFFF` (with the Border line, as in the mockups) |
| Line | `#1B3E4A` | `#DCE7EA` |
| Border | `#24505D` | `#C9D9DD` |
| Text | `#EEF7F9` | `#0B2228` |
| Text secondary | `#9DBCC4` | `#4A666E` (mockup `#4E6A72`, a little deeper for 4.5:1 on the soft fills) |
| Text tertiary | `#C4DCE1` | `#2E4A52` |
| Text on accent | `#04181D` | `#04181D` |
| Accent (text, icons, focus) | `#22D8F0` | `#096E7D` (deep accent ink; the mockups' link colour is `#0A7686`) |
| AccentInk (chart bars, progress) | `#22D8F0` | `#0E9FB5` (mockup ink) |
| Turquoise | `#14C2B8` | `#0F9C93` (mockup ink 2) |
| Gold (money text, stars) | `#D6A93A` | `#805E12` (darker gold ink, 5.9:1 on white) |
| Good / Warning / Bad (text) | `#3DD68C` / `#F5B83D` / `#F26D6D` | `#0A7046` / `#8A5300` / `#B03030` (mockup `#0B7A4C` / `#955A00` / `#BF3434`, a little deeper) |
| AccentFill, TurquoiseFill, GoldFill, GoodFill, WarningFill, BadFill | `#22D8F0`, `#14C2B8`, `#D6A93A`, `#3DD68C`, `#F5B83D`, `#F26D6D` | the same: bright fills under dark text (primary and gold gradients, Danger button, check-in badge, cart badge) |
| Accent soft / line | aqua 12 % / 45 % | `#0E9FB5` 12 % / 40 % |
| Gold soft / line | gold 16 % / 45 % | `#B8892A` 14 % / 40 % |
| Good, Warning, Bad soft / line | 12 % / 45 % | 10 % / 40 % of the Light status colour |
| Hover / Pressed | white 6 % / 12 % | `#0B2228` 5 % / 10 % |
| Scrim (behind dialogs) | `#061418` 72 % | `#0B2228` 50 % |
| Logo tile | `#04181D` | `#FFFFFF` |
| Wordmark ("TITAN") | `#EEF7F9` | `#0B0D10` |
| Paper (QR, receipts) | `#FFFFFF` | `#FFFFFF` |

  - **Contrast:** `tests/Gym.Tests/Foundation/ThemeTests.cs` reads both dictionaries and checks, in Light, text, secondary, tertiary, accent, gold and status text at 4.5:1 or more on the background, panel, panel 2 and field, also on their soft fills and on hover / selected rows; dark text on every bright fill 4.5:1; accent ink and turquoise shapes 3:1. Deep Teal: the text tokens on its three surfaces. The primary and gold buttons keep the same gradients and dark text in both themes.
  - **Code that copies a colour** (the dashboard chart's SkiaSharp paints, brushes kept in list rows) redraws in `OnThemeChanged()` (see "How to add a page").
- **Status colors** always come with an icon and a label, never color alone.
- **Fonts:**
  - Alexandria (headings, numbers) and IBM Plex Sans Arabic (body). Both are Google Fonts (OFL).
  - Embedded in `Gym.UI/Fonts` with their `OFL.txt`, taken from the google/fonts GitHub repo.
  - google/fonts has Alexandria only as a variable font, which WPF cannot use for weights. The static Medium / SemiBold / Bold / ExtraBold files are instances of it made with fontTools (allowed by the OFL; Alexandria has no Reserved Font Name).
- **RTL:**
  - The whole UI flips with `FlowDirection` in Arabic.
  - Syrian month names (كانون الثاني … كانون الأول).
  - Western digits 0-9.
- **Touch:** buttons and targets 44 to 64 px. Check-in result readable from 2 m away.
- **Screen sizes** (step R1; the owner's PCs: 1366×768 and 1920×1080, at 100 % or 125 % Windows scaling):
  - Root cause of the v0.1.0 problem: the window opened at a fixed 1440×900 with a minimum of 1024×640, larger than a 1366×768 screen at 125 % (1093×566 logical px above the taskbar), so the bottom of every screen (Save, Charge, Close shift) was below the screen edge; pages and dialogs had fixed sizes and nothing scrolled; on a 1920×1080 screen at 100 % the window stayed 1440×900 at design size ("too small").
  - The window opens maximized on the work area (taskbar visible), minimum 900×520. The apps are per-monitor V2 DPI aware (`Gym.UI/app.manifest`, checked by `--self-test`), so Windows scaling (100 %, 125 %, 150 %) is sharp.
  - `UiScaleHost` (`Gym.UI/Responsive.cs`) draws the whole UI larger on big windows, never smaller: scale = min(width / 1366, height / 820), 1 to 1.6 (Reception, a touch screen read from a distance: reference 1280×768). 1920×1080 at 100 %: Admin and Cafeteria ×1.22, Reception ×1.3.
  - Breakpoints from the logical size the UI gets, inherited by every element: `ui:Responsive.IsShort` (< 720 px high: 1366×768 at 100 % and 125 %), `IsVeryShort` (< 600: 1366×768 at 125 %), `IsNarrow` (< 1200 wide: 1366×768 at 125 %). Styles use them in triggers; `ui:Responsive.CollapseWhenShort` / `CollapseWhenVeryShort` / `CollapseWhenNarrow` hide a secondary element (the big login logo, the recent check-ins, the shift card on the Sell screen).
  - Layout rules for every screen: the main action (Save, Charge, Check in, Renew, Close shift, a dialog's buttons) is docked outside the scrolling part and always visible; forms and side panels scroll (`ScrollViewer`, vertical only); side columns are proportional with a minimum and a maximum (`Width="0.75*" MinWidth="320" MaxWidth="400"`) instead of fixed; table columns are shares with a minimum; toolbars wrap (`controls:SplitRow`, `WrapPanel`); card rows and form columns wrap (`controls:ResponsiveColumns`); read-only pages may scroll as a whole below their `MinHeight` (Dashboard, Reports). Every page fits the page area of 1366×768 at 125 % (about 820×430 px, about 820×370 while the Admin app's exchange rate banner shows); below a page's `MinWidth` / `MinHeight` (default 720×340) the whole page scrolls (safety net for even smaller screens). The exchange rate chip and banner, the currency pickers and the Settings page's three parts follow the same rules (on the Sell screen the currency picker sits beside the cash field; on a very short window the Charge button, which shows the amount due, stands in for the total row; the rate entry with Save and Keep stays docked under the scrolling currency cards).
- **Motion:** short, and respects reduced-motion settings.

## App foundation (B0, shared by the 3 apps)

Everything shared is in `Gym.UI` and `Gym.Client`. An app agent adds files only inside its own project (`src/Gym.Reception`, `src/Gym.Cafeteria`, `src/Gym.Admin`): no change to shared files or to the CI workflow is needed. Ask the coordinator when something shared is missing.

- **API:** pages call `Context.Api` (`Gym.Client.IGymApi`, one method per endpoint; errors throw `GymApiException` with the server `Code`). `GymApiClient` talks to the server (Admin app). In the Reception and Cafeteria apps `Context.Api` is the local-first API (`Gym.Station.LocalFirstGymApi`, opened from `AppDefinition.OpenLocalFirst`): the same interface, answered from the PC's own database (see "Local-first storage and sync"); `Context.Sync` (`ISyncStatus`) gives online / offline, the changes waiting and the needs-attention list (null in the Admin app). `Gym.Client.Sample.SampleGymApi` answers from memory: 24 members (Arabic and Latin names, placeholder photos, every status: active, expiring, expired, never paid), 2 private trainers with 5 linked clients and their service, the 4 plans, 9 staff (3 club trainers with monthly ratings, 1 inactive), 17 products in Drinks / Shakes / Snacks / Supplements with stock movements (some low, one at 0, one inactive), 7 days of sales and shifts (today's still open), 14 days of check-ins, settings 3 days / $25 / rounding step 1, 30 days of exchange rates up to today's 11,500 SYP for $1 (every third seeded payment and sale in SYP). `SimulateExchangeRate(Stale | None | Today)` switches the rate state for the warning screenshots. It supports both input currencies like the server: `ChangeInputCurrencyAsync` (and `SimulateInputCurrencyAsync(Currency.Syp)` for the screenshots) converts the plans, the fee, the products and open shifts and records the change; reports, the dashboard and shift summaries use the same `MoneyConverter`; `KeepExchangeRateAsync` and `GetRateReminderStatusAsync` work too. It follows the server rules (status from `GetStatus`, stock = sum of movements, renewal chaining) and its writes work in memory, but it checks no roles and is not thread-safe. Logins: `admin`, `sara` (reception), `ahmad` (cashier), password `titanfit`.
- **Live updates:** `Context.Live` (`ILiveConnection`: `GymLiveConnection` keeps reconnecting by itself; `SampleLiveConnection` publishes the sample API's own changes; on a local-first station the events come after the PC pulled the change). Events come off the UI thread: wrap handlers in `Dispatcher.InvokeAsync`. The header shows Server online / Connecting / Reconnecting / Server offline (Admin), or Online / Sending · N waiting / Offline · N waiting on a local-first station.
- **Station settings:** `%ProgramData%\TitanFit\station.json` (`Gym.UI.Station.StationSettings`), camelCase JSON: `serverUrl` (default `http://localhost:5080`), `stationName` (empty = the app default: Reception 1, Cafeteria 1, Admin PC), `language` (`en` / `ar`), `cameraName`, `printerName`, `lastUsername`, `theme` (`dark` / `light`; missing or unknown = `dark`). No file = first run: the Server settings dialog opens (server address, Test connection = `GET /health`, station name). It is also on the login card and the server button in the header. Pages read `Context.Station` and send `Context.StationName` with check-ins, sales and shifts. A page changes a setting (the printer or camera picker) with `Context.SaveStation(s => s with { PrinterName = name })`: the window keeps it and writes the file (not in the smoke screenshots). The station installer may write this file.
- **Login and roles (`AppRoles`):** Reception app = Reception + Admin, Cafeteria app = Cashier + Admin, Admin app = Admin only; another role gets a clear message. The token stays in memory (`Context.Session`); a 401 on any call (login revoked or expired) goes back to the login with a message. Log out is in the sidebar. Station apps fill in the last username; the Admin app remembers nothing (the admin stays logged out on the server PC). On a server without an admin, the Admin app's login turns into "Create the first admin".
- **Shell:** `StationWindow` (maximized; login, then `AppShell`; content in `UiScaleHost`, see "Screen sizes"; the theme switch and EN / عربي in the header and on the login screen, see "Themes") with an overlay for the pages: `Context.Ui.Toast(...)`, `ShowError(ex)`, `ShowDialogAsync(new DialogRequest { Title, Message, Content, PrimaryText, OnPrimary })`, `ConfirmAsync(...)`, `ShowMessageAsync(...)`, `RunBusyAsync(...)`. Each page view is built once per login, so its state survives page switches; logout drops it.
- **How to add a page** (or fill a placeholder; every planned screen already has one in `Pages/`):
  1. `src/Gym.<App>/Pages/XxxPage.xaml` with the root `<shell:PageView x:Class="Gym.<App>.Pages.XxxPage" ...>` (copy a placeholder for the xmlns lines) and `public XxxPage(PageContext context) : base(context) { InitializeComponent(); }`.
  2. Load data in `public override async Task OnShownAsync(CancellationToken ct)` (runs each time the page is shown; the screenshot waits for it), not in `Loaded`. Text you set from code: set it again in `public override void OnLanguageChanged()`. Colours from code: `SetResourceReference(..., "Brush.Xxx")` (follows the theme switch); a colour copied out of the theme (a chart paint, a brush in a row) is taken again in `public override void OnThemeChanged()`.
  3. One line in `src/Gym.<App>/<App>App.cs`: `new("xxx", UiIcons.Users, <App>Text.Xxx, context => new XxxPage(context))`, optional `{ Title = <App>Text.XxxTitle }`. The id names the screenshot `<App>-xxx-<lang>.png`.
  4. Hardware (camera, scanner, printer): skip it when `Context.IsSample` (CI has none).
  5. Layout: follow "Screen sizes" (docked main action, scrolling content, no fixed side widths). The smoke run checks the page at 4 screen sizes; a cut-off control fails CI.
- **How to add strings:** `src/Gym.<App>/<App>Text.cs`: `public static LocalText Xxx { get; } = new("English", "العربية");` (`{0}` placeholders in both). XAML: `Text="{ui:Loc {x:Static local:<App>Text.Xxx}}"` (follows the EN / عربي switch); code: `<App>Text.Xxx.For(Context.Language)` or `.Format(Context.Language, args)`. Shared strings: `CommonText`, `ErrorText` (`ErrorText.Describe(ex, language)` turns API errors into staff messages). No visible text outside a strings class: the smoke run fails on an empty or untranslated Arabic text or different placeholders. Money: `controls:MoneyText Amount=...` or `Money.Format` ("150,000 SYP" / "150,000 ل.س"); numbers `NumberText`; dates `DateText` (Syrian months). Do not use `StringFormat` for numbers or dates (the Arabic culture changes the separators). Data that is always left-to-right (phone, URL, codes) gets `FlowDirection="LeftToRight"`; names and other data from code: `BidiText.SetText(textBlock, value)` (left-to-right when it has no Arabic letters). Numbers inside an Arabic sentence: a number in groups or several numbers in a row ("0944 123 456", "#00412 · 0944 123 456") come out reversed, so pass the text through `BidiText.FixNumbers(text, language)` (puts left-to-right marks around every space and sign of each number run and a right-to-left mark after it, like `Money` does for the minus; WPF resolves digits after Arabic letters as Arabic numbers and has no Unicode isolates) or wrap one value with `BidiText.Ltr(value)`. Do not put a URL inside an Arabic sentence (the bidi rules scramble it). Line icons keep their drawing in Arabic; only arrows and chevrons flip.
- **How to add sample data:** the built-in data above covers every planned screen. If a screen needs more, set `SampleSetup = async api => { ... }` in the app's `AppDefinition` and use the normal API calls on the sample (`await api.LoginAsync("ahmad", SampleGymApi.SamplePassword); await api.CreateSaleAsync(...)`); it runs once before the first screenshot. Do not edit `SampleGymApi` from an app. More states of a page (a filled-in form, another result) for the screenshots: `SmokeStates = [new("check-in-expired", "check-in", view => ((CheckInPage)view).ShowSampleAsync(...))]` in the `AppDefinition`; the smoke run shows the page, calls the function with its view and saves `<App>-<id>-<lang>.png`. States that switch the sample to Syrian pounds go last (the mode stays for the shots after them). A local-first app also gets, right after its pages, the shared states `offline` (banner and "Offline · 3 waiting"), `shift-close-offline` (Cafeteria: the button off with the reason), `needs-attention-banner` and `needs-attention` (the list), on `SampleSyncStatus`; then it is online again. A small window that is not a page (the Admin app's rate reminder): `SmokeWindows = [new("rate-reminder", sample => ...view...)]`; the smoke run draws it at the bottom right of an empty desktop, with the layout check.
- **Shared controls and styles** (all colours are theme tokens via `DynamicResource`; usage example: `Gym.UI/Shell/ControlsGalleryPage.xaml`, screenshot `<App>-controls-<lang>.png`): buttons `Button.Primary`, `Button.Secondary` (default), `Button.Gold`, `Button.Danger`, `Button.Ghost`, `Button.Icon` with `ui:ThemeAssist.Icon="{x:Static ui:UiIcons.Check}"` (44 px and up); implicit TextBox, PasswordBox, ComboBox, DatePicker and Calendar, CheckBox, ListBox, DataGrid (read-only, 52 px rows, define the columns), ScrollBar, ToolTip; `ui:ThemeAssist.Placeholder` and `ui:ThemeAssist.HasError` on inputs; Border styles `Card`, `Card.Inset`, `Chip`, `Divider`; text styles `Text.H1`, `Text.H2`, `Text.Body`, `Text.Strong`, `Text.Caption`, `Text.Overline`, `Text.Label`, `Text.Number`, `Text.Display`; controls (`xmlns:controls="clr-namespace:Gym.UI.Controls;assembly=Gym.UI"`) `Icon`, `StatusPill` (`Status="{Binding Membership.Status}"`: green / amber / red / grey with icon and label), `MoneyText`, `SearchBox` (`SearchChanged`, 300 ms debounce), `FormField` (`Label`, `Hint`, `Error`), `EmptyState`, `LoadingOverlay`, `Avatar` (+ `Images.FromBytes`; style `Avatar.Large` for a details card, smaller on short windows), `PagePlaceholder`, `ToastView`, `DialogFrame` (body scrolls, buttons docked), `ResponsiveColumns` (up to `Columns` side by side, fewer below `MinColumnWidth`; `controls:ResponsiveColumns.Weight` on a child), `SplitRow` (toolbar: first child at the start, the rest at the end, each on its own line when they do not fit), `ThemeSwitch` (moon / sun, raises `ThemeRequested`); line icons `UiIcons.*`; breakpoints `ui:Responsive.*`. CommunityToolkit.Mvvm 8.4.2 comes with Gym.UI for view models.
- **Smoke mode:** `Gym.<App>.exe --smoke-screenshots <dir> --lang en|ar [--theme dark|light] [--screen 1366x768@125]` writes `<App>-login`, `-server-settings`, (Admin) `-first-admin`, one per page id, one per smoke state, `-controls`, `-dialog` and `-theme-switch` PNGs (the last one: the first page after a live switch to the other theme, checked: the window background must be the new theme's), each at the 4 test screens (`SmokeScreen.All`: 1366×768 at 100 % and 125 %, 1920×1080 at 125 % and 100 %; the window content is the screen in logical px minus the taskbar, 48, and the title bar, 32; the PNG has the real pixels, e.g. 1366×668), named `<App>-<page>-<lang>-<WxH>-<scale>.png` (Light: `<App>-<page>-<lang>-<WxH>-<scale>-light.png`), plus `<App>-<lang>.json` (Light: `<App>-<lang>-light.json`; theme, DPI awareness, each screenshot with ok / error, the layout check, text problems, unhandled errors, binding warnings). The layout check (`Gym.UI/LayoutAudit.cs`) runs on every screenshot: every visible button, toggle, text box, combo box and date picker must be inside the window and not cut off by a parent (inside a scrolling area only along an axis that scrolls); primary buttons (`Button.Primary`, `.Gold`, `.Danger`) outside lists must be in view without scrolling (a primary-styled step inside a scrolling form says so with `ui:Responsive.ScrollsWithContent="True"`); lists and tables outside a scrolling area must show at least 44 px. Exit code 1 when a page threw, a layout problem was found, a string failed the check or a UI error was unhandled. Run it locally the same way to see a screen without a server.
- **Self-test mode:** `Gym.<App>.exe --self-test` loads the app's native and critical libraries and prints one line per check (`PASS  name: detail` or `FAIL  name: error`) and a summary; exit code 0 when all pass, 1 otherwise. No window, camera, scanner, printer, server or settings file. Shared checks (`Gym.UI/SelfTest.cs`): the embedded fonts, WPF rendering offscreen (English + Arabic text), per-monitor V2 DPI awareness (`app.manifest`), and at the end the Visual C++ runtime DLLs the process loaded (information). The app's own checks are `AppDefinition.SelfTestChecks`: Reception (`ReceptionSelfTest`): the OpenCV native library (`Cv2.GetVersionString()`), a camera-like BGR frame through OpenCV's grey conversion and ZXing back to the member code, the QRCoder PNG read back by ZXing, the three embedded sounds (read, not played); Admin (`AdminSelfTest`): SkiaSharp, HarfBuzz and a LiveCharts2 column chart drawn offscreen; Cafeteria (`CafeteriaSelfTest`): the receipt drawn in English and Arabic and written as an XPS print document to a temporary file (no printer). Reception and Cafeteria also check **Local database (encrypted)** (`StationApp.SelfTest`): the real `%ProgramData%\TitanFit\local\<app>.db` opens or is created with this PC's DPAPI key, SQLCipher is the SQLite library, the file has no plain SQLite header, a wrong key is refused, and the folder is locked. On a gym PC: `start /wait "" "C:\Program Files\TitanFit\Reception\Gym.Reception.exe" --self-test` in a command prompt (the lines appear there; `echo %ERRORLEVEL%`), or `& 'C:\Program Files\TitanFit\Reception\Gym.Reception.exe' --self-test | Out-Host` in PowerShell.

## Reception app (step 3)

`src/Gym.Reception`: four pages in the sidebar, built on "App foundation". Tests in `tests/Gym.Tests/Reception`.

- **Check-in** (`check-in`, design `Main`):
  - A member is identified by the webcam (OpenCvSharp, DirectShow; ZXing.Net looks for a QR about 8 times a second; the picture is mirrored like a mirror), by a USB barcode scanner in keyboard (HID) mode (a burst of keys ending with Enter anywhere on the page, read by key position so an Arabic keyboard layout does not matter: `KeyboardWedge`), or by the member number the staff type (`231`, `#00231`, or a typed `TF1-…` code).
  - The same code checks in once while it stays in view, and again after 5 s without it (`CheckInDebouncer`).
  - The big card: photo, name, member number and phone, a status pill and text, plan, start and end date, the days left (or since the end) in big digits, the part of the period used, a note, and a sound. Green: active ("Active · 25 days left"). Amber: expires within the threshold from the settings ("Expires in 2 days"). Red: expired ("Expired 6 days ago") or never paid, with a gold Renew button that opens renew for that member and checks him in after paying; red without Renew for an unknown code (e.g. an old QR after a reissue).
  - **Repeat entry** (owner, 2026-12-02, see "Business rules"): the frame, strip and headline turn orange ("Access granted again" / "مسموح بالدخول مجددًا"; a headline wraps instead of being cut) with the warning sound; under the headline, always in view (also on 1366×768 at 125 %), today's earlier times: "Came in earlier today at 9:15, 2 h 10 min ago" / "دخل في وقت سابق اليوم الساعة 9:15، قبل ساعتين و10 دقائق", several as "9:15 · 12:40, last time …" / "آخر مرة قبل …" (the time since the last one, to this entry; hours and minutes counted in Arabic, `ReceptionFormat.Duration`). The status pill and the days keep the status colour (green for an active member). The Arabic times go through `BidiText.FixNumbers`, so they stay in reading order. A double scan within 2 minutes shows that entry again (green for a first entry) and adds nothing.
  - Sounds: three generated WAVs embedded in the exe (`Sounds/ok.wav`, `warning.wav`, `denied.wav`), played by Windows.
  - Recent check-ins: the last 8 of today from both desks (live, newest first), tap one to show it again; a repeat entry has the orange **Repeat** mark ("متكرر") instead of its status; "Members today: N" counts people (different members let in today), not entries.
  - Camera picker (Windows camera names; two of the same get "(2)"), saved as `cameraName` in station.json. The station name goes with every check-in.
  - Fingerprint later: `CheckInPage.CheckInSource` is where a reader plugs in; the server needs a new `CheckInMethod` (today `QrCode` and `MemberNo`).
- **New member** (`new-member`, design `Reception-Register`):
  1. ID card: the USB 2D scanner types the ID barcode into the scan box; 0.4 s after the last key `IIdCardParser` fills the fields, and every field stays editable. The parser is a **placeholder** (`TolerantIdCardParser`): fields split by common separators or spaces, labelled fields in Arabic or English, otherwise the card order (first name, father, surname, mother, birth place), the national number as 11 digits, the birth date as d/m/yyyy, yyyy-m-d or 8 digits, Arabic-Indic digits too. It is replaced when the real scan arrives (open item 1). The raw text stays in the box only; nothing of it is sent or stored.
  2. Phone with +963 in front; a Syrian mobile is stored as `09xxxxxxxx` like the existing members (search finds every form).
  3. Photo: webcam preview, Take photo / Retake, cut to the centred square, 480 × 480 JPEG, uploaded after the member is created. Saving without a photo asks first.
  4. Member type (regular or private trainer), plan (1 / 3 / 6 / 12 months with prices), start today and the end date, cash, total in gold. A private trainer also pays the private training service at once (months × the monthly fee from the settings, a separate payment; it can be unticked).
  - Save creates the member with the first payment, then uploads the photo and pays the service (a failure there is reported; the member stays). Then the member QR is shown: QRCoder (error correction Q) from `MemberDto.QrCode`, the same text check-in reads, with Copy image, Save PNG and Print.
- **Members** (`members`): search by name (Arabic-normalized on the server), phone, national number, member number or QR (typed, a USB scanner anywhere on the page, or the webcam button); filter all / active / expiring / expired. Details: photo, ID data, phone, status, trainer or private service, payments and the check-ins of the last 90 days (a repeat entry with the orange Repeat mark). Actions: Renew (or the first payment; plan choice, the new dates by the server's renewal rule shown before confirming, total in gold), Show QR (copy, save, print, issue a new one after a warning), Change phone, Change photo.
- **Private trainers** (`private-trainers`): the trainers with their client count and private service ("Paid until …"); pay or renew the service (1, 3, 6 or 12 months × the fee, dates shown first); link a client (search; shows who already trains with another trainer) and unlink; make a member a private trainer, or back to regular (the server refuses while clients are linked: "Unlink the clients first").
- **Live updates:** `MemberChanged` and `CheckInRecorded` from the other desk refresh the page on screen (handlers on the UI thread, 0.4 s debounce); `SettingsChanged` updates the private training fee; a change of the input currency loads the page again (prices in pounds or dollars at once).
- **Offline (local-first):** search, check-in, new member, renewals, photos, QR codes and private trainers all work on the PC's own database; a member made offline shows "No. pending" until the sync gives his number (his QR works at once).
- **Prices in Syrian pounds:** plans, the fee, totals and the payment history in pounds; no "Pay in" picker, no dollar line, no rate chip. Past payments show in the currency they were recorded in.
- **Arabic:** numbers in groups go through `BidiText.FixNumbers`; names keep their own direction; the QR image and the camera picture are always left-to-right (a mirrored QR cannot be read).
- **Smoke screenshots:** every page on sample data, plus the states `check-in-expiring`, `check-in-expired`, `check-in-repeat` (a member let in at 9:15 and 12:40 comes back: the orange card and the Repeat mark on the newest recent tile; `SampleGymApi.CheckInAtAsync` makes the earlier entries), `new-member-filled`, `new-member-saved` (QR shown), `members-renew`, `members-qr`, `private-trainers-pay`, the payments in pounds (`new-member-filled-syp`, `members-renew-syp`, `members-paid-syp`, `private-trainers-pay-syp`), the rate states (`rate-stale`: amber chip, `rate-missing`: no chip; no banner in this app) and last the prices in Syrian pounds (`new-member-syp-mode`, `members-renew-syp-mode`, `private-trainers-pay-syp-mode`, `check-in-syp-mode`). Sample mode opens no camera, scanner or sound.
- **Hardware assumed:** one USB webcam per reception PC (autofocus, open item 4) and a USB 2D barcode scanner in keyboard (HID) mode with Enter after each code (it reads the ID barcode and, held to a phone, the member QR). The OpenCV native library is inside the exe (OpenCvSharp4.runtime.win). Older OpenCvSharp builds needed the Microsoft Visual C++ 2015-2022 (v14) x64 runtime; the current one links it statically (CI, "Build and release"), and the Station setup installs the runtime with the Reception app anyway (see "Installers"). Without a working camera the card says "Camera not available" and check-in goes on with the scanner and the member number; `Gym.Reception.exe --self-test` then shows whether OpenCV loads.

## Cafeteria app (step 4)

`src/Gym.Cafeteria`, for the 2 cafeteria PCs (Cashier and Admin logins). Four screens, in sidebar order (screenshot id in brackets):

- **Sell** (`cashier`, plus `cashier-paid`), after `design/Cafeteria-POS.dc.html`:
  - Low-stock banner (count + the lowest items), the scan / search box, category tabs from the API with counts, big product tiles: name, price in gold, the stock left after the cart (grey, amber when low, red and disabled when out), a ×N badge for what is in the cart.
  - Order: lines with − / + (− at 1 removes, + stops at the stock), line totals, the current shift (open since, sales, total), cash received with quick amounts (exact, next 5,000 / 10,000 / 50,000) and the change, the total, **Charge** (one `POST /api/sales` with `Context.StationName`; cash only, as in Contracts).
  - `insufficient_stock` (another till sold first): the stock is reloaded, the short lines turn red ("Only 7 in stock") and a dialog lists them (from `shortages` in the answer, else by comparing with the fresh stock). A timeout says to check Receipts before charging again.
  - After a sale: the paid panel (receipt number, change to give, print status, Reprint, New order); the receipt prints at once. Live `StockChanged`, `ProductChanged` and `SaleCompleted` update tiles, cart, banner and shift totals.
- **Stock** (`stock`, plus `stock-adjust`): items with category, barcode, price, stock and minimum, a status pill (in stock / low / out / inactive), low rows tinted; filters: search (name or barcode), category, low only, show inactive. The selected item: stock, minimum, price, **Stock in** (quantity + note), **Adjust** (a change or the counted quantity, reason required; the new stock is shown before saving and a result below zero is refused in the form and by the server, `negative_stock` / `insufficient_stock`), **Edit**, and its movements of the last 90 days. **New item / Edit item:** names EN and AR, category, price, barcode (scan into the field), minimum stock (the low-stock threshold per item), active.
- **Shift close** (`shift-close`, plus `shift-report`): the open shift (or a past one picked in the list) with sales, sales total, opening cash, expected cash and items sold. **Close shift** with the counted cash (missing / extra / matches shown while typing) and a note, confirmed; then the shift (Z) report prints. **Shift report** shows the report as it prints, with Print. No open shift: **Open shift** with the opening cash (a sale also opens one). Past shifts of the last 14 days with totals and status (open / closed / cash short); a cashier sees his own, an admin everyone's.
- **Receipts** (`receipts`): the day's sales (date picker; a cashier sees his own), the selected receipt exactly as it prints (80 mm), Reprint. The station's hardware: the **receipt printer** picker (installed Windows printers or "Windows default printer", saved as `printerName` in station.json through `Context.SaveStation`), Test print (EN + AR sample), and a **barcode scanner test** field.
- **Receipt** (EN or AR, the UI language): TITANFIT, receipt number, date and time, station, cashier, items (name, then qty × price and the line total), total, payment cash, cash received and change, thank-you line. The shift report: shift number, station, cashier, opened / closed, sales, sales total, opening, expected and counted cash, difference, items sold, note, printed time.
- **Code:** view models without WPF (`Sales/Cart.cs`, `Sales/CashierViewModel.cs`, `Sales/ShiftViewModel.cs`, `Inventory/StockViewModel.cs`), `Hardware/BarcodeWedge.cs`, `Receipts/ReceiptLayout.cs` (the slip as rows of text), `Receipts/ReceiptView.cs` (draws the rows for the preview and the printer), `Receipts/ReceiptPrinter.cs` (`IReceiptPrinter`, `WindowsReceiptPrinter`, `PreviewReceiptPrinter`). Unit tests: `tests/Gym.Tests/Cafeteria` (cart math, quick cash rounding, the wedge, receipt rows and view in Arabic, the view models on the sample API).
- **Hardware assumptions (until tested on site):**
  - **Barcode scanner:** USB, keyboard (HID) mode, Enter after each code. On the Sell screen a keyboard wedge on the window takes a burst of 4+ characters at most 60 ms apart followed by Enter as a scan, wherever the focus is (what the scanner typed into a field is taken back); an unknown code gives a warning toast and a beep. Slower typing is normal typing; Enter on a whole barcode in the search box also adds the item. On the other screens a scan simply types into the focused field (item barcode, scanner test).
  - **Receipt printer:** any Windows printer driver (WPF printing: an XPS page with the receipt drawing). Paper narrower than 100 mm counts as a roll: the page is as long as the receipt, 72 mm printable width; on an A4 printer the receipt sits at the top of the page. ESC/POS (raw printing, cutter and cash drawer commands, logo) waits for the printer model (open item 2): a new `IReceiptPrinter` can print the same `ReceiptLayout` rows.
  - Low-stock warning: the shell has no badge on the sidebar items, so the Sell screen shows a banner and the Stock screen a count.
  - Smoke screenshots: no printer and no scanner are touched (`Context.IsSample`); the Sell screen shows a filled cart with cash typed in. Last, the prices switch to Syrian pounds: `cashier-syp-mode`, `cashier-paid-syp-mode`, `stock-syp-mode`, `shift-close-syp-mode` (the open shift converted at the switch), `receipts-syp-mode` (the morning's dollar receipts keep their dollars).
- **Prices in Syrian pounds:** tiles, cart, cash, change, receipts and the shift close in pounds only (no "Pay in" picker, no rate line). A past receipt and a closed shift keep the currency they were recorded in; the day's sales list totals each currency on its own ("$12.50 + 230,000 SYP").
- **Offline (local-first):** selling, stock in and stock corrections work on the PC's own database; an offline receipt prints the station's number ("7KQ2-00042 (offline)") and keeps it next to the official number after the sync. Closing a shift needs the server and nothing waiting (the button says why). A new or edited item needs the server.

## Admin app (step 5)

The Admin app (`src/Gym.Admin`, Admin role only) has these pages; each one is in the smoke screenshots (`Admin-<page>-en|ar.png`). The amber banner under the header (today's rate missing, prices in dollars) shows only in this app and points to Settings.
- **Dashboard** (`GET /api/dashboard` + this month's reports + backup status + the open alerts): the red banner **Alerts from the stations** (two renewals offline, a member edited on two PCs, stock below zero, a refused change, a replaced QR code) with the list, each with Seen (`GET /api/alerts`, `POST /api/alerts/{id}/resolve`); today's check-ins as **people** (different members let in; busiest hour, and "Repeat entries: N" when someone came back), active / expiring / expired members, revenue today (subscriptions and cafeteria) and this month (memberships, private training, cafeteria), check-ins by hour (LiveCharts2 column chart, SkiaSharp, theme colours), members expiring within the threshold, low stock. A banner warns when the last backup failed or is older than 2 days. It refreshes on the live events (check-ins, members, sales, stock, products, settings) and once a minute.
- **Members:** search (name, phone, national number, member number), status filter (all, active, expiring, expired), type filter (regular, private trainers), pages of 20; the chosen member's status line, details, private trainer service and linked clients (or his trainer), payments and the check-ins of the last 30 days (Admitted, orange **Repeat** for a repeat entry, Refused). **Change log**: every edit of his data (where, who, when, what changed; applied, replaced by a later edit, or not applied). Edit changes the member data (names, birth, national number, phone, type, notes); renewals, photos, QR codes and trainer links stay in the Reception app. No delete, no refund.
- **Plans & prices:** list, add and edit (months 1 to 120, price, active). A new price applies to new payments only.
- **Cafeteria items:** search, category filter, inactive items on demand; add and edit (names EN / AR, category, price, barcode, low-stock minimum, active); "Stock" takes in a delivery or sets the counted quantity (stocktake). The stock never goes below 0.
- **Staff & ratings:** staff list (job, login and role, phone, active); add and edit (job type, optional login with username, role and password; a club trainer with a login needs an explicit role); reset password. The server refuses to remove the last admin (`last_admin`) and signs a person out on every PC when his login, role, password or active flag changes. Club trainers get one rating a month (1 to 5 stars + note); rating a month again replaces it; the history stays.
- **Settings** (three parts, one at a time):
  - **Currency & rate:** "Prices are in" Syrian pounds / US dollars (a click opens the conversion preview: every plan, the fee and three items now → after; to dollars, or without any rate, the rate is typed in the dialog; Convert the prices confirms); the last change ("Changed to Syrian pounds on … by …, at $1 = …"). In US dollars: today's rate (value, Today / Kept today / Old rate / No rate, who and when, a worked example), the new rate field with **Save today's rate** and **Keep same rate** (while today's is missing) docked at the bottom, and the rate history of 90 days (newest first, who, time, "Kept (same rate)"). In Syrian pounds: the currency changes instead of the rate history.
  - **Gym rules:** the expiring-soon threshold (0 to 60 days), the private training monthly fee (in the input currency) and the rounding step, with a worked example.
  - **Server & backup:** the server version (`/health`), address, this PC and the signed-in admin; a summary of the daily backup.
  - Smoke states: `settings` (currency, dollars), `settings-rules`, `settings-system`, `settings-rate-none`, `settings-rate-stale`, `settings-rate-kept`, `settings-switch-syp` (the preview), `settings-syp`, `settings-rules-syp`, `dashboard-syp`, `plans-syp`, `cafeteria-items-syp`, `members-syp`, `reports-sales-syp` (this month across the switch, in pounds), `settings-switch-usd` (back, with a typed rate), `settings-usd-again`; the reminder windows `rate-reminder` and `rate-reminder-update`.
- **Rate reminder:** `Gym.Admin.exe --rate-reminder` (see "Money and the exchange rate").
- **Reports:** subscriptions, attendance or sales for today, this week (from Saturday), this month, last month or custom dates: totals and tables; Export CSV (UTF-8 with BOM, so Excel shows Arabic) and Print. Attendance: scans, admitted entries, **repeat entries**, refused, different members; by day the people (different members) and the repeat entries; by hour the people (a member once per hour and day).
- **Backups:** see "Backups".
- **First admin:** the server setup wizard creates the first admin (`POST /api/setup/admin`). If it was skipped, the Admin app's login shows "Create the first admin" instead; when the admin was created elsewhere meanwhile, the form goes back to sign-in.
- Logic with unit tests is in `src/Gym.Admin/Logic` (report periods and tables, CSV, rating months, form checks); `tests/Gym.Tests` references the Admin app.

## Backups (step 5)

- **Daily job:** the server (`BackupScheduler` in Gym.Api) checks every minute; at the daily time (default **02:00**, server PC local time) it runs `pg_dump --format=custom` with the server's own connection (`server.json`; the password goes in `PGPASSWORD`, never on the command line). A run that was missed while the PC was off happens as soon as the server is back. A new install waits for the first 02:00. "Back up now" in the Admin app runs the same backup at once.
- **pg_dump:** the one installed with the server (`C:\Program Files\TitanFit\pgsql\bin\pg_dump.exe`, found next to `Server\`), else the path in the backup settings or `Backup:PgDumpPath`, else the PATH. It must be the server's major version (17).
- **Folder:** `%ProgramData%\TitanFit\backups` by default (created by the server setup for SYSTEM and Administrators only: the dumps hold member data). For the external drive (open item 8) choose a folder on the Backups page; the server checks that it exists and that it can write there. When the drive is unplugged the run fails with `backup_folder_missing` and the warning shows.
- **Files and retention:** `titanfit-YYYYMMDD-HHmm.dump` (`-2`, `-3` for a second one in the same minute). After a good backup only the newest N stay (setting, default **30**, 1 to 365). Nothing else in the folder is ever deleted (other files, `.partial` leftovers, the `titanfit-before-restore-*` copies).
- **Settings and results:** `%ProgramData%\TitanFit\backup-settings.json` and `backup-state.json` (not in the database, so they survive a restore); each run is also logged to `%ProgramData%\TitanFit\logs\backup.log` and the server log.
- **Warning:** the dashboard and the Backups page warn when the last run failed, when the last good backup is older than **2 days**, or when there is none yet.
- **Restore (on the server PC, never from the app):**
  1. Pick the file (Backups page list, or the folder on the drive).
  2. Open PowerShell **as administrator** and run `& 'C:\Program Files\TitanFit\Setup\restore-backup.ps1' -BackupFile 'E:\TitanFit-Backups\titanfit-20261127-0200.dump'`, then type `YES`.
  3. The script checks the file (`pg_restore --list`), saves the current data as `%ProgramData%\TitanFit\backups\titanfit-before-restore-<time>.dump`, stops the TitanFit Server service, drops and recreates the `titanfit` database, restores it with `pg_restore --no-owner --role=titanfit` as the PostgreSQL superuser from `database-admin.json`, starts the service (newer migrations apply) and waits for `/health`. Log: `%ProgramData%\TitanFit\logs\restore.log`.
  4. Everything in the database goes back to the time of the backup (members, payments, check-ins, staff and logins, products, stock, sales). Photos, keys and settings files stay as they are. The database gets a new identity for the stations (`sync_meta.epoch`): every Reception and Cafeteria PC loads the restored data again at its next sync; what it had not sent yet is sent again.
  - By hand, without the script: stop `TitanFitServer`, then with the superuser password from `database-admin.json`: `psql -h localhost -p 5433 -U postgres -d postgres -c "DROP DATABASE titanfit WITH (FORCE)"`, `... -c "CREATE DATABASE titanfit OWNER titanfit"`, `pg_restore -h localhost -p 5433 -U postgres -d titanfit --no-owner --role=titanfit <file>`, then give the database a new identity for the stations (without it the Reception and Cafeteria PCs keep rows the backup does not have): `psql -h localhost -p 5433 -U postgres -d titanfit -c "UPDATE sync_meta SET epoch = gen_random_uuid()"` (a backup from before the local-first version has no `sync_meta`: the API's migration adds it with a new epoch at the start), start `TitanFitServer`.
- **Tests:** unit tests (names, retention, schedule with a fake clock, warning, settings checks); integration tests with the real pg_dump 17 (the Linux job installs `postgresql-client-17` from the PGDG apt repo); the install smoke test runs "Back up now" on the real Windows install, checks the file and its ACL, reads it with `pg_restore --list`, then restores it with `restore-backup.ps1` and checks that later changes are gone.

## Security

- The QR holds no personal data (random code only).
- Role-based access on every API endpoint.
- Passwords are stored hashed.
- Data stays on the LAN. Daily backups (see "Backups"; the backup folder is for SYSTEM and Administrators only).
- The Reception and Cafeteria PCs' local databases are encrypted (SQLCipher, a key per PC protected with DPAPI) in a locked folder; they hold no password hashes, only salted verifiers of the people who signed in on that PC (see "Local-first storage and sync"). A Cafeteria PC holds no member data.
- Never commit passwords, connection strings with secrets, or member data. **This repo is public.**

## API overview (step 2.4)

- **Server:** `Gym.Api`, `http://<admin-pc>:5080` (setting `Urls`). Runs as the Windows service `TitanFitServer` ("TitanFit Server", `UseWindowsService`) or as a console app for development. Swagger UI (`/swagger`) and `/openapi/v1.json` in Development only.
- **Configuration** (appsettings.json, then `%ProgramData%\TitanFit\server.json` written by the server setup, then environment variables such as `ConnectionStrings__Gym`; nothing secret is committed):
  - `ConnectionStrings:Gym`: PostgreSQL connection string.
  - `Database:MigrateOnStartup` (default true): apply migrations and default data at start.
  - `Storage:DataPath` (default `%ProgramData%\TitanFit`): member photos and the token signing key.
  - `Jwt:Key` (optional, 32+ bytes): otherwise a random key is created once in `{DataPath}/keys`. `Jwt:LifetimeHours` (default 12).
- **Login:** `POST /api/auth/login` returns a JWT (staff id, name, role). Send it as `Authorization: Bearer`. A token stops working at once when the staff member is deactivated or his password, username or role changes.
- **First run:** `GET /api/setup/status` and `POST /api/setup/admin` create the first admin; refused once an admin exists.
- **Errors:** RFC 7807 problem details with a stable `code` (e.g. `insufficient_stock`, `duplicate_national_no`, `not_a_private_trainer`): 400 rule or input, 401 not logged in, 403 role, 404 not found, 409 conflict.
- **Live updates:** SignalR hub `/hubs/gym` (any logged-in staff) pushes `CheckInRecorded`, `MemberChanged`, `StockChanged`, `ProductChanged`, `SaleCompleted`, `SettingsChanged`, `ExchangeRateChanged` (also after a currency switch: it carries the input currency) and `SyncChanged` (after every write: the stations pull).
- **Writes one at a time:** non-GET requests (except the backups) run one after the other (`WriteGate`), so the stations' change versions are committed in order. `Gym.Client.GymLiveConnection` wraps it (auto-reconnect).
- **Client:** `Gym.Client.IGymApi` has one method per endpoint below; `GymApiClient` implements it for the server, `Sample.SampleGymApi` in memory (see "App foundation").

Roles: **A** = Admin, **R** = Reception, **C** = Cashier. Admin can call everything.

| Endpoint | Roles | What |
|---|---|---|
| `GET /health` | anyone | status and version |
| `POST /api/auth/login` | anyone | log in → token |
| `GET /api/auth/me`, `POST /api/auth/change-password` | A R C | own account |
| `GET /api/setup/status`, `POST /api/setup/admin` | anyone (first run only) | create the first admin |
| `GET /api/members?q=&status=&type=&page=&pageSize=` | A R | search by name (Arabic-normalized), phone, national no, member no or QR |
| `GET/PUT /api/members/{id}`, `POST /api/members` | A R | get, update (logged in the change log), register (optional `planId` pays the first month(s)) |
| `PUT/GET /api/members/{id}/photo` | A R | photo upload (raw image/jpeg or image/png, max 5 MB) and download |
| `POST /api/members/{id}/renew` | A R | renew with a plan (early renewal rule) |
| `POST /api/members/{id}/qr-code` | A R | reissue the QR code (old one stops working) |
| `GET /api/members/{id}/subscriptions` | A R | payment history |
| `POST /api/check-ins`, `GET /api/check-ins?from=&to=&memberId=` | A R | check in by QR code or member no (logged with station) → status, days, photo URL, `earlierToday` (UTC times of the member's earlier admitted entries that day), `isRepeat`, `sameEntry` (a scan within 2 minutes of an entry: that entry, nothing recorded, no live event); check-in log, each entry with `isRepeat` and `earlierToday` |
| `GET /api/plans` | A R C | plans and prices |
| `POST /api/plans`, `PUT /api/plans/{id}` | A | edit plans and prices (deactivate with `isActive`) |
| `GET /api/private-trainers`, `GET /api/private-trainers/{id}/clients` | A R | trainers with client count and service status; their clients |
| `PUT/DELETE /api/private-trainers/{id}/clients/{memberId}` | A R | link / unlink a client |
| `POST /api/private-trainers/{id}/service` | A R | buy or renew the private training service (months × fee) |
| `GET/POST /api/staff`, `GET/PUT /api/staff/{id}` | A | staff, type, optional login, active |
| `POST /api/staff/{id}/password` | A | reset a password |
| `GET /api/staff/{id}/ratings`, `PUT /api/staff/{id}/ratings/{year}/{month}`, `GET /api/staff/ratings?year=&month=` | A | club trainer ratings and history |
| `GET /api/product-categories`, `GET /api/products?q=&categoryId=`, `GET /api/products/{id}`, `GET /api/products/by-barcode/{code}` | A R C | categories, products with current stock and low-stock flag |
| `POST/PUT /api/product-categories`, `POST/PUT /api/products` | A C | edit categories and products |
| `GET /api/stock?lowOnly=`, `POST /api/stock/in`, `POST /api/stock/adjustments`, `GET /api/stock/movements` | A C | stock levels, stock-in, adjustments (delta or counted), history |
| `POST /api/sales`, `GET /api/sales/{id}`, `GET /api/sales?from=&to=&cashierId=` | A C | sell (one transaction) → receipt; a cashier lists his own sales |
| `POST /api/shifts/open`, `GET /api/shifts/current`, `POST /api/shifts/{id}/close`, `GET /api/shifts/{id}/summary`, `GET /api/shifts` | A C | shifts and the summary per cashier and shift (a cashier sees his own) |
| `GET /api/dashboard` | A | today's check-ins as people (`checkInsToday`: different members let in; `repeatEntriesToday`; by hour, a member once per hour), active / expiring / expired counts, revenue (subscriptions, private training, cafeteria), low stock, expiring list |
| `GET /api/reports/subscriptions`, `/attendance`, `/sales` `?from=&to=` | A | reports over local days, both ends included (attendance: `byDay` people and `repeats`, `byHour` people, `repeatEntries`) |
| `GET /api/settings` | A R C | expiring-soon threshold, private training fee (in the input currency), SYP rounding step, input currency |
| `PUT /api/settings` | A | change the settings (not the currency; 409 `currency_changed` when sent for the other one) |
| `PUT /api/settings/currency`, `GET /api/settings/currency-changes` | A | switch the input currency (converts every price; to USD a rate is required); the changes, newest first |
| `GET /api/exchange-rates/current` | A R C | the rate in use (newest), its state (today / stale / none), the rounding step, the input currency |
| `GET /api/exchange-rates?from=&to=`, `POST /api/exchange-rates`, `POST /api/exchange-rates/keep` | A | rate history (newest first, with `kept`); enter today's rate (SYP for $1); keep the same rate for today |
| `GET /api/exchange-rates/reminder` | anyone, server PC only | the rate status for the 11:00 reminder (403 `local_only` from another PC) |
| `GET /api/backups`, `GET /api/backups/status`, `POST /api/backups` | A | backup files (newest first); last run, last good backup, next run, warning; back up now (a failed run answers `succeeded: false` + `errorCode`; 409 `backup_running`) |
| `GET/PUT /api/backups/settings` | A | backup folder (must exist and be writable: `backup_folder_missing`, `backup_folder_not_writable`), daily time, how many to keep, pg_dump path |
| `GET /api/sync/changes?scope=&since=&limit=` | A R (reception), A C (cafeteria) | the change feed of a station scope: rows changed after a version, paged, tombstones, epoch |
| `POST /api/sync/push` | A R C (the op's scope) | a station's outbox: operations in order, each applied once (op id), result per op (applied / duplicate / refused with code) |
| `GET /api/alerts?all=`, `POST /api/alerts/{id}/resolve` | A | the alerts from the stations' sync; mark one as seen |
| `GET /api/members/{id}/changes` | A | the member data change log |
| `/hubs/gym` (SignalR) | A R C | live updates |

## Build and release (GitHub Actions)

The workflow file is `.github/workflows/build.yml`. It is added in step 2.1.

- **Triggers:** push and pull request to `master`, and tags `v*`.
- **Job on `windows-latest`:**
  1. Set up .NET 10, then restore, build (Release) and test.
  2. Publish `Gym.Api`, `Gym.Admin`, `Gym.Reception`, `Gym.Cafeteria` as standalone exes: `-r win-x64 --self-contained -p:PublishSingleFile=true` (WPF apps also `-p:IncludeNativeLibrariesForSelfExtract=true`). The gym PCs need no .NET install.
  3. Self-test: each published exe runs with `--self-test` (see "App foundation"), its bundle unpacked into `bundle-extract/`. Then **native dependencies**: `dumpbin /dependents` on each exe and every native file its bundle unpacks shows which app needs the Microsoft Visual C++ runtime (`msvcp140*.dll`, `vcruntime140*.dll`, ...; WPF's own `vcruntime140_cor3.dll` does not count). The step lists the imports of each file. Today no app imports it: `OpenCvSharpExtern.dll` (OpenCvSharp4.runtime.win 4.13.0.20261107), `libSkiaSharp.dll`, `libHarfBuzzSharp.dll` and `e_sqlcipher.dll` (SQLCipher, Reception and Cafeteria) link the C runtime statically (it imports only KERNEL32), and the WPF files use `vcruntime140_cor3.dll`. The Station setup installs the runtime with the Reception app anyway (a safety net for an OpenCV build that needs it). An app whose setup does not install the runtime (Admin, Cafeteria) fails the step as soon as one of its native files imports it.
  4. Smoke test: each WPF exe runs with `--smoke-screenshots <dir> --lang en|ar --theme dark|light` on the in-memory sample data (no server): 3 apps × 2 languages × 2 themes. It renders the login, the server settings, every registered page, the control gallery, a dialog and a live theme switch offscreen at the 4 test screens (1366×768 at 100 / 125 %, 1920×1080 at 125 / 100 %, rendered at that DPI), runs the layout check on each (see "Smoke mode"), checks the embedded fonts and every EN/AR string, writes `<App>-<page>-<lang>-<screen>.png` (Light: `...-light.png`) plus a manifest `<App>-<lang>.json` (Light: `<App>-<lang>-light.json`), and exits non-zero when anything failed. Light runs at all 4 screens like Deep Teal (about 2 more minutes). CI checks every PNG in the manifests (exists, > 10 KB, the `-light` name in Light), the theme in each manifest, that the apps run PerMonitorV2, lists every layout problem and prints a table per app, theme, language and screen (screenshots, controls checked, primary buttons, problems), so a new page needs no workflow change.
- **Job `installers`** (`windows-latest`, after the Windows job): `installer/build-installers.ps1` builds both setups (see "Installers") from the `titanfit-exes` artifact.
  - The runner has an Inno Setup 6 preinstalled (version not readable); the script installs the pinned 6.7.4 (SHA-256 checked) so the build does not depend on the runner image. PostgreSQL and Inno Setup are pinned in `installer/downloads.json` and cached with `actions/cache`.
  - The Visual C++ redistributable for the Station setup (`vc_redist.x64.exe`) comes from Microsoft's permalink `https://aka.ms/vc14/vc_redist.x64.exe` (in `downloads.json`), cached per month (`vcredist-x64-<yyyy-MM>`). Microsoft publishes no fixed hash for it, so `build-installers.ps1` accepts it only with a valid Authenticode signature whose signer is Microsoft Corporation, the product name of the x64 Visual C++ redistributable and a 14.x version (checked on every build, cached or not); otherwise the build fails. Its version goes into the Station setup (`/DVCRedistVersion`).
  - Version: `<Version>` in `Directory.Build.props`. On a tag, the tag must be `v<Version>` (or `v<Version>-suffix`, a pre-release), otherwise the job fails.
- **Job `install-smoke`** (fresh `windows-latest`): `installer/tests/install-smoke.ps1` installs the Server setup silently, checks both services, the ports, the ACLs, the firewall rule, `/health`, the first admin (`POST /api/setup/admin`), login, the rate reminder (its HKLM Run start, the status without a login, Keep same rate, `Gym.Admin.exe --rate-reminder --check` before and after), a `pg_dump` backup, "Back up now" through the API (file, ACL, `pg_restore --list`) and `restore-backup.ps1`; runs the setup again (upgrade: the reminder start is kept); runs the installed Admin app's `--self-test`; installs the Station setup with `/SERVERURL` (and checks that a bad URL is refused), checks the Visual C++ runtime step in its log (vc_redist ran with exit code 0, 1638 or 3010, or was skipped because the installed runtime is at least the bundled version) and the runtime in the registry, and checks the locked `%ProgramData%\TitanFit\local` folder (protected; only SYSTEM, Administrators, Interactive), runs the installed Reception and Cafeteria apps' `--self-test` (also the encrypted local database) and checks that `reception.db` and `cafeteria.db` exist without a plain SQLite header, with the folder's permissions, and the DPAPI key file; uninstalls both (services, rule and the reminder start gone, `%ProgramData%\TitanFit` kept); reinstalls the server only on the kept data (no reminder start without the Admin app).
- **Job `release`** (tags `v*` only, after both): creates the GitHub Release (or updates its files) with the two setups and `SHA256SUMS.txt`, using the workflow's own token (`contents: write` on this job only).
- **Outputs:**
  - Every run uploads the artifacts `titanfit-exes` (the 4 exes), `screenshots` (EN + AR PNG of every screen per app at the 4 test screens in both themes, with the manifests), `test-results` and `integration-test-results` (trx), `titanfit-installers` (the 2 setups + `SHA256SUMS.txt`) and `install-logs` (setup logs, server-setup.log, PostgreSQL log, events).
  - A `v*` tag also attaches the setups to a GitHub Release.
- **Database tests:** GitHub service containers work only on Linux runners. The `integration` job (`ubuntu-latest`, `postgres:17` service) runs `tests/Gym.IntegrationTests` (database + API tests, each test class on its own new database) and uploads `integration-test-results`. The Windows job runs only `tests/Gym.Tests`.
- **Migrations:** no .NET SDK is needed locally. Run the `ef-migration` workflow (Actions tab, input: migration name), download the `ef-migration` artifact and commit the files in `src/Gym.Infrastructure/Persistence/Migrations`. The integration tests fail if the model and the migrations differ.
- **Fetching the files back:**
  ```
  gh run download <run-id> -R mostafahasan1995/titanfit-gym
  gh release download v0.1.0 -R mostafahasan1995/titanfit-gym
  ```
- **Unsigned exes:** Windows SmartScreen shows a warning (More info → Run anyway). A code-signing certificate can be added later.

## Installers (step 2.5)

Two Inno Setup 6 setups, built in CI (job `installers`), x64, admin rights, English and Arabic wizard, TITANFIT images and icon rendered from `Gym.UI` (logo + Alexandria). Sources: `installer/server.iss`, `installer/station.iss`, `installer/common.iss`, `installer/scripts/*.ps1`.

**`TitanFit-Server-Setup-<version>.exe`** (admin PC, about 104 MB):
- Installs to `C:\Program Files\TitanFit`: `Server\Gym.Api.exe` + `appsettings.json`, `pgsql\` (PostgreSQL 17.12 from the EDB Windows x64 binaries zip: bin, lib, share, incl. `pg_dump.exe` / `pg_restore.exe`; no pgAdmin; the Visual C++ runtime DLLs are copied next to it), and optionally `Admin\Gym.Admin.exe` (component, on by default; Start menu + desktop shortcuts).
- **Exchange rate reminder** (with the Admin app): `HKLM\Software\Microsoft\Windows\CurrentVersion\Run`, value `TitanFitRateReminder` = `"C:\Program Files\TitanFit\Admin\Gym.Admin.exe" --rate-reminder`, so it starts at every logon for every user of the PC; an interactive install also starts it at once for the installing user (not a silent one). The upgrade (`-Action stop`) and the uninstall stop running reminders so the exe can be replaced or removed; the uninstall removes the value; a setup without the Admin app removes it.
- **Database (first install only):** `initdb` in `%ProgramData%\TitanFit\pgdata` (UTF8, built-in `C.UTF-8` locale, data checksums, scram-sha-256), `listen_addresses = 'localhost'`, **port 5433** (no clash with another PostgreSQL). Service **`TitanFitDatabase`** ("TitanFit Database (PostgreSQL 17)", NetworkService, automatic, restart on failure). A `titanfit` role owns the `titanfit` database. Both passwords are random (32 characters) and never leave the PC. The data folder is readable only by SYSTEM, Administrators and the database service.
- **Config:** `%ProgramData%\TitanFit\server.json` (connection string, data path) and `database-admin.json` (PostgreSQL superuser), both readable only by SYSTEM and Administrators. The `keys` folder (token signing key) and the `backups` folder (default target of the daily backup) are locked the same way. `Setup\restore-backup.ps1` restores a backup (see "Backups").
- **Server service:** **`TitanFitServer`** ("TitanFit Server", LocalSystem, automatic, depends on the database service, restarts after 5 s / 15 s / 60 s). Migrations run when it starts. The setup registers the `Gym.Api` event log source (Application log) for the server's warnings and errors; left to the service, creating it at the first logged error (EF's expected "no migrations table yet" on a fresh database) was once refused and that logging error stopped the server.
- **Firewall:** inbound TCP **5080**, remote address **LocalSubnet** only, **Private and Domain** profiles (rule `TitanFit-Server-TCP-5080`). The gym network of the server PC must be set to Private, or the stations cannot connect.
- **End of the wizard:** the setup waits (up to 3 minutes) until `http://localhost:5080/health` answers, then shows a **"First administrator"** page that calls `POST /api/setup/admin` (only while no admin exists; it can be skipped and comes back on the next run), then the server address for the stations (`http://<PC name>:5080`). If the server does not start, it says so and points to `%ProgramData%\TitanFit\logs\server-setup.log`.
- **Upgrade:** run the newer setup. It stops both services, replaces the files, keeps `server.json`, the database and the data, then starts the services (the server applies new migrations) and waits for `/health`. A different PostgreSQL major version is refused (needs a manual upgrade).
- **Uninstall:** stops and removes both services, the firewall rule and the reminder's logon start, removes the program files. It **keeps `%ProgramData%\TitanFit`** (database, photos, keys, settings, logs) and says so on the confirm screen. Installing again reuses that data (same logins).
- **Silent:** `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART [/COMPONENTS="server"] [/LOG=file]`. Exit code 20 = files installed but the server did not start. Log: `%ProgramData%\TitanFit\logs\server-setup.log` (never contains a password).

**`TitanFit-Station-Setup-<version>.exe`** (reception and cafeteria PCs, about 167 MB: all three apps and the Visual C++ redistributable are inside, only the chosen apps are installed):
- Components: Reception, Cafeteria, Admin (none preselected; at least one). Each goes to `C:\Program Files\TitanFit\<App>\` with Start menu + desktop shortcuts.
- **Visual C++ runtime (Reception camera):** for OpenCV, as a safety net (older OpenCvSharp builds needed the Microsoft Visual C++ v14, 2015-2022 and later, x64 runtime; the current one does not import it). With the Reception app chosen, the setup reads `HKLM\SOFTWARE\Microsoft\VisualStudio\14.0\VC\Runtimes\x64` (32-bit view, where the redistributable registers it, and the 64-bit view): `Installed` = 1 and the version from `Major`.`Minor`.`Bld`.`Rbld` (or `Version`). Missing or older than the bundled `vc_redist.x64.exe`: it runs `vc_redist.x64.exe /install /quiet /norestart` (log `%ProgramData%\TitanFit\logs\vc_redist-x64.log`). Exit codes 0, 1638 (a newer one is installed) and 3010 (installed, restart needed: the last page asks to restart Windows) are success; another code shows a warning, the apps stay installed, and a silent install ends with exit code 22. The setup log has one line per decision (`VC++ runtime x64: installed …, bundled …: up to date, step skipped.` or `…: running vc_redist.x64.exe …` and its exit code). The uninstaller leaves the runtime (other programs share it). The Cafeteria and Admin apps import no Visual C++ runtime (checked in CI, "Build and release"), so the Server setup does not install it (its PostgreSQL has the DLLs next to it).
- Asks for the server address (default `http://SERVER-PC:5080`, or the one already in `station.json`), checks the form (`http(s)://host[:port]`, no path) and tries `/health` (a server that does not answer only gives a warning).
- Writes `%ProgramData%\TitanFit\station.json`: `{ "serverUrl": "http://SERVER-PC:5080" }` (other fields in the file are kept). The server setup writes `http://localhost:5080` there for the Admin app if the file does not exist.
- With Reception or Cafeteria: creates `%ProgramData%\TitanFit\local` (the encrypted station databases and their DPAPI key) without inherited permissions: SYSTEM and Administrators full control, Interactive modify (`station-config.ps1 -LocalFolder`).
- Uninstall removes the apps and shortcuts and keeps `station.json` and `local\` (the station's data and its unsent work stay for the next install).
- **Silent:** `/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /COMPONENTS="reception,cafeteria" /SERVERURL=http://SERVER-PC:5080`. Exit code 1 = invalid `/SERVERURL`, 7 = no app chosen, 21 = `station.json` not written, 22 = the Visual C++ runtime could not be installed.

**Why the binaries zip and not the EDB installer:** the zip is checksum-pinned and unpacks to our own folder, port and service, so it cannot clash with another PostgreSQL on the PC, upgrades with our files, and keeps the setup small (no pgAdmin / StackBuilder, about 35 MB compressed instead of about 360 MB). The EDB installer would add its own uninstall entry, a default service on port 5432 and its own failure modes in unattended mode.

**Cutting a release:**
1. Set `<Version>` in `Directory.Build.props` (e.g. `0.2.0`), commit and push to `master`.
2. Tag that commit and push the tag: `git tag v0.2.0 && git push origin v0.2.0` (`v0.2.0-rc1` gives a pre-release).
3. The `build` workflow builds, tests, runs the install smoke test and creates the GitHub Release with both setups and `SHA256SUMS.txt`. Download: `gh release download v0.2.0 -R mostafahasan1995/titanfit-gym`.

## First install at the gym

**English**
1. **Server PC network = Private:** on the admin PC, Windows Settings > Network & internet > the gym network > Network profile type **Private**. Otherwise the stations cannot reach the server.
2. **Server setup:** run `TitanFit-Server-Setup-<version>.exe` on the admin PC, wait for the server to start, **create the first admin** on the "First administrator" page, and write down the server address it shows (`http://<PC name>:5080`).
3. **Backup folder:** plug in the external drive, open the Admin app > Backups, choose a folder on that drive (e.g. `E:\TitanFit-Backups`), then "Back up now" once and check the file is there.
4. **Station setup on each PC:** on every reception and cafeteria PC run `TitanFit-Station-Setup-<version>.exe`, choose the apps and enter **the server address** from step 2. With the Reception app it also installs the Microsoft Visual C++ runtime for the camera; restart Windows if it asks.
5. **SmartScreen:** "Windows protected your PC" appears because the setups are not code-signed yet: click **More info > Run anyway**.
6. **Test the hardware:** Reception: the camera picture, a member QR on a phone at check-in, the ID scanner in the New member scan box. Cafeteria: a product barcode on the Sell screen, Receipts > Test print on the receipt printer. If the camera says "Camera not available", run the Reception self-test (see "App foundation", Self-test mode) and send its lines.

**بالعربية**
1. **شبكة جهاز الخادم = خاصة (Private):** على جهاز الإدارة: إعدادات Windows > الشبكة والإنترنت > شبكة النادي > نوع ملف تعريف الشبكة **خاص**. بدون ذلك لا تصل المحطات إلى الخادم.
2. **إعداد الخادم:** شغّل `TitanFit-Server-Setup-<version>.exe` على جهاز الإدارة، انتظر حتى يعمل الخادم، **أنشئ المدير الأول** في صفحة "المدير الأول"، واكتب عنوان الخادم الظاهر (`http://<اسم الجهاز>:5080`).
3. **مجلد النسخ الاحتياطي:** صِل القرص الخارجي، افتح تطبيق الإدارة > النسخ الاحتياطي، اختر مجلدًا على هذا القرص (مثل `E:\TitanFit-Backups`)، ثم "نسخ احتياطي الآن" مرة واحدة وتأكد من وجود الملف.
4. **إعداد المحطة على كل جهاز:** على كل جهاز استقبال وكافتيريا شغّل `TitanFit-Station-Setup-<version>.exe`، اختر التطبيقات وأدخل **عنوان الخادم** من الخطوة 2. مع تطبيق الاستقبال يثبّت أيضًا مكتبة Microsoft Visual C++ اللازمة للكاميرا؛ أعد تشغيل Windows إذا طلب ذلك.
5. **SmartScreen:** تظهر رسالة "Windows protected your PC" لأن ملفات الإعداد غير موقّعة بعد: اضغط **More info ثم Run anyway**.
6. **اختبار الأجهزة:** الاستقبال: صورة الكاميرا، رمز QR لعضو على الهاتف في "تسجيل الحضور"، قارئ الهوية في خانة المسح في صفحة "مشترك جديد". الكافتيريا: باركود منتج في شاشة البيع، و"الإيصالات > طباعة تجريبية" على طابعة الإيصالات. إذا ظهرت "الكاميرا غير متاحة" شغّل الفحص الذاتي لتطبيق الاستقبال (`--self-test`) وأرسل الأسطر الناتجة.

## Steps

1. **Design mockups.** ✅ Done.
2. **Core**, in small parts, each with tests and real test output:
   1. Solution skeleton (all projects, empty TITANFIT windows) + build workflow → first exes from Actions. ✅ Done: `TitanFit.slnx`, `GET /health` + 3 tests, `Gym.UI` theme (Deep Teal, fonts, logo, shared app shell with EN / عربي), 3 WPF shells, CI with exes and EN/AR screenshots.
   2. Domain: subscription dates and `GetStatus` + unit tests. ✅ Done.
   3. Database: EF Core model + first migration + PostgreSQL integration tests. ✅ Done.
   4. API: endpoints, SignalR hub, staff login with roles + tests. ✅ Done (see "API overview"). CI: 165 unit tests (Windows job) and 49 PostgreSQL/API integration tests (Linux job).
   5. Installers (Inno Setup) in CI + GitHub Release on tags. ✅ Done (see "Installers"): server and station setups, install smoke test on a Windows runner.
3. **Reception app.** ✅ Done (see "Reception app"): QR check-in with the webcam, USB scanner and member number; new member with ID scan, photo, plan and QR (copy, save, print); search, details and renew; private trainers. The ID barcode parser waits for a real scan (open item 1).
4. **Cafeteria app:** cashier screen, stock, low-stock warnings, receipts, shift close. ✅ Done (see "Cafeteria app").
6. **Money in US dollars + daily exchange rate** (owner, 2026-11-28). ✅ Done (see "Money and the exchange rate").
7. **Input currency, Keep same rate, 11:00 reminder** (owner, 2026-12-01). ✅ Done on branch `currency-mode` (see "Money and the exchange rate"): Admin > Settings > Currency & rate (the Exchange rate page is gone), prices in Syrian pounds or US dollars with automatic conversion and a preview, reports across a switch, no banner on the stations, `Gym.Admin.exe --rate-reminder` from the Server setup.
8. **Local-first stations** (owner, 2026-12-01). ✅ Done on branch `local-first` (see "Local-first storage and sync").
9. **Repeat check-ins** (owner, 2026-12-02). ✅ Done on branch `repeat-checkin` (see "Business rules", check-in): warn only, the orange card and Repeat mark, the 2-minute same entry, people counted.
5. **Admin app and deployment:**
   - Dashboard, management screens, reports, backups. ✅ Done (see "Admin app" and "Backups").
   - Final installers and release v0.1.0 (Visual C++ runtime for the camera, `--self-test` in the three apps, checked by the install smoke test). ✅ Done.
   - On-site hardware test. Waiting (on site, "First install at the gym").

## Data model (as built in step 2.3)

PostgreSQL, snake_case names, money in US dollars (`numeric(14,2)`, since migration `UsdAndExchangeRates`; before: whole SYP `bigint`), timestamps in UTC, days as `date` (the server's local time zone decides "today").

- `members`: id (uuid), member_no (unique, from the sequence `member_numbers`; shown as #00412), type (Regular / PrivateTrainer), first name, father's name, surname, mother's name, birth date, birth place, national_no (unique when present), phone (stored without spaces), notes, photo_file, qr_code (unique, random `TF1-` + 24 characters), private_trainer_id (→ members, nullable), search_name (normalized names), created/updated at.
- `plans`: months, price, price_currency (Usd / Syp), active.
- `subscriptions`: member, kind (Membership / PrivateTraining), plan (null for the private service), months, start_date, end_date (inclusive), price_paid (in price_currency), price_currency (Usd / Syp: the input currency then), currency (paid in: Usd / Syp), paid_amount (in that currency), exchange_rate (SYP for $1, nullable; none for a price in pounds), created_by (→ staff), created_at.
- `check_ins`: member (null when the code matched nobody), at, station, method (QrCode / MemberNo), scanned_value, result (Active / ExpiringSoon / Expired / NoSubscription / UnknownMember), days left / overdue, staff. The repeat mark is not a column: it is computed from the member's admitted rows of the day (see "Business rules").
- `staff`: full name, phone, type (Admin / Reception / Cashier / ClubTrainer), active, username (unique, optional), password_hash (ASP.NET Identity PBKDF2), role (optional), security_stamp, created_at, last_login_at.
- `staff_ratings`: staff, year, month (unique per staff and month), stars (1-5), note, rated_by, created/updated at.
- `product_categories`: name EN/AR, sort order, active (seeded: Drinks, Shakes, Snacks, Supplements).
- `products`: name EN/AR, category, barcode (unique when present), price, price_currency (Usd / Syp), min_stock, active.
- `stock_movements`: product, quantity (+/−), type (StockIn / Sale / Adjustment), sale, note, staff, at. Current stock = sum.
- `sales` + `sale_lines`: number (receipt, from the sequence `sale_numbers`), station, cashier, shift, at, total (in price_currency), price_currency, currency (paid in), paid_amount (in that currency), exchange_rate, cash_received (in that currency); product, quantity, unit price, line total (in the sale's price_currency).
- `shifts`: cashier, station, opened_at, closed_at, opening_cash, closing_cash, cash_currency (Usd / Syp; an open shift's opening cash is converted at a switch), note. One open shift per cashier (partial unique index).
- `settings`: one row: expiring_soon_days (3), private_training_monthly_fee ($25, in input_currency), syp_rounding_step (1), input_currency (Usd).
- `exchange_rates`: date (local day), syp_per_usd (> 0), entered_by (→ staff), entered_at, kept ("Keep same rate"). The newest row is the rate in use.
- `currency_changes`: from_currency, to_currency, syp_per_usd (> 0, the conversion rate), changed_by (→ staff), changed_at, plans_converted, products_converted.
- **Sync (migration `LocalFirstSync`):** every synced table (`staff`, `settings`, `exchange_rates`, `currency_changes`, `plans`, `members`, `subscriptions`, `check_ins`, `product_categories`, `products`, `shifts`, `sales`, `sale_lines`, `stock_movements`) has `row_version` (bigint, indexed; a trigger sets it from the sequence `sync_versions` on every insert and update; a delete writes `sync_tombstones`). `sales.local_number` (the station's receipt number). Server only: `sync_operations` (each station operation once: id, kind, scope, station, staff, made at, received, offline, status, error, result, payload without photo bytes, attempts), `sync_alerts` (kind, station, operation, member, product, staff, code, detail, resolved), `member_changes` (member, operation, station, staff, edited / recorded at, outcome, values, previous, row version after), `sync_tombstones`, `sync_meta` (one row: the database epoch). The station databases hold the same synced tables with the same columns (see "Local-first storage and sync").
- Check constraints guard months ≥ 1, end after start, prices ≥ 0, stars 1-5, sale quantity > 0.
- **Biometrics (later):** not built. A separate `member_biometrics` table (member, device, template reference) and a new check-in method (`Fingerprint`, `Face`) will be added; nothing in the model blocks it.
- First migration: `InitialCreate`. The API applies migrations at start and adds the default plans and categories once. There is no built-in password: the first admin is created through the first-run setup.

## Incoming requirements (from the owner)

Answers received during step 2.1. Private trainers, staff types and ratings are built in the data model and the API (steps 2.2 to 2.4); the screens come with the apps. Biometrics are not built yet (room left in the model).

- **Private trainer:**
  - Not staff. A private trainer is a member (player) who pays the normal member subscription.
  - If he trains clients at the gym, he also pays a "private training service" subscription.
  - That fee is one fixed amount, set in the system settings, the same for all private trainers.
  - His clients are linked to him in the system. Each client is a normal member with their own subscription.
- **Staff types:** Club trainer (a gym employee), Reception, Cashier, Admin.
  - Club trainers appear in the Staff section.
  - Club trainers get a monthly rating from management: 1 to 5 stars plus a note, with history.
- **Biometric identification:**
  - Start with a USB fingerprint reader at reception (e.g. ZKTeco ZK9500; confirm the model before coding).
  - QR stays as the fallback.
  - Face recognition later, through a door terminal.

## Open items

1. **Syrian ID barcode:** what it actually holds is still unknown. The Reception app ships a tolerant placeholder parser (`TolerantIdCardParser`, see "Reception app") and every field can be typed. The owner scans one ID into Notepad and sends the text (digits may be masked); then the parser gets the real layout and a test. Also check how the scanner types the Arabic names (keyboard layout or Alt codes).
2. **Receipt printer model:** still unknown. The Cafeteria app prints through any Windows driver for now (80 mm layout, see "Cafeteria app"). With the model: test width, cut and paper feed on site, and decide on ESC/POS (raw printing, cash drawer kick, logo).
3. **Touchscreens:** not bought yet. The UI already uses touch-size targets.
4. **Webcams:** buy autofocus models; fixed-focus ones struggle with a QR on a phone screen. Decide one or two per reception PC; a second keeps check-in running during registration.
5. ~~**Early renewal**~~ decided: the new period starts the day after the old end date (see "Business rules").
6. **Expiring threshold:** 3 days, a setting the admin can change (`PUT /api/settings`).
7. **Arabic digits:** 0-9 now. It can be switched to ٠-٩.
8. **Backup target:** which external drive (letter and folder). Until it is set on the Backups page, the daily backup goes to `%ProgramData%\TitanFit\backups` on the same disk as the database, which does not survive a disk failure. Best: a USB drive that stays connected, plus a second copy taken home now and then.
9. **Repo is public:** the owner is considering making it private.
10. **Fingerprint reader model:** confirm before coding (e.g. ZKTeco ZK9500).
11. **Negative stock:** refused for now (see "Business rules"). The owner can ask to allow selling with a warning instead.
12. **HTTPS on the LAN:** still plain HTTP: the API listens on `http://0.0.0.0:5080`, and the firewall rule lets only the local subnet in (Private and Domain networks). Logins and data cross the gym LAN unencrypted. HTTPS (a local certificate the stations trust, installed by the setups) comes later.
13. **Barcode scanner on site:** check that it is in USB keyboard mode with Enter after the code, and that it types fast enough for the Sell screen (at most 60 ms between characters; otherwise change `BarcodeWedge.DefaultMaxGapMs`). Also check the barcodes on the real products.
14. **Reception hardware on site:** check with the real webcam and phones how far and how fast the QR reads (screen brightness, autofocus), that the camera opens on the reception PCs, and that the USB scanner is in keyboard mode with Enter after the code. The Visual C++ 2015-2022 x64 runtime should not be the cause any more: the current OpenCV library does not import it (CI), and the Station setup installs it with the Reception app anyway (CI proves the install step and the self-tests on a runner, not on a clean PC). If the card says "Camera not available", run `Gym.Reception.exe --self-test`: a FAIL on "OpenCV native library" names the DLL or error; all PASS points to the camera itself (driver, in use by another program, Windows camera privacy setting). OpenCvSharpExtern.dll imports Media Foundation (`MF.dll`, `MFPlat.dll`, `MFReadWrite.dll`, CI list): on a Windows "N" edition without the Media Feature Pack it cannot load, so use normal (non-N) Windows on the reception PCs or install that pack.
15. **Admin app gaps (owner decides):** plans have no name of their own (they are shown by their months, "3 months"; names need a database change); members cannot be deactivated or deleted (no API, and no refunds by design); product categories are seeded and not edited in the Admin app (the API can); there is no "gym name on receipts" setting yet.
16. ~~**Theme**~~ decided 2026-12-01: both themes, Deep Teal by default, a switch per PC (see "Themes").
17. **Local-first, on site:** test with the real network: pull the server PC's cable during work, check the banner, the waiting count, the offline receipts, then the sync and the admin alerts. Station clocks should be right (an edit's time decides which one wins; a clock ahead of the server is not trusted).
18. **Local-first limits (owner decides):** a new or edited cafeteria item, the admin's pages, closing a shift and changing a password need the server. A station PC replaced or reinstalled from scratch loads everything again at its first online login (its unsent work is in its database file: keep `%ProgramData%\TitanFit\local` when moving a PC). The DPAPI key is tied to the PC: a database file copied to another PC cannot be opened (by design).
19. ~~**Repeat check-ins the same day**~~ decided 2026-12-02: warn only, never block (see "Business rules", check-in): recorded and marked repeat, the orange card with today's earlier times, a 2-minute double scan is the same entry, "check-ins today" counts people. A limit to entries per day, or a block, would be a new owner decision.

## Working rules

- Owner, 2026-11-26: execute all steps without stopping; report at milestones. Steps stay small, each with tests.
- Write tests with new code. Run them and show the real output before calling anything done.
- Commit messages in English. No AI attribution lines.
