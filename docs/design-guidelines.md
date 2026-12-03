# Puttr 2 design guidelines: Broadcast

Decided by Matt on 2026-11-24. Every new screen, component and feature in puttr-app-2 is built to these rules. The review that led here and the mockups are in [design-guidelines/index.html](design-guidelines/index.html) (Proposal A).

Status (2026-11-24): every page follows these rules: the four tabs, every pushed page, sheets and the in-game panels (in-game keeps its layout; only colour, corners, type and buttons changed). Contact sheets of about 90 pages, before and after, are in `design-guidelines/check/`. Checked on the Mac build at phone size, plus one wide in-game screen; not yet seen on a device, a tablet or a TV. Backups from before the change: `Builds/pre-broadcast-2026-11-24.tgz` (before the tabs) and `Builds/pre-pages-2026-11-24.tgz` (before the pushed pages).

## The one idea

The interface is a sports broadcast graphic: flat, solid, sharp-cornered, with heavy italic numerals. 3D is the game, never the interface.

## 2D and 3D

1. No interface element has depth. No raised bottom edges, drop shadows, glows, gloss, sheen, scan lines, gradients or text shadows.
2. A 3D picture, live or baked, always sits in a rectangular **window** with a 1 px border.
3. Text never sits on a 3D picture. A window's title, tags and numbers go on a solid bar under it. One exception (Matt, 2026-11-25): on a tablet, Home's session card lays its title over the bottom left corner of its window.
4. In-game screens are the exception: the world is full screen and the HUD sits over it. They follow the game layout rules (tee top left, ideal putt top right, game centred), not these.
5. A Player-made tournament's cover is a GIF. In the lists it is a still in the poster's window; on the tournament's own page it moves (silent, looping) in the hero's window, with nothing written over it (Matt, 2026-11-26). It is the only moving picture in the interface that is not 3D.
6. No photographs and no hand-drawn illustration in the tabs. A picture is either a 3D window or a flat icon.
7. Card art (`Resources/PuttrApp/Cards`) is shot clean: no score, gauge or other in-game HUD in frame, subject centred, nothing important in the outer 8%.

## Colour

Solid colours only (the project is linear colour, so see-through colours blend too bright). Every colour comes from this list. No new greens.

| Token | Value | Use |
| --- | --- | --- |
| `base` | rgb(10, 12, 13) | Screen background |
| `surface` | rgb(21, 24, 27) | Cards, tiles, info bars, icon buttons |
| `surface-2` | rgb(34, 38, 42) | Secondary button, tracks, empty state of a meter |
| `surface-3` | rgb(48, 53, 58) | Hover and pressed state of `surface-2` |
| `line` | rgb(38, 42, 46) | 1 px borders and dividers |
| `text` | rgb(255, 255, 255) | Primary text and numerals |
| `text-soft` | rgb(196, 201, 205) | Running sentences under a title |
| `text-2` | rgb(139, 147, 153) | Secondary text, labels, tags, inactive tab |
| `brand` | rgb(45, 140, 60) | **Puttr green, the same as the Order Puttr button on puttr.co.** The main button and every green fill: progress, selected cells, avatar ground |
| `brand-hover` / `brand-press` | rgb(52, 158, 68) / rgb(36, 112, 48) | The main button's two other states |
| `bright` | rgb(122, 212, 70) | Green **text and icons** on a dark ground only (eyebrows, the section slash, the active tab, a best score), where brand green is too dim to read. Never a fill |
| `amber` | rgb(255, 179, 0) | Time running out, streaks |
| `red` | rgb(255, 82, 82) | Live, destructive actions, errors |
| `gold` | rgb(255, 210, 74) | A new personal best, trophies |

**Rank colours** (Matt, 2026-11-25): a Player's XP rank has one colour, and it is status, so it is the one place the palette grows. They are used only on the rank badge, the ring round an avatar, the left edge of the level card and the rank's name on the rank-up page. Never on a button, a bar, a chart or a section header.

| Rank | From level | Value | Text on it |
| --- | --- | --- | --- |
| Rookie | 1 | rgb(139, 147, 153) (`text-2`) | black |
| Dance Floor | 5 | rgb(45, 140, 60) (`brand`) | white |
| Weekender | 10 | rgb(0, 168, 150) | black |
| Scratch | 20 | rgb(86, 135, 255) | white |
| Club Champ | 50 | rgb(160, 110, 255) | white |
| State Am | 100 | rgb(232, 90, 170) | black |
| Tour | 150 | rgb(255, 122, 58) | black |
| Major | 250 | rgb(255, 255, 255) | black |
| Legend | 500 | rgb(255, 210, 74) (`gold`) | black |

