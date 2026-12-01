# Localization plan: French, Spanish, German, Korean, Japanese

Written 2026-12-01 from a review of puttr-app-2, puttr-api and puttr-ai. Nothing has been built. Counts are from scripted scans of the source and are approximate (within about 15 percent).

## Summary

- The app has no language support today. Every word is written in English inside the C# source, and about a fifth of the lines that show text build a sentence by joining pieces with `+`. That joining is the main cost: word order differs in every target language, so each joined sentence has to become one whole sentence with slots.
- The work splits cleanly in two. **Phase 0** makes the app translatable and is the same size whether you ship one language or five. After it, each language is mostly translation, review and a screenshot walk.
- French, Spanish and German need no new font. Korean and Japanese do, plus a few design-rule exceptions (no capitals, no italics).
- Voice is in better shape than text: almost every recording is already fetched from the CDN by name rather than bundled, so a language is a new folder and a manifest. The open matter is creative (what a "Scottish caddie" is in Japanese), not technical.
- Order recommended: Phase 0, then French as the pilot that proves the whole pipeline, then Spanish and German together, then Korean and Japanese together.

## What the review found

### Text in the app

| Area | Unique strings | Words | Notes |
|---|---|---|---|
| App screens (`Assets/PuttrApp/Scripts`, about 150 files) | ~4,200 | ~19,500 | Tabs, pages, sheets, rule games, coaching, lessons, League, Tracks, quests |
| Arcade games and in-game HUD (`Assets/PuttrArcade/Scripts`) | ~1,000 to 1,300 | ~5,000 | How to play, banners, calls, scoreboards. The scan also catches 3D object names, so the true figure is at the low end |
| Admin and fixtures (`Admin*.cs`, `Fixtures.cs`) | ~270 | ~2,300 | Recommend leaving in English |
| **To translate** | **~5,000** | **~25,000** | |

Patterns that need code changes, not just translation:

| Pattern | Count | Why it matters |
|---|---|---|
| Lines joining text with `+` | ~1,150 | `"Putt " + n + " of " + total + " recorded"` cannot be reordered by a translator |
| Sentence fragments (start or end with a space) | ~1,000 | Same problem seen from the other side |
| English plurals (`n == 1 ? " putt" : " putts"`) | ~140 | French treats 0 as singular; Korean and Japanese have no plural |
| `ToUpperInvariant` on display text | ~170 | Fine for French, Spanish, German. Does nothing for Korean and Japanese |
| Dates written as `MMM d` with the invariant culture | ~80 | Always "Nov 16", in every language |
| Units in text (`ft` ~100, `°` ~57, `in.` ~22, `yd` ~14) | ~200 | See question 1 |
| English ordinals (`1st`, `2nd`), one helper in `LeagueNight.cs` | 1 helper | Needs a per-language form |
| No-wrap rules in the style sheets | 137 | German runs about 30 percent longer than English |

There is no string interpolation (`$"..."`) anywhere and no existing locale code. The only place the device language is read is `Analytics.cs`, which already sends `locale` with every event. So `puttr_logs` can tell you today which languages your current Players' devices are set to, which is worth a query before fixing the order of languages.

### How text reaches the screen

Three separate renderers, all using the same four Montserrat files in `Assets/PuttrArcade/Resources/PuttrArcade/Fonts`:

1. **UI Toolkit** for every app screen. Nearly all text passes through a handful of helpers in `Ui.cs` (`Text`, `Title`, `Caps`, `Num`, `Button`, `Section`, `Header`). No UXML; screens are built in C#.
2. **Legacy uGUI `Text`** for the in-game HUD (`Hud.cs`, about 2,400 lines, fixed pixel positions).
3. **3D `TextMesh`** on scoreboards and signs inside game scenes (about 30 scene and mode files).

Native text outside Unity: five iOS permission prompts set at build time (`IosPermissions.cs`, `IosAgora.cs`, `IosSignIn.cs`), a few sign-in and purchase error strings in the iOS plugins, and the "Putt n of 6 recorded" note drawn natively during capture.

### A bug that exists today

50 of 77 number-parsing calls and about 70 of 160 number-formatting calls do not name a culture. Unity follows the device's region, so on a phone set to German or French, `3.5` is written `3,5` and `double.TryParse("3.5")` fails. Most of the risky ones are display only, but a few read values (for example the lesson price field in `CoachDesk.cs:1291`). This affects Players in Europe now, before any translation, and should be fixed first.

### Voice

