# Support, in the app: plan (2026-12-01)

Move support from the app off Zendesk and onto tickets and chat that live in Puttr itself. Zendesk stays for email to info@puttr.co. A Player asks the Caddie; when the Caddie hands off, a person answers in the same thread, in the app. Admins work the queue from a new Support tab. The app reports bad hole reads and Bluetooth failures on its own, and a Player's Shopify orders show on their admin page. No code yet; this is the approach to agree on first. Mockups: [mockups.html](mockups.html).

## Decisions (Matt, 2026-12-01)

1. **The Caddie is always first.** Help has no "Message the team" that skips it. A person joins when the Caddie hands off or the Player asks the Caddie for one.
2. **Zendesk stays.** It carries on as the email desk for info@puttr.co, and builds that cannot show a ticket keep handing off to it as they do today.
3. **Every admin is pushed** on a new ticket. Matt is the only one today.
4. **No reply time is promised.** The hand-off card says "as soon as possible".
5. **Coaches' questions come into the same queue,** marked Coach.
6. **Flags are for admins only.** The app never writes to a Player first; admins follow up on flags themselves.

7. **Puttr 2 only.** The old app is not changed: its Caddie hand-off and camera check stay on Zendesk. Every admin sees every ticket; assignment says who is on it and hides nothing.

## What exists today

**Three roads into Zendesk, all answered by email:**

| Road | Where | What it sends |
| --- | --- | --- |
| Caddie hand-off | puttr-ai `src/v2/caddieChat.js`: the model calls the `escalate_to_human` tool, `openTicket` posts to Zendesk | Subject "Caddie Request", the reason and the last question only. The Player sees an ordinary Caddie reply saying the team will email |
| Camera check, "Send to support" | puttr-api `POST /green/supportTicket` (`src/green.js`), called by Puttr 2 `Settings.cs` and the old app's `BleStatus.js` | The camera still, firmware, wifi name and the cam-analyzer's findings |
| `POST /profile/feedback` | puttr-api `src/profile.js` `submitFeedback` | No live caller in either app. The route has no sign-in check and builds its INSERT by joining strings |

