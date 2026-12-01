# Apple TV 1.0 (build 5): reply to App Review, Guideline 2.1 Information Needed

Received 2026-11-27. The text between the rules goes in two places: the reply in App Store Connect, and
App Review Information > Notes on the tvOS version (limit 4,000 characters).
The recording is attached to the reply and to App Review Information > Attachment.

---

Hello, thank you for the review. The information you asked for:

1. SCREEN RECORDING
Attached (puttr-appletv-review.mp4). This is a capture from the Apple TV simulator running tvOS 27.2, with a Puttr green connected over Wi-Fi. It shows the sign-in screen with its QR code, signing in from a phone, the Play screen with the Local games, the Online, Quests and League tabs, and a Practice game played with real putts on the green: each putt is traced and graded on screen. A short video of the green itself: https://www.youtube.com/shorts/T4z30OtvEUk

2. PURPOSE AND AUDIENCE
Puttr is the companion app for the Puttr putting green, a hardware putting mat with a built-in camera sold at puttr.co. The green measures every real putt (make or miss, pace, line) and sends it to the app. The Apple TV app puts Puttr's putting games on the big screen so golfers can practise and play at home with family and friends. Audience: golfers who own a Puttr green. It solves the problem that putting practice is dull and unmeasured: every putt is scored and turned into a game.

3. SETUP AND ACCESS
- The app needs a Puttr green to play. Without one, every screen can be browsed but a game will show "Puttr not connected". 
- Sign in: the Apple TV shows a QR code. Scan it with a phone camera. It opens a Puttr web page (or the Puttr iPhone app if installed). Sign in there with the demo account in App Review Information (choose email, not Apple or Google). The TV signs in within a few seconds. No typing is needed on the TV.
- The green connects by Bluetooth, or over the local network when both are on the same Wi-Fi. This is why the app asks for Bluetooth and Local Network access.
- Main features, all on the Play screen: Local (games for 1 to 4 Players), Online (Versus), Tracks, Quests, Tournaments, League. Move with the Siri Remote; putts are the game input.

Accounts: accounts are not created in the Apple TV app. They are created in the Puttr iPhone and iPad app, and deleted there too: Profile > Settings > Delete account. The Apple TV app can sign out (account button, top right > Sign out of this TV).

Paid content: the Apple TV app sells nothing and has no In-App Purchase. Puttr Club membership is sold in the Puttr iPhone and iPad app with Apple In-App Purchase, and is recognised on the Apple TV after sign-in. Features that need a membership show a screen that explains this; its subscribe button is disabled on Apple TV. Players whose membership came with their Puttr green can activate it there with their order number.

Content from other users: leaderboards show Players' display names and profile photos, and Versus challenges can carry a short message from the Player who sent them. There is no chat, feed, comments or video from other users in the Apple TV app.

4. EXTERNAL SERVICES
- Puttr API and web pages (our own, hosted on Google Cloud)
- Firebase Authentication (Google) for sign-in
- Google Cloud Storage and imgix for images
- IAPHUB, read only on Apple TV, for membership plan details (purchases are made with Apple In-App Purchase in the iPhone and iPad app)
- OpenStreetMap data, through our server, for the course maps in Tracks
- ElevenLabs, through our server, for recorded voice-over
- Analytics are first party (our own API). No advertising or third-party tracking SDKs.

5. REGIONS
The app works the same way in every region. It is in English only.

6. REGULATED INDUSTRY / THIRD-PARTY MATERIAL
The app is not in a regulated industry. Course maps in Tracks are built from OpenStreetMap open data (ODbL) and each is labelled "Inspired by" the course it is modelled on.

Thank you,
Matt Allard, Puttr

---

## Recording: what to show, in order (about 2 to 3 minutes)

Record with QuickTime Player on the Mac: File > New Movie Recording > arrow next to the record button >
Camera: "Entertainment Room" (the TV shows a code the first time). Have the Puttr green on, and sign the
TV out of Puttr first so the recording includes sign-in.

1. Apple TV Home Screen, open Puttr (Apple asks that it starts with the launch).
2. Sign-in screen with the QR code. Scan it with the phone, approve. Hold the phone up to nothing: the TV
   showing "Welcome" is enough.
3. Play screen. Wait for the green pill to show connected.
4. Local: open one game, start it, hit 4 or 5 real putts, finish or back out.
5. Tracks: open a course, hit one or two shots.
6. Quests: open the map, play one stage putt.
7. Tournaments and League tabs: show the boards.
8. Open something locked so the membership screen shows, then Back.
9. Account button (top right) > Sign out of this TV.