| Surface | Clips | Where it lives | Language-ready? |
|---|---|---|---|
| Announcer packs: English (77), Scottish caddie (113), Metal (92) | 282 | CDN `games/commentary/`, hash table in `GameVoice.cs` | Path has no language part; table is compiled in |
| Major League commentator (`ml_*`) | 121 | Bundled, `Resources/PuttrArcade/Audio/Voice` | Bundled, so a language adds to app size |
| Arcade distance and tee calls (10 games, 10 to 12 each) | 118 | Bundled, same folder | Same |
| Tracks booth, two voices | 174 lines + 27 shot calls | CDN `games/tracks/audio/v5/`, table in `TracksVoice.cs` | Same as announcer packs |
| AI coach (Maya, Theo, Riley, Jax): setup, framing, per-putt feedback, coached review | Unbounded | Streamed from `ai.puttr.co/coach-tts`, cached on the device by voice and text | Text comes from the app and from the coach AI; the cache already separates languages because the text differs |
| Sound effects and music (about 630 files, 480 MB) | n/a | Bundled | No words; nothing to do |

The English and Metal packs are human recordings. They cannot be extended to another language without new voice talent or an AI voice.

### Server

See "Server-side text" below.

## Recommended approach

### 1. A small in-house translation layer, English text as the key

Add one class, `L`, and wrap every display string:

```csharp
Ui.Button(L.T("Save test putts"), Save)
L.T("Putt {0} of {1} recorded", n, total)
L.N("{0} putt", "{0} putts", count)          // plural by language rule
L.T("Open", "tournament status")              // context when one English word has two meanings
```

- One JSON catalog per language in `Resources/PuttrApp/Lang/`, also fetchable from the CDN so a wording fix does not need an app release.
- English source text is the key. A string with no translation shows in English, so a half-finished language never shows a blank or a code.
- A Python extractor in `Tools/` (same style as `Tools/design/uss_tokens.py`) pulls every `L.T` call into a catalog template and reports strings added, changed or orphaned since the last translation.
- A unit test fails when a shipped language is missing a string, the way `BrandTests` guards terminology now.

I recommend this over Unity's Localization package. That package is built around UXML bindings, GameObject components and Addressables; this app builds every screen in code, loads from `Resources`, and has none of the three. The package would add a dependency and an asset pipeline to solve problems the app does not have.

### 2. Dates, numbers, units and plurals through `L`

`L.Date`, `L.Number`, `L.Feet`, `L.Ordinal`, each aware of the language. The existing helpers (`ProfileScreen.Day`, `Coaching.Date`, `Ago.Words`, `Chat.When`, `LeagueNight.Ordinal`, `RuleGames.Ft`) are rewritten once to call them, and everything else that parses or formats a number for storage or the API is pinned to the invariant culture.

### 3. Language choice

Follow the device language by default, with a Language row in Settings that overrides it. Send the choice to the API as an `Accept-Language` header from the one place every request passes through (`Api.Send`) and store it on the user row so pushes and emails can use it.

### 4. A pseudo-language for testing

A built-in fake language (`-app2Lang xx`) that lengthens every string by 40 percent and brackets it, like `[Šàvé téšt pûttš ···]`. Any text on screen without brackets has not been wrapped; any bracket cut off is a layout that will break in German. Combined with the existing page walk (about 110 `-app2Open` keys on the Mac build) this gives a contact sheet per language with no translator involved, and it is the acceptance test for Phase 0.

### 5. Fonts

- **French, Spanish, German:** Montserrat already carries the accented letters, `ß`, `¿`, `¡` and guillemets. To confirm against the bundled files in Phase 0 (one script).
- **Korean, Japanese:** add Noto Sans KR and Noto Sans JP in Bold and Regular as fallback fonts behind Montserrat, so Latin text and numerals keep the brand look. Subset to the characters in the catalogs plus the standard everyday sets (about 2,350 Hangul syllables, about 3,000 kanji), which brings each file to roughly 1 to 2 MB.
- On iOS, Android, tvOS and macOS, Unity falls back to system fonts for anything outside the subset (Player names, chat). The Samsung and web TV builds are WebGL and have no system fonts, so those need the wider subset bundled or fetched. This needs a short spike across all three renderers before Korean and Japanese are committed to; do it during Phase 0 so there are no surprises later.
- Design-guideline exceptions to add to `docs/design-guidelines.md` for Korean and Japanese: no forced capitals, no synthetic italic on titles and buttons (a slanted Hangul or kanji title looks broken), letter spacing 0 on labels.

### 6. Game names stay in English