- Caddie history is already kept on the server: Mongo `caddie_conversations` in puttr-ai, one document a conversation with `turns[]`. It already understands a `human_agent` turn when replaying; nothing writes one yet. The apps keep the thread only in memory, so leaving the screen loses it.
- Puttr 2's `ChatThread` (Chat.cs) is a finished chat component: bubbles, Sending / Sent / Not sent, typing indicator, composer over the keyboard.
- Admin (Puttr 2 `Admin.cs`, the old app's `components/admin`): four tabs (Games, Sessions, Coaches, Juniors) in a fixed row that does not scroll. A Player's page is fed by `GET /admin/user/overview/:userId`, about 40 queries each wrapped so a failure empties one block only.
- Push: `common.sendPush(userId, title, body, data)` with a `messageType` the app routes on, plus a row in the `messages` inbox that drives the bell badge. Admins are `profile.isAdmin = 1`.
- Shopify: `src/shopify.js` talks to the Admin GraphQL API and can find an order by number. Orders are not stored. A Player is tied to an order only if they typed its number to activate Club (`profile.shopifyOrderNumber`, `shopifyCustomerId`). No Shopify webhooks.
- **Nothing reports Bluetooth failures.** Puttr 2 logs `hole_warning_shown` and `connect_gate_shown` to `puttr_logs.events`; the old app logs nothing. Every saved putt carries `holeBounds` `[x, y, d]`, so bad hole reads can be found in putts already saved. Firmware version reaches the server only with a camera check.
- The API has no websockets. The only socket server is the multiplayer relay, which has no sign-in and one instance.

## The shape of it

**A ticket is a conversation with a person in it.** It lives in puttr-api (MySQL), keyed to the Player. The Caddie conversation stays where it is in puttr-ai; on hand-off the ticket takes a copy of the turns so the admin reads the whole story and the Player's thread carries on unbroken.

**One thread, two speakers.** Until hand-off the app talks to `/v2/caddie/chat` as now. The hand-off reply carries a `ticketId`; from then on the same screen sends to and reads from the ticket. While a ticket is open the Caddie is silent in that thread, so a Player never gets an AI answer and a person's answer to the same message. Once solved, a new question starts with the Caddie again; a reply in the old thread reopens it.

**Delivery is push plus a short poll, no sockets.** A new message sends a push and an inbox row. While a thread is open on screen the app asks for new messages every 4 seconds, and the lists refresh on a push and on coming to the front. That is one cheap indexed query and needs no new infrastructure. If chat volume ever makes it worth it, the same routes can sit behind a socket later.

**Statuses, in plain words:** `open` (needs a reply from us), `waiting` (we replied, the Player's turn), `solved`. A Player message on a `waiting` or `solved` ticket makes it `open` again. A `waiting` ticket with no answer for 7 days is solved automatically with a line saying so.

## Data model

```sql
CREATE TABLE IF NOT EXISTS support_tickets (
  id INT AUTO_INCREMENT PRIMARY KEY,
  userId VARCHAR(100) NOT NULL,
  status ENUM('open','waiting','solved') NOT NULL DEFAULT 'open',
  assigneeId VARCHAR(100) NULL,               -- admin uid, NULL = unassigned
  subject VARCHAR(200) NOT NULL,              -- written by the Caddie at hand-off, editable by an admin
  category ENUM('connect','hole','camera','membership','order','account','coaching','other') NOT NULL DEFAULT 'other',
  source ENUM('caddie','hole_warning','connect_card','camera_check','admin') NOT NULL,
  isCoach TINYINT NOT NULL DEFAULT 0,          -- the asker is a Coach; shown as a Coach mark in the queue
  caddieConversationId VARCHAR(40) NULL,
  context TEXT NULL,                          -- JSON taken at open: app, phone, firmware, flags, order number
  lastMessageAt DATETIME NOT NULL,
  lastMessagePreview VARCHAR(160) NULL,
  playerUnread INT NOT NULL DEFAULT 0,
  adminUnread INT NOT NULL DEFAULT 0,
  firstReplyAt DATETIME NULL,
  solvedAt DATETIME NULL,
  solvedAnswer ENUM('yes','no') NULL,         -- "Did that fix it?"
  rating TINYINT NULL,
  created_at DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
  INDEX idx_user (userId, lastMessageAt),
  INDEX idx_queue (status, lastMessageAt),
  INDEX idx_assignee (assigneeId, status)
);

CREATE TABLE IF NOT EXISTS support_messages (
  id INT AUTO_INCREMENT PRIMARY KEY,
  ticketId INT NOT NULL,
  sender ENUM('player','admin','caddie','system') NOT NULL,
  senderId VARCHAR(100) NULL,
  kind ENUM('text','image','camera_check','request','note','event') NOT NULL DEFAULT 'text',
  body TEXT NULL,
  data TEXT NULL,                             -- JSON: image url, analyzer findings, request type and state
  created_at DATETIME(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
  INDEX idx_ticket (ticketId, id)
);

CREATE TABLE IF NOT EXISTS support_saved_replies (
  id INT AUTO_INCREMENT PRIMARY KEY, title VARCHAR(80) NOT NULL, body TEXT NOT NULL, created_at DATETIME DEFAULT CURRENT_TIMESTAMP
);
```

- `kind = 'note'` is an admin-only note. The Player routes filter it out in SQL, never in the app.
- `kind = 'request'` is a card with a button in the Player's thread (first use: "Send camera check"). `data.state` goes from `asked` to `done`.
- `kind = 'event'` is a small centred line: handed off, taken by Matt, solved, reopened.
- Reads straight after a write go to the primary, not the replica (the replica lags a moment and the sender would not see their own message).
- Images go to the `profile.puttr.co` bucket under `support/<ticketId>/`, the same upload the camera check uses.

## API (puttr-api, JSON only)

Player, signed in:

| Route | Does |
| --- | --- |
| `GET /support/tickets` | The Player's conversations, newest first, with unread counts |
| `POST /support/tickets` | Opens one directly (from the hole warning or connect card), with a first message and the app's context |
| `GET /support/ticket/:id?after=<messageId>` | The thread, or only what is new since `after` (the poll). Marks it read |
| `POST /support/ticket/:id/message` | Text, or an image upload |
| `POST /support/ticket/:id/cameraCheck` | The camera still for an open request. Replaces `/green/supportTicket`; runs the same analyzer and stores findings in `data` for admins |
| `POST /support/ticket/:id/feedback` | "Did that fix it?" and the stars |

Admin (`authenticateFBToken` + `requireAdmin`):

| Route | Does |
| --- | --- |
| `GET /admin/support/tickets?view=open\|mine\|waiting\|solved` | The queue, with each Player's name, flags and the count for the tab badge |
| `GET /admin/support/ticket/:id` | Thread with notes, context, the Caddie turns |
| `POST /admin/support/ticket/:id/message` | Reply, note, or request. A reply to an unassigned ticket assigns it to the sender and sets `waiting` |
| `POST /admin/support/ticket/:id/assign` · `/status` | Assign to any admin or nobody; solve or reopen |
| `POST /admin/support/tickets` | Start a conversation with a Player from their page |
| `GET /admin/support/admins` · `GET/POST /admin/support/savedReplies` | Who can be assigned; the saved replies |
| `GET /admin/user/orders/:userId` · `POST /admin/user/:userId/linkOrder` | Shopify orders (below) |

Service to service: `POST /support/internal/handoff` with a shared secret, called by puttr-ai when the Caddie escalates. Body: Player uid, conversation id, reason, a one-line subject and category from the model, and the turns. Returns `ticketId`. If the conversation already has an open ticket it adds to that one.

Kid profiles cannot chat today and stay that way; the owner's account handles support.

## The Caddie's side (puttr-ai)

- `escalate_to_human` keeps its trigger list, and gains `subject` and `category` so the ticket is filed without anyone typing. It calls the hand-off route in place of Zendesk and stores `ticketId` on the conversation.
- The response gains `ticketId`. The prompt's "we'll email you within 24 hours" line becomes "the team will reply here in the app".
- **New: the Caddie is given what the app knows** before it answers: the health summary below (bad hole reads this week, Bluetooth failures, firmware behind). It can then start from the right fix and hand off sooner when the usual steps have already failed.
- `GET /v2/caddie/conversations/:id` so a Caddie thread survives leaving the screen. The store already holds it.

## Notifications

To admins:
- A new ticket, and any Player message on an unassigned ticket: push to every admin. `messageType: 'SUPPORT_ADMIN'`, opens the ticket.
- A Player message on an assigned ticket: push to the assignee only. If it sits unanswered for 30 minutes, everyone else is pushed once ("Sam Rivera is still waiting").
- The Support tab carries the count needing a reply. The Admin link on Profile carries the same count, so an admin sees it without opening Admin.
- Follow-up messages inside 2 minutes are folded into one push so a Player typing five short lines is one buzz.

To Players:
- An admin reply: push "Puttr Support" with the start of the message, `messageType: 'SUPPORT'`, opens the thread. An inbox row too, so the bell and the app badge count it.
- Support pushes ignore the practice / competition / offers switches. They are answers the Player asked for.
- **No email from the app's tickets, with one safety net:** if a reply is unread after 24 hours and the Player has push turned off or no token, one email says "You have a reply from Puttr Support, open the app to read it". It carries no thread and takes no reply.

## Puttr 2: the Player's side

Mockup screens 1 to 8.

- **Help page** (`HelpScreen`), opened from Settings "Need help?", the Improve tab's Chat button and the PIN dialog. Lists the Player's conversations with a "New reply" pill, then Ask the Caddie as the page's main button and the only way to start (no route round the Caddie), then Setup guide and Camera check. A Player with no conversations goes straight to the Caddie as today.
- **Thread** (`SupportThreadScreen`, built on `ChatThread`): the Caddie turns, the hand-off card saying what was shared and that a person will reply here as soon as possible (no time is promised), then people. Adds to `ChatThread`: a named speaker line ("MATT · PUTTR SUPPORT"), image bubbles in a window, event lines, request cards, the solved card. Header reads CADDIE before hand-off and SUPPORT with OPEN or SOLVED after.
- **Attach a photo** from the composer once a ticket is open.
- **Camera check moves into the thread.** Settings keeps the preview; "Send to support" opens or adds to a ticket in place of the Zendesk call and the "we'll be in touch by email" toast.
- **Message support from the problem itself:** the Hole Calibration Error block and the "Puttr not connected" card get a secondary Message support button. It opens a ticket with the reading attached.
- **Push routing and badges:** `SUPPORT` opens the thread; the Settings row and Help rows show an unread dot.
- New components to add to design-guidelines.md before building: speaker line, request card, event line, image bubble. Everything else is an existing piece.

## Puttr 2: the admin's side

Mockup screens A to D.

- **Tabs scroll sideways.** `Adm.Scopes` goes into a horizontal scroll; Support leads, then Games, Sessions, Coaches, Juniors. Support carries a red count. The selected tab scrolls into view.
- **Support tab:** views Needs reply / Mine / Waiting / Solved. A row is the Player (with a Coach mark when they are one), the last message, how long they have waited, who has it, and any flag (Bad hole read ×4, Bluetooth failed ×6, an order in transit). Oldest waiting first.
- **Ticket page:** a context strip (Club or not, phone, app version, firmware, flags) that opens the Player's page; the thread with the Caddie turns folded under "Caddie handed off · 6 messages above"; a composer that switches between Reply, Note, Saved replies and Ask camera check; Assign and Solve. The analyzer's findings show under a camera check for admins only.
- **Player page gains three blocks:** Puttr health, Orders, Support (their tickets, and Message this Player).
- Works on the Mac build as is, which is the comfortable place to answer a queue from. A web version of the queue on app.puttr.co is a later option, on the same routes.

## Puttr health: what the app reports by itself

The app sends events to the existing `/events` pipeline (`puttr_logs.events`); no new endpoint.

| Event | When | Carries |
| --- | --- | --- |
| `puttr_connected` | Each successful connect | firmware, link (Bluetooth or wifi), seconds it took, hole `[x, y, d]`, whether the hole was read or assumed |
| `puttr_connect_failed` | A scan that finds nothing for 30 s with the connect sheet or gate open; a connect or service error; Bluetooth off or permission refused | reason (`not_found`, `connect_error`, `bluetooth_off`, `no_permission`, `dropped`), error text, tries so far |
| `hole_warning_shown` | Already sent | add the reading `[x, y, d]` and firmware |
| `puttr_dropped` | A disconnect in the middle of a game | game, seconds in |

Sent at most once a minute per kind so a retry loop cannot flood the log. Not sent in the editor or with fixtures, as with the other analytics.

`/admin/user/overview/:userId` gains a `health` block, each part wrapped like the others:

- Last connect, link, firmware against the latest in `firmware_version`.
- Failed connects in 7 and 30 days, by reason, and the last one.
- Bad hole reads in 7 and 30 days, the last reading, and the share of this month's saved putts whose `holeBounds` sit outside the window (x 270 to 370, y 30 to 170, d 80 to 130). The putts give history for every Player from day one, before any new event exists.
- The last camera check and what the analyzer found.

**Flags** are worked out from that block by one function, `support.flags(userId)`, so the queue, the ticket and the Player page agree:

| Flag | Rule to start with |
| --- | --- |
| Bad hole read | 3 or more warnings in 7 days, or over 10% of the last 100 putts out of the window |
| Bluetooth failed | 3 or more failures in 7 days with no successful connect since |
| Firmware behind | Not the latest version |
| Never connected | An account older than 3 days with a Puttr order and no connect |

**Flags show to admins only** (Matt, 2026-12-01): on the queue, the ticket and the Player's page. The app does not message a Player because a flag is on; an admin follows up by hand, with Message this Player. No automatic messages are planned.

The old app is left as it is, so its Players have no Bluetooth events; their saved putts still show bad hole reads.

## Orders from Shopify

- **Finding a Player's orders,** in this order: the customer id saved at Club activation; the order number saved there; a Shopify customer search by the account email; any order an admin has linked by hand. Results are merged and de-duplicated.
- **Linking by hand** matters because of gifts and Apple's hidden emails: an admin types an order number, the API checks it exists and saves it in a new table `profile_orders (userId, shopifyOrderId, orderNumber, linkedBy, created_at)`.
- **Read live, kept briefly.** `GET /admin/user/orders/:userId` asks Shopify each time and keeps the answer for 5 minutes. No copy of orders in our database and no webhooks to look after.
- **Shown:** number, date, items, total, paid or refunded, shipped or not, carrier, tracking link, delivery date, ship-to town, the email it was bought under, and whether that order activated Club (from `membership_activations`). Buttons: Tracking, open in Shopify.
- A ticket's row and context strip show the newest order when it is not delivered yet, since "where is my order" is the commonest question.
- **To check before building:** the Shopify app's access. It needs to read customers and orders, and read *all* orders, since Shopify only returns the last 60 days without that. Today's code only looks orders up by number.
- Later, on the same block: make a UPS return label (the `operations/ups-returns` tool, moved behind an admin route), refund. Not in this plan.

## Zendesk afterwards

Zendesk is not retired. It stays as the email desk for info@puttr.co.

1. From the build that ships this, Puttr 2 sends nothing to Zendesk: the Caddie hand-off and the camera check open tickets in the app.
2. **Older builds** (Puttr 2 before this one, and the old app) cannot show a ticket, so they keep today's path unchanged. The Caddie request says whether the app can show one (`supportsTickets: true`); without it puttr-ai opens the Zendesk ticket as now and the reply goes by email. `/green/supportTicket` stays for them too.
3. So for a while there are two queues: the app's and Zendesk's. The share in Zendesk falls as Players update.
4. Housekeeping, since the Zendesk code stays: its token is written into `src/zendesk.js` and `src/profile.js` and should move to an environment setting; `POST /profile/feedback` has no sign-in check and an INSERT built from strings, and nothing calls it, so it should go.

## Build order

**Status, 2026-12-01: step 6 is done and live (API `cleanup-20261201`; roll back to `orders-20261201`). All six steps are built.** The Zendesk email and token moved from `src/zendesk.js` and `src/profile.js` into `app.yaml` (`ZENDESK_EMAIL`, `ZENDESK_API_TOKEN`); the helper sends nothing when they are unset. `POST /profile/feedback/` and `profile.submitFeedback` are removed (Matt: "remove it"): in 30 days of production logs it had six calls, all from a Node script on 2026-11-10 and none from a phone. An app build old enough to still use it for feedback or for Puttr Club activation by order number now gets a 404. The token is still in git history (`src/zendesk.js` is committed), so it should be replaced in Zendesk and the new one put in `app.yaml` and puttr-ai's `.env`.

**Status, 2026-12-01: step 5 is written and live in production (API `orders-20261201`, the `profile_orders` table created; roll back to `health-20261201`), and in `Builds/iOS` and the Mac app as rebuilt after it.** API: `docs/migrations/2026-12-01-profile-orders.sql`, `src/supportOrdersRules.js` (5 tests) and `src/supportOrders.js`: `GET /admin/user/orders/:userId`, `linkOrder`, `unlinkOrder`, and the newest order still on its way on a ticket's first read (`order`). The Shopify app already has `read_customers` and `read_all_orders` (orders back to January 2024 are readable), so nothing needed changing there. Checked against the real store: one Player's orders found by customer id, email and Club activation in 0.4 s. Admin: the Orders block on a Player (`AdminSupport.Orders`, `-app2Open adminorders`), an order's details with Tracking and Open in Shopify, Link an order, and "ORDER #8140 · NOT SHIPPED" on a ticket's facts. Differences from the plan: turning Club on fulfils its line in Shopify with no parcel, so a fulfilment only counts as a shipment when something in it ships (without that, a third of October's orders read "in transit" for ever); an order shipped over 21 days ago that the carrier never marked delivered reads "Shipped Oct 5", not "In transit"; the queue's rows do not show an order (it would be a Shopify call a row), only the ticket does. On staging Shopify is blocked, so there the routes were only checked for who may call them and for a bad order number.

**Status, 2026-12-01: step 4 is written; live in production the same evening (API `health-20261201`, puttr-ai `health-20261201`; roll back to `support-20261201` on each), and in `Builds/iOS` and the Mac app as rebuilt after it.** App: `PuttrHealth.cs` reports `puttr_connected`, `puttr_connect_failed` and `puttr_dropped` (a failure only while the connect card or the not-connected card is up, at most one a minute), and `hole_warning_shown` now carries the reading and firmware. API: `src/supportHealthRules.js` (the rules, 8 tests) and `src/supportHealth.js` (the reading); `/admin/user/overview` gains `health`, the queue and a ticket gain `flags`, and `GET /support/internal/health/:userId` gives puttr-ai a few plain sentences. puttr-ai: the Caddie is told those sentences on a conversation's first turn and keeps them with the conversation. Admin: the Puttr health block on a Player (flags, the hole reading drawn over its window, the rows) and flags on queue rows and the ticket's facts. Checked on staging with a real account's putts (6,757 putts in 30 days, 20 with the hole out of place, no flag: right). Differences from the plan: "Never connected" needs an order number on the profile and no putt ever (`ownsPuttr` is 1 for everyone, so it says nothing); a Player whose app does not report yet shows "Not reported by their app yet", not zeros; the old app was not given the events.

**Production, 2026-12-01:** the migration is run and the API is live as version `support-20261201` (the tree differed from the live version only by the support files). Roll back with traffic to `20261130t150025`. Later the same day: `cron.yaml` deployed (the 15-minute sweep runs), and puttr-ai is live as `support-20261201` with `PUTTR_API_URL` and `SUPPORT_HANDOFF_SECRET` in its `.env` (roll back with traffic to `20261102t161456`; that deploy also carried two older local changes: Kid tokens refused, and the unused `mysql` package dropped). A real hand-off through it opened ticket 1 in production from the test account tiger@puttr.co. `Builds/iOS` is exported at 3.0.0 (32) and `Builds/Puttr.app` rebuilt, both with steps 2 and 3.

**Status, 2026-12-01: step 3 is written, checked on the Mac build with made-up answers only.** `AdminSupport.cs` (the queue, `AdminTicketScreen`, a Player's Support block with Message this Player), Admin's tabs scroll sideways with Support first and its count, the Admin tab reads "Admin (3)", a `SUPPORT_ADMIN` push opens its ticket. 421 tests, none failing; screens in `docs/support/check/` (`-app2Open admin | adminticket | adminuser`). Differences from the plan: the Caddie's turns are shown in full, not folded; Assign and Solve are chips in the tools row, not two buttons. Not done: never run against the real API from the app; the Assign, Saved replies and Message sheets were not opened in a check; flags on rows are step 4 and orders step 5.

**Status, 2026-12-01: step 2 is written, checked on the Mac build with made-up answers only.** `Support.cs` (Help, the thread, `Support.Open` / `FromProblem` / `Context`), `ChatThread` gained speaker lines, event lines, cards and pictures, the Caddie sends `supportsTickets` and gives its place to the thread on a hand-off, the camera check goes into a conversation, "Message support" is on the hole warning and the not-connected card, a `SUPPORT` push opens its thread, and "Need help?" carries an unread dot. 414 tests, none failing; screens in `docs/support/check/`. `-app2Open help | support | supportsolved`, and `-app2Handoff -app2Open caddie` for the hand-off. Not done: never run against the real API from the app, not seen on a phone, photo and camera-check sending not exercised (no photo library or Puttr on the Mac build). Until production has step 1, a build with this in it behaves as before: "Need help?" opens the Caddie, hand-offs go to Zendesk, and the two "Message support" buttons say they could not reach Puttr Support.

**Status, 2026-12-01: step 1 is written, not deployed.** puttr-api: `docs/migrations/2026-12-01-support-tickets.sql`, `src/support.js`, `src/supportRules.js` (13 tests pass), routes in `app.js`, `/support/` closed to Kid profiles, the sweep in `cron.yaml`. puttr-ai: `src/v2/caddieChat.js` hands off to the API when the app sends `supportsTickets: true`, else Zendesk as before. Before it works anywhere: run the migration, set `SUPPORT_HANDOFF_SECRET` in both services and `PUTTR_API_URL` in puttr-ai, deploy the API then puttr-ai. On staging 2026-12-01 (version `support`, not promoted; migration run there): a 39-check walk of the whole flow passed with a Player and an admin account. Not checked there, because staging blocks outbound calls and has no cron: push delivery, photo and camera-check uploads, the 15-minute sweep. Production has neither the migration nor the code. Differences from the plan above: a Player's message route is `/support/ticket/:id/message` with an optional `file`; `GET /admin/support/user/:userId` lists a Player's tickets; the Shopify order routes are step 5.

| Step | What | Rough size |
| --- | --- | --- |
| 1 | API: tables, Player and admin routes, pushes, hand-off route; puttr-ai switched to it behind a flag | 3 to 4 days |
| 2 | Puttr 2 Player side: Help, thread, hand-off, photo, camera check in thread, push routing, badges | 3 to 4 days |
| 3 | Puttr 2 admin: scrolling tabs, Support tab, ticket page, notes, assign, saved replies | 3 to 4 days |
| 4 | Health: events in the app, the `health` block and flags, the Caddie given the summary | 2 to 3 days |
| 5 | Orders: Shopify access check, routes, the Orders block, link by hand | 2 days |
| 6 | Older builds kept on the Zendesk path (the `supportsTickets` switch), token moved to a setting, `/profile/feedback` removed | 1 day |

Steps 1 to 3 are the replacement and ship together. 4 and 5 stand alone and can go in either order after. Each step is tested on the staging API (`puttr-api-test`) with two accounts, one admin and one Player, before prod.

## Open questions

None. Ready to build from step 1.

## After step 6: app feedback in admin (2026-12-01)

Matt: star ratings and feedback should come into admin, so we can answer somebody or follow up.

- Support's queue has a fourth chip, **Feedback**: every answer to the app's feedback card from the last 90 days (Mongo `app_feedback`), newest first, with the rating, the words, what it was about, and the phone and app version.
- One **needs a look** when it has words or three stars or fewer. Those carry the dot and make the chip's count. The Support badge is still Needs reply only.
- A tap opens it. **Reply** starts a conversation in the Player's app (a ticket, source `admin`, subject "Your feedback") that opens with "Rated Puttr 2 of 5 after On Fire" and their own words, then the reply; they get the usual push. **Mark done** takes it off the count. Feedback sent signed out, or from a Kid profile, cannot be answered.
- The email to info@puttr.co for every answer is unchanged. No push to admins for feedback.
- API: `GET /admin/support/tickets?view=feedback`, `POST /admin/support/feedback/:id/reply`, `POST /admin/support/feedback/:id/done`; `counts.feedback` on every queue read. No migration.
- Built and tested; Mac build has it. API not deployed, so the chip is empty against production until it is.