Text on brand green is white. Colour carries meaning only. Amber, red and gold are never decoration. There are two greens and no others: brand for fills, bright for small text and icons.

## Type

Montserrat only. Six sizes: **44, 28, 20, 15, 13, 11**. The app ships Montserrat Bold, Medium and Regular; "Bold Italic" below is Bold with the italic style (`.ital`).

| Style | Face | Used for |
| --- | --- | --- |
| Title | Bold Italic, caps | Screen titles (28), hero titles (28), game names (20), main button label (16 is the one allowed extra size) |
| Numeral | Bold Italic | Every score and stat: 44 hero, 28 strip, 20 inline |
| Label | 700, caps, letter spacing 0.14 em | Section headers, eyebrows, chips, tags, stat captions, tab bar (11) |
| Body | 700 for names and row titles, 500 for sentences | 15, with 13 for secondary lines |

Sentence case in body text. Digits that line up use tabular figures.

## Space and shape

- Spacing steps: **4, 8, 12, 16, 24, 32**. Side margin 16. Gap between cards 12. Gap between sections 24. Padding inside a card 16.
- Corner radius: **4** on everything (cards, tiles, buttons, chips, inputs, avatars, sheets). A full circle only for status dots and the hole. Nothing else.
- Borders: 1 px `line` on cards and tiles. Dividers inside a card are 1 px `line`.
- Anything you tap is at least **44 x 44**.
- **On a computer** (the Mac app, Matt, 2026-12-01): a window wider than it is tall is the tablet layout on its side, a unit a point (`App.Desktop`), opened at 1280 x 800 the first time; a tall window is still the phone column. Whatever can be clicked dims to 86% under the pointer (`.desk .tappable:hover`); buttons keep their own hover fill. Escape, Cmd+[ and the mouse's back button go back (out of a text field, then the sheet, then the game, then the page); Cmd+1 to 4 are the tabs.

## Components

Each kind of content has one component, used on every tab. If a new feature needs something that is not here, add it to this file first.

**Header.** One row, 44 high, same on all four tabs. Left: the tab name in Title style (the logo on Home). Right: up to two actions, each an icon button or a status pill. Nothing overlaps it, no divider under it. Pushed pages use the same row with Back on the left. No line under a pushed page's header either (Matt, 2026-11-30); its content starts 12 below the header (`App.HeaderGap`, measured in `App.PinHeader`).

**Main button.** Brand green, 52 high, full width, white Title-style label, slanted ends (10 px parallelogram). **At most one per screen.** A screen with no single main action has none.

**Secondary button.** `surface-2`, 44 high, white Title-style label, same slanted shape. Destructive is the same button in `red`. Continue with Apple / Google is the same button in white with black words and the provider's mark before them (`Ui.Button(text, onTap, "btn btn-white", icon)`).

**Icon button.** 44 x 44, `surface`, radius 4, one 24 px stroke icon.

**Page foot.** A pushed page that scrolls and ends in buttons (Continue, Save, Create, Send, Start) keeps them fixed at the bottom of the screen: a `base` bar with a 1 px `line` on top, 12 above the buttons, 16 at the sides and the safe area under them, and the page scrolls behind it (Matt, 2026-11-26). Built with `Page.Foot(app, body, buttons...)` (Pages.cs); never a button left as the last thing in the scroll. The one-main-button rule is unchanged: a foot holds the page's main button, with at most a secondary beside or under it. A destructive button (Remove, Delete) stays in the page, not in the foot.

**Text link.** 13, `text-2`, used on the right of a section header ("See all").

**Section header.** A bright green slash, then the name in Label style: `/ LIVE NOW`. Optional text link on the right. One level only: no sub-headers that look the same as headers.

**Card.** `surface`, 1 px `line`, radius 4, padding 16. A card is for one object. Plain lists do not get a card per row.

**List row.** Avatar or icon square, title (15, 700), one secondary line (13, `text-2`), then a value, pill or chevron on the right. Rows in one group share a single bordered block with dividers.

**Game tile.** Art window on top (5:3, the card art), then a solid `surface` bar: game name in Title 20 on the left, "Best 57" in bright green numerals or "Not played" in `text-2` on the right, and under it the three tags as Label text joined with dots (`SOLO · STREAK · UNTIL YOU MISS`). No tags over the art, no raised edge. The small tile (Jump back in) is the same without tags.

**Session card.** Window on top, then eyebrow (Label, bright green), title (Title 28), one line of reason if needed, streak and progress on one row, main button. One design wherever a session is offered.

**Stat strip.** One bordered block, cells split by dividers, each a numeral over a Label caption. Not a tile per stat.

**Score block.** One 44 numeral with its Label caption, with supporting rows beside it (label left, numeral right).

**Chip.** Transparent, 1 px `line`, Label text, radius 4. On: white fill, black text. Two states, one style. No coloured chips. A chip that opens something, in a row of chips that only say something (LEADERBOARD after par and yards on a Tracks course), is `chip-tap`: the same size, `surface-2` fill, white Label text behind a 12 point icon.

**Status pill.** Small rectangle, Label text: red for live, amber for time left. A streak is amber text with the flame icon, no fill.

**Avatar.** Rounded square, radius 4. Letter avatars keep the brand-green hash colours.

**Progress.** A 4 px bar, `surface-2` track, brand fill. A week of days is seven of these with the day letter under each.

**Charts.** Solid bright green line, brand green bars, grid in `line`, labels in Label style. A filled area is one solid darker green, never a gradient. No glow.

**Achievements.** Flat crests: one glyph on a `surface` square. Earned in white or gold, locked in `text-2`. No gloss.

**Icons.** One stroke set, 2 px stroke, 24 px box. No filled colour tiles behind icons.

**Game over.** Every game ends on one page, `GameOver.Build(app, spec)` (GameOver.cs): the eyebrow, the score (or who won, with the standings), the personal best in gold when it was set, the game's own block and numbers, PQS, then Play again (the one main button), Review game and Exit, then a "See your analysis" list row when the game counted towards the Player's own putting, then the rating, then the putts. A phone scrolls it as one column. A wide screen never scrolls the page: the result, actions and rating are the left column and the putts scroll in their own column on the right. No game ends in a modal or on a page of its own design.

**Score bug.** The two Players of a Versus or random match over the game (`VersusHud`, VersusMatch.cs): one solid `surface` strip with a 1 px `line`, split in two, each half one Player: avatar (24), name in Label style, score as a 20 numeral, mirrored so the scores meet in the middle (Matt, 2026-12-03: the two Players and nothing else; no putt count, which the game's own putts strip already says, no gap, no "played first"). The other Player's score counts the same number of putts this Player has hit, and moves only when this Player putts; "–" when their round kept no putt-by-putt score, until the end. A line shows under the strip only when there is something to say: on the other Player's turn (below), and in the first round of a Versus match ("AVA PLAYS THESE PUTTS NEXT"). In a game with a panel of its own (a rule game, a round) it takes the place of that game's score bug, so the game has one bug and not two. Over an arcade game it sits top left beside the pause button, in the place of the game's logo and name, which are hidden for the match (the game's own HUD draws over the app's layer, so the two cannot share the place). It is the one in-game element that names another Player who is not in the room.

**Tape window.** Film of a Player (a Versus call-out, reply, or putt) is the second moving picture the interface allows, and it follows the window rule: the film sits in a bordered window, nothing is written over it, and its name goes on a solid bar under it ("CALL-OUT · TAP TO PLAY"). On the pages it is `VideoBox` in a `vs-tape` block and plays on a tap, with its sound. In a game it is the clip card (`VersusClipCard`): the other Player's putt in a window, then a `surface` bar with their name and putt number as a bright green eyebrow, what the putt was in Label style, and their score as a 20 numeral; it comes up over the game for the length of the clip and goes on a tap or when this Player putts. When the film ends, the putt's own path takes the window's place (Matt, 2026-11-30): the ball rolling the tracked path from above with the hole where it was (`PuttPathView`, as in a game's review); with no film it is shown at once, and a putt the camera did not track is shown on the mat in 3D instead. The other Player's avatar leads the card's bar, sits beside their name in the score bug (24) and heads the Versus block on the game over page (32). **The other Player's turn** (Matt, 2026-11-30): no film is shown in a game; the films are for the match's recap only. Once the distance and tee have been called, the other Player's putt is shown in 3D: in a game that shows the mat, their ball rolls on this Player's own mat and into their own hole (`Arcade.Ghost`), with nothing over the game; in a game that does not, the putt plays on a 3D mat in a tile in the bottom left of the game's picture, level with this Player's own camera tile in the bottom right, with their avatar and name on the bar under it (a tap skips it). While it is up the score bug's edge and slash go to the opponent colour and its line reads "ELDRICK'S PUTT 3" with "YOUR PUTT IS NEXT" on the right. The opponent colour is `Ui.Blue` rgb(86, 135, 255), the blue already used for a short pace read: it marks the other Player's ball, their path, the tile's edge and the bug's edge on their turn, and nothing else. The recorder (`VersusClipScreen`) shows the camera in the same window with a 4 px bar under it that fills in red while it records; Record is the page's main button, Stop is the destructive button, and nothing is sent until Send.

**The cut.** A finished Versus match played back (`VersusCutScreen`): a tape window with the putt's film (the other Player's reaction inset bottom right in its own small window while the challenger's putt plays; a putt with no film is shown in 3D on the mat in the same window), the bar under it with whose putt it is and what it was, the score bug, a row of ticks for the putts (brand green played, white now, `surface-2` to come; a tap jumps there), then the four calls as chips on the other Player's putts (Ice cold, Robbed, Lucky, Clutch: white when on). Back, Pause and Next are secondary buttons in the page foot; the page has no main button until the result, when Done is. The result is the last frame, in the window, and nowhere before it.

**Match cells.** Putt by putt for two Players, on the game over page and the Versus match page (`VersusTurn.Cells`): a row each, the name in Label style, then one 16 px cell a putt: brand green for a putt that scored, `surface-2` for one that did not, an outlined `surface` cell for a putt not played.

**Last putt (Practice).** Nothing comes up over the game after a practice putt (Matt, 2026-11-30). The putt's path stays on the mat in the practice world until the next putt, drawn bold as Center Cut draws it: bright green for a make, red for a miss (`FreePuttMode.HoldPath`). Its numbers lead the panel as the last putt card, under the tee: a Label line with the distance and break and the grade as a 20 numeral, then two `surface-2` stat blocks side by side, ENTRY (how it went in and the degrees off center, or the side it missed) and SPEED (the pace read and its 4 px bar).

**Rank badge.** `Xp.Badge(level)` (Xp.cs): a small rectangle in the rank's colour, radius 4, with the level on it in Numeral style (11; 15 on the big one). It follows a Player's name wherever the name is shown: Profile, another Player's profile, boards, the matchup, the feed. Where the avatar is shown too, `Xp.Ring(avatar, level)` puts a 2 px ring of the same colour round it. A badge never changes an order or a pairing.

**XP panel.** `Xp.Panel` on the game over page, after PQS and before the buttons: a `surface` block with "XP earned" as a bright green eyebrow and the total as a 28 numeral, one row for each award the game paid, the 4 px progress bar (brand green for what the Player had, white for what was just added), and under it the level and rank on the left and the XP to the next level on the right. Shown only to a signed-in Player for a saved game; never in host mode, for guests or for test putts. A tap opens the Levels sheet.

**Level card.** On Profile under the name, under a `/ LEVEL` section header whose link is "?": a card with a 4 px left edge in the rank's colour, the level as a 28 numeral with the rank's name, the XP in the level on the right, the 4 px bar, then the XP to the next level and the levels to the next rank. Home shows XP in one place only (Matt, 2026-11-25): the profile switch beside the greeting has a 2 px ring in the rank's colour round its avatar, and the rank's name in muted Label text under "Switch". A press there always opens the profile switch, never the Levels sheet. The card and the "?" open the Levels sheet.

**Levels sheet.** `LevelsScreen`: the one page that explains XP. The Player's level card, then `/ THE RANKS` as one block of nine rows (big badge, name, levels and XP to reach, a check on ranks passed, "You" on the current one), then `/ HOW TO EARN XP` as rows with the value on the right in Numeral style, grouped Every game, Every day and Once each, read from the API. Status only: a rank carries no perk.

**XP history.** `XpLogScreen`, opened from an "XP history" list row under the level card on the Levels sheet (Matt, 2026-11-26): how the Player earned their XP, newest first. A section header a day (Today, Yesterday, a weekday, then a date), and under it one block of list rows: the game's name (a Tracks round by its course), one secondary line with what it paid joined with dots ("Finished the game · 8 makes"), and the XP on the right as a 20 numeral with a plus. A game's row opens that game. Everything from before levels is a single row. No main button; "Load more" is a secondary at the end when there is more.

**Level up.** `LevelUpScreen`, a pushed page after game over when a game carries the Player over: "LEVEL UP" eyebrow, the level as the page's one oversize numeral (the only place a numeral is larger than 44), the rank's name, the levels to the next rank, and the Player's own row with ring and badge. At a new rank the rank's name leads, in its colour. Continue is the main button; See the levels is the secondary.

**Support thread.** A conversation with Puttr Support (`SupportThreadScreen`, Support.cs; Matt, 2026-12-01) is the chat thread with four more pieces, all built in `ChatThread`. Mockups: `docs/support/mockups.html`.
- *Speaker line.* Where a thread has more than one speaker on the other side, a Label line in `text-2` sits over the first bubble of each run, in line with the bubbles: `CADDIE`, `MATT · PUTTR SUPPORT` (`Theirs(text, at, who, face)`). The Caddie keeps its brand-green face; a person has their avatar.
- *Event line.* Something that happened, centred, 11, `text-2`, no bubble: "Matt took this ticket · 2:08 PM" (`Event`).
- *Thread card.* A card the width of the thread for anything that is not a message (`Card`): the hand-off note (a bright green eyebrow, one sentence, what was shared), a request with its button, "Did that fix it?" with Yes and Not yet as two secondary buttons and the five stars. A request's button ("Send camera check") is the thread's one main button; once answered the card says SENT in `text-2` and has no button.
- *Picture.* A photo or a camera check sits in a window, 220 wide at 4:3, with its name on a solid bar under it ("CAMERA CHECK · 2:14 PM"); nothing is written over it (`Picture`). A tap opens it full size.

The header says SUPPORT with OPEN or SOLVED on the right in Label style. The composer has a plus square before the field for a photo, on devices with a photo library. Help (`HelpScreen`) lists conversations as rows in one block: subject, one secondary line, and a white "NEW REPLY" chip (the chip's on state) or a chevron; its main button, in the page foot, is Ask the Caddie. An unread reply is an 8 px brand green status dot beside "Need help?".

**Support for admins.** Admin's tabs are filter chips in one row that scrolls sideways (`Adm.Strip`), Support first, so a new tab never wraps the row; the chosen chip is brought into view, and Support carries the number of tickets needing a reply on a small brand green count (the bell's). The Admin tab's name carries the same number, "Admin (3)", as Coach does for lessons. The queue is list rows: an 8 px brand green dot when unread, avatar, name, the last message and the subject, then the wait ("12m") over who has it. A ticket (`AdminTicketScreen`) is the Support thread seen from the other side: the team's messages on the right, the Player's and the Caddie's on the left under speaker lines. Over the thread sits one card of facts in Label style (Club, phone, app, firmware) with any trouble under it in amber ("HOLE OUT OF RANGE · X 432 Y 96 D 104"); a tap opens the Player. A note is a thread card with a 4 px amber left edge and "NOTE · ONLY ADMINS SEE THIS". Above the composer is one scrolling row of chips: Reply and Note (one is on: it says what the composer sends), then Saved replies, Ask camera check, Assign, and Solve or Reopen. The page has no main button; Send is its action. The queue's last chip is Feedback: what Players said on the feedback card, as the same list rows with the rating on the right in Label style ("2 OF 5": red for one or two, amber for three, faint otherwise) and the same dot on one still to look at (it has words, or three stars or fewer); its count is on the chip. A tap opens it in a modal: the words in full, a reply field whose Reply opens a conversation with the Player, Mark done, Open Player.

**Analytics for admins.** Admin's second chip (`AdminAnalytics`). A row of range chips (7 days, 30 days, 90 days, 1 year; 30 days is on to begin with), then two stat strips, "All time" and "Last 30 days", then one card a chart, two to a row when the page is wide. A value a day is a `TrendChart`: the Charts line with straight joints and no dots, four grid lines, about five dates, and under a mouse or a finger the nearest day marked and named in the corner in Label style. A ranking is rows of name, brand green bar and number. A value a month is brand green columns with the number over each and the month under it. A chart with nothing to show says so in its card.

**Tab bar.** Four tabs; an admin has a fifth, Admin, after Profile (a shield; Matt, 2026-12-01), which takes the place of the Admin button Profile's header had. Flat black, 1 px `line` on top. Active tab: bright green icon and label with a 2 px bright green bar above it.

## Motion and sound

Press: the control switches to its pressed colour for about 100 ms. No bounce, no scale. Page push 240 ms. No pulsing or shimmering decoration. The one exception is loading (Matt, 2026-11-24): placeholder blocks (`Skeleton.cs`) carry a single soft `surface-3` band that crosses the whole page left to right about every 1.6 s, because there it means "loading" and is not decoration. Every press of a main button has its sound. The loading spinner (the Puttr mark turning, `Spinner.cs`) is `text-soft` light grey, never green (Matt, 2026-11-30).

**Starting a game** (Matt, 2026-11-30): the page a game is started from stays up, with nothing on it to press, until the game is ready; then it fades out over the game in 250 ms and the camera glides from the page's backdrop to where play starts. While it waits, the main button is the loader: dimmed (`btn-off`) and reading "STARTING…". A start from a page with no Start button of its own gets the spinner in the middle if the wait is more than 0.4 s. The full-screen Puttr logo and bar is the app's launch only: it is never shown again once the app is up. Built in `GameBridge.StartWhenReady`, `App.EnterGame(panel, fade)` and `App.GameFade`.

## Content rules

- Never show the same information twice on one screen.
- Home owns Today's session, as the session card. The card shows the session in 3D in a window (Matt, 2026-11-24): the mat, a green circle on every spot it is putted from with the count beside each (×3), and one ball that putts from each spot in turn (Matt, 2026-11-25: no balls waiting on the spots). The counts are the scene's own labels; the card's words stay outside the window.
- Once today's session is done, Home's card has no main button: Practice again and See your analysis are both secondary.
- **Improve leads with 3D stroke sessions**: filming a session is the thing we most want Players doing, so it is the first block and holds the tab's one main button, Record session, which is always there: a Player can film one every day (Matt, 2026-11-25). Review session is the secondary button under it once a session exists. Straight after it comes the analysis card (Matt, 2026-11-25): the 30-day stat strip, then one card with the mat as a flat grid (a row per tee, a column per distance, each spot a `surface-2` square with its score in red, amber or bright green), one sentence naming the strongest and weakest spot, and a secondary Full analysis button. Every Player sees the card; the Club gate is on the page behind it. PQS and the rest follow.
- **Profile has no main button.** Editing is a pencil icon button on the corner of the avatar. Switch profile is a secondary button.
- Always "Players" and "Coaches".
- No tab opens with a paragraph explaining itself. Play's sub-tabs lost their one-sentence introductions, and the one-time "first look" strips tried in their place were removed the same day (Matt, 2026-11-25): they added little to what was already on screen. A tab explains itself by its content.

## Building it

- Colours, sizes, spacing and radius come from this file only. No literal colour in a feature style sheet or in C# that is not in the colour table (`Ui.Green`, `Ui.Bright`, `Ui.Base`, `Ui.Surface`, `Ui.Surface2`, `Ui.Line`, `Ui.Soft`, `Ui.Faint`, `Ui.Amber`, `Ui.Red`, `Ui.Gold`).
- Shared components are built once in `Ui.cs` and styled at the end of `App.uss`; a feature style sheet lays things out and does not restyle them:
  - `Ui.TabHeader(title or logo, actions...)`, `Ui.IconSquare(icon, onTap)`
  - `Ui.Button(text, onTap)` main, `Ui.Secondary(text, onTap)`
  - `Ui.Section(title, link, onLink)`
  - `Ui.Title(text)`, `Ui.Caps(text)`, `Ui.Num(text)` with classes `title`, `title-20`, `caps`, `caps-green`, `num`, `num-44`, `num-20`, `body`, `body-2`
  - `Ui.StatStrip((value, caption), ...)`, classes `card`, `window`, `fchip` / `fchip-on`
  - `GameCards.Make` is the game tile.
  - Lists: rows inside one bordered block with dividers (`Rows.Row` / `Rows.Card` in Settings.cs; `set-row`, `set-row-last`). A two-or-three-way switch is `FreePuttScreen.Choice` (white when on); a filter is `scope` / `scope-on`.
  - `Dialog.Ask(..., danger: true)` gives the red button; `Page.Note` is the flat note card.
- `python3 Tools/design/uss_tokens.py` lists any colour or corner radius in the style sheets that is off this file; `--fix` rewrites neutrals, greens and radii to the nearest token. Run it before finishing UI work.
- Before finishing any screen, check it against this file: one main button at most, one header, no depth effects, no text on 3D, no repeated information, 44 pt touch targets.