Dead Weight, Send It, Putt Ball, Tracks, League Night and the rest are product names. Recommend keeping them in English in every language (with a katakana or Hangul reading only if a reviewer says a name is unreadable), and translating descriptions, rules and calls. This also keeps leaderboards, support and marketing consistent.

## Voice plan

Three tiers, in the order they matter to a Player:

1. **Instructions (must be in the Player's language).** Distance and tee calls, whose turn, "call your shot", camera framing, 3D session setup. About 30 distinct lines per voice. Without these the game is harder to play.
2. **AI coach lines.** The spoken text is ordinary app text (translated through the catalog) or comes from the coach AI, then goes to `coach-tts`. Needed: the coach AI told to answer in the Player's language, and a listening test of each of the four coach voices in each language. The voices were designed in English and may carry an accent; if a persona sounds wrong in a language, design a native voice for that persona and map it per language in `Coaches.All`.
3. **Colour commentary.** Made, miss, streak, start, game over, Tracks booth, Major League. About 600 English takes. These are jokes and idioms ("Can of corn", "They saw that") and do not survive literal translation.

Recommendations:

- **Write commentary fresh per language, do not translate it.** A native writer (or Claude with a native reviewer) writes a smaller pool per language: about 10 made, 10 miss, 5 start, 5 streak, 4 game over, plus the instruction lines. Roughly 60 clips per announcer instead of 100.
- **One announcer per language at launch**, an ElevenLabs voice that is native to that language, used wherever English uses the announcer, the caddie or Metal. Add a second character later if the language earns it.
- **Tracks booth and Major League:** ship the instruction calls in every language at launch; commentary pools follow as a second pass per language. Until then the booth is quiet in that language rather than English (see question 3).
- **Delivery:** add a language part to the CDN paths (`games/commentary/{lang}/`, `games/tracks/audio/v5/{lang}/`) and replace the hash tables compiled into `GameVoice.cs` and `TracksVoice.cs` with a small manifest per language fetched from the CDN. A new language or a re-recorded line then needs no app build. Move the bundled Major League and arcade calls to the same CDN scheme so five languages do not add five copies to the app.
- **Cost:** about 15,000 to 20,000 ElevenLabs characters per language for the first pass, inside the current monthly allowance. The existing generator scripts (`generateMajorLeagueVO.js`, `genCoachIntros.mjs`, `generate-tracks-audio-v5.js`) already take a line list and a voice; they gain a language argument.
- Confirm that `eleven_v4` and `eleven_v4_turbo` handle all five languages well, numbers especially ("eleven feet, three degrees left"), before recording anything. The audit in `docs/voice-over-audit.md` already notes that v4 misread short numeric lines at some settings in English.

## Server-side text

Reviewed by a scan of puttr-api and puttr-ai source; nothing was queried in production, so row counts are inferred from migrations and seed files.

### What the server sends in English

| Content | Where | Size | Notes |
|---|---|---|---|
| Push notifications | `common.sendPush`, about 62 call sites in 20 files plus `notify()` helpers in lessons, junior, coach applications | ~80 templates | Bodies are joined with `+` around names, scores, ordinals and money, the same problem as the app. `localPush.js` only handles timing |
| Inbox rows | `messages.body`, written at 17 sites | ~17 templates | Stored as English fragments ("started following you"). Existing history stays English unless the app renders from `messageData.type` instead |
| Error messages shown to Players | `error:` / `message:` in JSON replies | ~110 prose sentences (another ~160 are codes and are fine) | Concentrated in lessons, junior, TV, league |
| Games catalog | `games.title, description, rules` | 43 published games | Also holds Players' custom games and auto-generated tournament rounds, which are not translated |
| Video lessons | `lessons` table | ~47 rows | Titles and descriptions only; the videos themselves are English speech (question 8) |
| Quests, achievements, challenges, monthly tournaments | their tables | 18 quests, dozens of achievements, 39 challenges a year, 1 tournament a month | Formulaic and short |
| XP ranks, rules and award labels | `xpRules.js`, duplicated in the app's `Xp.cs` | ~35 strings | Award labels are stored in `xp_events.label` at write time, so history is English |
| League teams | `leagueTeams.js` | 6 teams | Names stay; mottos translate |
| Coach Academy | `coach_academy.json` | 341 strings, ~22,000 characters | Coach side (question 5) |
| AI coach | puttr-ai: persona prompts, analyze, chat, narrate, diagnose, debrief, prescribe; fault labels in `kb/fault-ontology.json` (25 faults); templates in `puttRecord.js` and `coachProfile.js` | n/a | No language handling anywhere. `/coach-tts` takes text and a voice, no language |
| Recap reels | League weekly and season, tournament: fixed templates in `league.js` and `tournaments.js`, on-screen words in 44 Remotion files | ~30 spoken lines, plus labels | One video is rendered per week and shared by everyone |
| Emails | SendGrid templates and code-built coach, junior, club and account emails | ~20 | Flow copy for marketing emails lives in Klaviyo |

### Things found that change the plan

- **No language is stored for any user.** The app would send it two ways: `Accept-Language` on every request, and a `language` column on `profile` (for pushes and emails, which happen when the app is not asking for anything).
- **puttr-app-2 never reports the device's time zone.** Only the old app calls `/profile/saveDevice`. So local-hour pushes for Players on the new app fall back to hometown or UTC today. Fix it in the same change that sends the language.
- **An old, half-built game translation path exists**: `GET /games/...?language=xx` reading a `games_translations` table, with a machine-translate script hardcoded to Japanese (last touched May 2024). It drops any game without a translation from the catalog, and it puts the `language` value straight into SQL, which is an injection hole on a public route. Recommend closing that hole now regardless of this project, then replacing the mechanism rather than reviving it.
- **English text used as a key.** Club activation matches on the feedback title `'Activate Puttr Club Membership'` (`profile.js:571`); the coach's lesson recommendations match game titles and English phrases in the coach's reply (`puttr-ai recommend.js`). Translating either without changing the match breaks the feature silently. Each needs a code or id to match on first.
- **English-only rules in the coach prompts** ("never use the word putting", dash bans) need a per-language equivalent written by the reviewer, not a translation.

### Recommended server approach

1. **Catalog content** (games, lessons, quests, achievements, challenges, tournaments, XP): one translations table keyed by (kind, id, field, language), joined with a fall-back to English so nothing ever disappears. The API returns text in the request's language. About 300 short strings in all, plus a few each month for new tournaments and challenges.
2. **Pushes, inbox, errors:** a server-side catalog in the same format as the app's, with whole-sentence templates and slots. Pushes are written in the receiving user's stored language. The inbox is rendered by the app from the message type and data, so it follows the reader's language and old rows can be shown correctly too. Errors move to codes, with the sentence in the app's catalog.
3. **AI coach:** pass the language on every puttr-ai request and add one instruction to the final persona block ("answer in French"); translate the fault labels and the fixed templates; make recommendations match on ids. Coach quality in each language needs a native golfer to read a few dozen real replies before launch.
4. **Recap reels:** leave in English at first. A per-language render multiplies video cost by the number of languages for a shared video. Revisit once a language has enough League players to justify it (question 9).
5. **Emails:** account and lifecycle emails follow the stored language once it exists; do them with each language's launch.

## Phases

### Phase 0: make the app translatable (no visible change in English)

1. Fix the culture bug: pin every stored or sent number to the invariant culture.
2. Build `L`, the catalog format, the extractor, the missing-string test and the pseudo-language.
3. Wrap every display string and rewrite the ~1,150 joined sentences as whole sentences with slots. This is the bulk of the work. It can be done the way the Broadcast migration was: one subagent per group of files, about a dozen groups, each verified by the pseudo-language walk. The 379 existing tests guard behaviour.
4. Dates, numbers, units, ordinals, plurals through `L`.
5. Language setting, `Accept-Language`, language and time zone stored on the user; server catalog, translations table with English fall-back, error codes, inbox rendered from message type; ids in place of the English-text keys.
6. Voice manifests and language paths on the CDN (English only at this point).
7. Font spike for Korean and Japanese on iOS, Android, tvOS, Fire TV and the Samsung build.
8. Glossary: about 150 Puttr and golf terms (putt, tee, pace, entry, rollout, PQS, Players, Coaches, make, miss, streak, League Night) with a fixed translation per language and notes. Golf vocabulary is partly borrowed English in French and almost wholly katakana in Japanese, so this needs a golfer, not a general translator.

Done when: the pseudo-language walk shows no unwrapped text and no clipped text on phone, tablet and TV sizes, and English is pixel-identical to today.

### Phase 1: French (pilot)

1. Translate the catalog with Claude using the glossary and a screenshot of each screen for context; a French-speaking golfer reviews in the running app, not in a spreadsheet.
2. Server content and pushes in French.
3. French announcer, instruction calls, coach voices checked.
4. Layout fixes from the French walk.
5. Store listings, screenshots and preview video in French.
6. Release to French-language devices behind the tester switch first, then to everyone.

French goes first because it exercises everything except new fonts, and it flushes out the process problems while only one language is in flight.

### Phase 2: Spanish and German

Same steps, in parallel. German is the layout stress test (longest words, compound nouns that will not wrap). Spanish needs a regional choice (question 2).

### Phase 3: Korean and Japanese

Fonts, the design-rule exceptions, family-name-first display where names are shown in full, politeness level decided once per language in the glossary (recommend polite, not casual, for coach and interface text), and text entry checked on every platform including the TV keyboard. Major League should land well here; baseball is the national sport in both.

### Ongoing

Every new feature adds strings. The extractor reports them, the test blocks a release that is missing translations for a shipped language, and a small batch goes for translation and review before each release. Budget for it, or releases slow down.

## Outside the app

Not in this plan's build scope, but each is visible to a Player who picks French:

- **Store listings:** App Store (iOS, tvOS, Mac), Google Play, Amazon, Samsung. About 700 words each in `StoreAssets/listing/`, plus screenshots and the preview reel, which are generated by scripts and can be re-run with a language argument.
- **Subscription names and descriptions** in App Store Connect and Play Console.
- **Terms and privacy policy.** Selling subscriptions to consumers in France, Germany, Korea and Japan in their language likely brings local consumer-law requirements. Worth a conversation with a lawyer before Phase 1 ships.
- **Emails** (Klaviyo welcome and activation flows), **support** (Zendesk replies, Camera Check), **puttr.co and the Shopify store**, the **quick-start card in the box**, and **app.puttr.co** share pages.
- **Coach side:** lessons, certification and the Coach Academy curriculum. A French Player booking an English-speaking Coach is a product question as much as a translation one (question 5).

## Rough size and cost

| Item | Size |
|---|---|
| Phase 0 engineering | The large one. Roughly 5,000 strings across 200 files; several weeks elapsed with subagents doing the wrapping and you reviewing walks |
| Per language, app text | ~25,000 words. Claude translation is effectively free; native golfer review roughly $750 to $2,000 per language at typical review rates, or $2,500 to $5,000 if you want full professional translation instead |
| Per language, voice | ~60 to 150 clips, inside the current ElevenLabs allowance; a native listener for an hour or two |
| Per language, layout fixes | Small for French and Spanish, moderate for German, moderate for Korean and Japanese |
| Per release afterwards | A few dozen new strings times five languages |

These are estimates to size the decision, not quotes.

## Risks

- **Quality of game humour.** The app's voice is dry and specific ("A firm putt slides straight past him"). A flat translation loses the product's character. Mitigation: native golfer reviewers, in-app review, and fresh writing for commentary.
- **Layout in German and on the TV HUD.** `Hud.cs` uses fixed pixel positions. Mitigation: the pseudo-language walk in Phase 0.
- **Release drag.** Five languages make every copy change five times slower unless the fall-back-to-English rule is accepted for a release or two.
- **Half-translated experience.** App in French, emails and support in English. Decide per language what "launched" means (question 6).
- **Samsung and web TV builds** for Korean and Japanese: no system fonts, limited memory.

## Questions for Matt

1. **Units.** The mat is marked in feet. Keep feet and inches everywhere in every language (my recommendation, since the call "seven feet" has to match what is printed on the mat), or show metres and centimetres in metric countries? Tracks yardages are a separate case and could go to metres more easily.
2. **Which French and which Spanish?** France or Canada first for French; Spain or Latin America (or neutral) for Spanish. It changes vocabulary, the announcer's accent and the store territories.
3. **Voice ambition at launch.** One native AI announcer per language with instruction calls and a small commentary pool (my recommendation), or all three characters plus Tracks and Major League commentary on day one? And where a clip does not exist in a language yet: silence, or the English clip?
4. **Who reviews?** Do you have a golfer who is a native speaker for each language (a Coach, a partner, a distributor), or should the plan assume paid reviewers?
5. **Coach side.** Translate the Coach tools, certification and Academy now, or keep Coaching English-only at first and translate only what a Player sees?
6. **What does "launched in French" mean?** App only, or app plus store listing, emails, support and website? This sets the real cost per language.
7. **Admin, Event and Venue host screens.** I have assumed Admin stays English and the host screens are translated. Correct?
8. **Video lessons.** The ~47 Improve lessons are filmed in English. Subtitles (cheap), AI dubbing (moderate, quality varies), or leave them English with translated titles?
9. **Recap reels.** English only at first, as recommended above, or is a French League Night recap part of the pitch?
10. **Why these five, in this order?** If it is driven by distributor or retail deals with dates, tell me the dates and I will fit the phases to them. If it is open, the `locale` field already in the analytics events will show where current demand is.
