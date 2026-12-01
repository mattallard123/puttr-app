"""Fill Samsung's App Description template for Puttr (puttr-app-2, the Tizen web build).

  python3 StoreAssets/samsung/app-description.py

Shots: Mac build in TV mode, 1920x1080 (README "Checking a TV screen"): see shots/.

Keeps the template's master/layouts (the blue wave theme), drops its 12
guide slides and adds the real ones with python-pptx.
"""
import copy
import sys
from pptx import Presentation
from pptx.util import Inches, Pt, Emu
from pptx.dml.color import RGBColor
from pptx.enum.shapes import MSO_SHAPE, MSO_CONNECTOR
from pptx.enum.text import PP_ALIGN, MSO_ANCHOR
from PIL import Image

import pathlib
HERE = pathlib.Path(__file__).resolve().parent
TEMPLATE, OUT, SHOTS = str(HERE / "samsung-template-v1.42.pptx"), str(HERE / "Puttr_App_Description.pptx"), str(HERE / "shots")

GREEN = RGBColor(0x2E, 0x9E, 0x4F)
DARK = RGBColor(0x1F, 0x3B, 0x5C)
GREY = RGBColor(0x59, 0x59, 0x59)
WHITE = RGBColor(0xFF, 0xFF, 0xFF)
LIGHT = RGBColor(0xE8, 0xF1, 0xF8)

prs = Presentation(TEMPLATE)
L_OBJECT, L_TITLE, L_TITLE_ONLY = prs.slide_layouts[0], prs.slide_layouts[1], prs.slide_layouts[5]

# ---- drop the template's own slides ----
sldIdLst = prs.slides._sldIdLst
for sldId in list(sldIdLst):
    prs.part.drop_rel(sldId.rId)
    sldIdLst.remove(sldId)


def slide(layout, title):
    s = prs.slides.add_slide(layout)
    s.shapes.title.text = title
    for r in s.shapes.title.text_frame.paragraphs[0].runs:
        r.font.size = Pt(34)
    return s


def body(s, items, size=16):
    """Fill the OBJECT layout's body placeholder. items: str or (str, level)."""
    ph = [p for p in s.placeholders if p.placeholder_format.idx == 1][0]
    tf = ph.text_frame
    tf.clear()
    first = True
    for it in items:
        text, lvl = (it, 0) if isinstance(it, str) else it
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        p.level = lvl
        r = p.add_run()
        r.text = text
        r.font.size = Pt(size - 2 * lvl)
    return ph


def textbox(s, x, y, w, h, paras, size=13, color=None, bold=False, align=None, anchor=None):
    """paras: list of str | list of (text, bold) runs | ('bullet', text)."""
    tb = s.shapes.add_textbox(Inches(x), Inches(y), Inches(w), Inches(h))
    tf = tb.text_frame
    tf.word_wrap = True
    tf.margin_left = tf.margin_right = Inches(0.05)
    tf.margin_top = tf.margin_bottom = Inches(0.03)
    if anchor:
        tf.vertical_anchor = anchor
    first = True
    for para in paras:
        p = tf.paragraphs[0] if first else tf.add_paragraph()
        first = False
        if align:
            p.alignment = align
        p.space_after = Pt(4)
        runs = para if isinstance(para, list) else [(para, bold)]
        for text, b in runs:
            r = p.add_run()
            r.text = text
            r.font.size = Pt(size)
            r.font.bold = b
            if color:
                r.font.color.rgb = color
    return tb


def picture(s, path, x, y, w):
    im = Image.open(path)
    h = w * im.size[1] / im.size[0]
    pic = s.shapes.add_picture(path, Inches(x), Inches(y), Inches(w), Inches(h))
    pic.line.color.rgb = RGBColor(0xBF, 0xBF, 0xBF)
    pic.line.width = Pt(0.75)
    return pic, h


def callout(s, pic_x, pic_y, pic_w, pic_h, fx, fy, n, d=0.3):
    """Numbered circle at a fraction (fx, fy) of the picture."""
    cx = pic_x + fx * pic_w - d / 2
    cy = pic_y + fy * pic_h - d / 2
    o = s.shapes.add_shape(MSO_SHAPE.OVAL, Inches(cx), Inches(cy), Inches(d), Inches(d))
    o.fill.solid()
    o.fill.fore_color.rgb = GREEN
    o.line.color.rgb = WHITE
    o.line.width = Pt(1.25)
    tf = o.text_frame
    tf.margin_left = tf.margin_right = tf.margin_top = tf.margin_bottom = 0
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    p = tf.paragraphs[0]
    p.alignment = PP_ALIGN.CENTER
    r = p.add_run()
    r.text = str(n)
    r.font.size = Pt(11)
    r.font.bold = True
    r.font.color.rgb = WHITE
    return o


def table(s, x, y, w, col_w, rows, size=11, header=True, row_h=0.3):
    shp = s.shapes.add_table(len(rows), len(col_w), Inches(x), Inches(y), Inches(w), Inches(row_h * len(rows)))
    t = shp.table
    for i, cw in enumerate(col_w):
        t.columns[i].width = Inches(cw)
    for ri, row in enumerate(rows):
        t.rows[ri].height = Inches(row_h)
        for ci, cell_val in enumerate(row):
            c = t.cell(ri, ci)
            c.margin_left = c.margin_right = Inches(0.06)
            c.margin_top = c.margin_bottom = Inches(0.03)
            tf = c.text_frame
            tf.word_wrap = True
            runs = cell_val if isinstance(cell_val, list) else [(str(cell_val), False)]
            p = tf.paragraphs[0]
            for text, b in runs:
                r = p.add_run()
                r.text = text
                r.font.size = Pt(size)
                r.font.bold = b or (header and ri == 0)
                if header and ri == 0:
                    r.font.color.rgb = WHITE
            if header and ri == 0:
                c.fill.solid()
                c.fill.fore_color.rgb = DARK
            elif ri % 2 == 0:
                c.fill.solid()
                c.fill.fore_color.rgb = LIGHT
            else:
                c.fill.solid()
                c.fill.fore_color.rgb = WHITE
    return shp


def box(s, x, y, w, h, text, fill=None, size=11, bold=False):
    b = s.shapes.add_shape(MSO_SHAPE.ROUNDED_RECTANGLE, Inches(x), Inches(y), Inches(w), Inches(h))
    b.adjustments[0] = 0.18
    b.fill.solid()
    b.fill.fore_color.rgb = fill or LIGHT
    b.line.color.rgb = DARK
    b.line.width = Pt(1)
    b.shadow.inherit = False
    tf = b.text_frame
    tf.margin_left = tf.margin_right = Inches(0.04)
    tf.margin_top = tf.margin_bottom = Inches(0.02)
    tf.vertical_anchor = MSO_ANCHOR.MIDDLE
    tf.word_wrap = True
    p = tf.paragraphs[0]
    p.alignment = PP_ALIGN.CENTER
    r = p.add_run()
    r.text = text
    r.font.size = Pt(size)
    r.font.bold = bold
    r.font.color.rgb = WHITE if fill == DARK else DARK
    return b


def connect(s, a, b):
    """Straight connector from a's right-middle to b's left-middle."""
    c = s.shapes.add_connector(MSO_CONNECTOR.STRAIGHT, a.left + a.width, a.top + a.height // 2, b.left, b.top + b.height // 2)
    c.line.color.rgb = GREY
    c.line.width = Pt(1)
    return c




def shot(name):
    return f"{SHOTS}/{name}.png"


# =====================================================================
# 1. Title
s = prs.slides.add_slide(L_TITLE)
s.shapes.title.text = "Puttr Description"
sub = [p for p in s.placeholders if p.placeholder_format.idx == 1][0]
sub.text_frame.text = "Puttr Inc\nApp version 3.0.0, document v1.0, 2026.11.30"

# 2. Revision history
s = slide(L_TITLE_ONLY, "Revision History")
table(s, 0.5, 2.2, 9.0, [1.0, 1.3, 4.9, 1.8], [
    ["Version", "Date", "Description", "Author"],
    ["1.0", "2026.11.30", "First release of Puttr on Samsung Smart TV (app version 3.0.0)", "Puttr Inc"],
], size=12, row_h=0.4)

# 3. Contents
s = slide(L_OBJECT, "Contents")
body(s, ["App overview", "UI Structure", "Usage Scenario: sign in, play a game",
         "Menu & function description: Play, game setup, in play, Tracks / Tournaments / Puttr connection",
         "Key policy", "How to change languages"], size=18)

# 4. Overview
s = slide(L_OBJECT, "App overview")
body(s, [
    "Puttr puts the Puttr putting green on the TV. Players pick a putting game with the remote and every putt they hit on the green is played in the game on screen.",
    "The green is a Puttr mat with a camera box (hardware sold at puttr.co). It joins the home Wi-Fi and the TV talks to it over the local network. The TV app uses no Bluetooth, no camera and no microphone.",
    "Sign in is by QR code: the free Puttr app on a phone (iOS App Store / Google Play) scans the code shown on the TV and approves it. No password is typed on the TV.",
    "Content: 3D arcade games and skill games for 1 to 4 Players, Tracks (golf courses played hole by hole), Quests, Tournaments, League and leaderboards. The same account, games and scores as the phone app.",
    "No purchases, no advertising and no video playback in the TV app. English only.",
    "Testing without a green: a putt can only come from the Puttr green, so putts cannot be played in review. Everything else can be tested with the remote alone: sign in, every menu and page, game setup, starting a game and leaving it.",
], size=14)

# 5. UI structure (depth navigation)
s = slide(L_TITLE_ONLY, "UI Structure (depth navigation)")
cols = [0.5, 2.35, 4.2, 6.05, 7.9]
bw, bh, pitch, top = 1.6, 0.38, 0.5, 2.55
for i, name in enumerate(["1st depth", "2nd depth", "3rd depth", "4th depth", "5th depth"]):
    textbox(s, cols[i], 2.1, bw, 0.3, [name], size=11, color=GREY, bold=True, align=PP_ALIGN.CENTER)


def node(col, row, text, fill=None):
    return box(s, cols[col], top + row * pitch, bw, bh, text, fill=fill)


signin = node(0, 0, "Sign in (QR code)", fill=DARK)
hub = node(1, 0, "Play (home)", fill=DARK)
connect(s, signin, hub)
d3 = {
    0: ("Local (game tiles)", [("Game setup", "In play / result")]),
    1: ("Tracks", [("Course page", "Hole play")]),
    2: ("Quests", [("World map", "Stage play")]),
    3: ("Tournaments", [("Tournament page", "Round play")]),
    4: ("League", [("Standings / match", None)]),
    5: ("Puttr connection card", [("Send Wi-Fi details", None)]),
    6: ("Profile chip", []),
}
for row, (label, kids) in d3.items():
    n = node(2, row, label)
    connect(s, hub, n)
    for k4, k5 in kids:
        n4 = node(3, row, k4)
        connect(s, n, n4)
        if k5:
            n5 = node(4, row, k5)
            connect(s, n4, n5)
textbox(s, 0.5, 6.6, 9.0, 0.5, ["Play is the app's first screen after sign in; its top row switches between Local, Tracks, Quests, Tournaments and League. RETURN steps back one depth; on the first screen it closes the app."], size=10, color=GREY)

# 6. Usage scenario 1: sign in
s = slide(L_TITLE_ONLY, "Usage Scenario 1: Sign in")
textbox(s, 0.5, 2.05, 4.4, 4.9, [
    [("1. ", True), ("Launch Puttr. The Sign in screen shows a QR code and, under it, a 6 character code.", False)],
    [("2. ", True), ("On a phone, install the free Puttr app (search \"Puttr\" in the App Store or Google Play) and sign in with the test account given in the Seller Office Test Account field.", False)],
    [("3. ", True), ("Open the phone's camera and scan the QR code. The Puttr app opens and asks to approve the sign in on this TV. Approve it.", False)],
    [("4. ", True), ("Within a few seconds the TV signs in as that account and shows the Play screen. Nothing is typed on the TV.", False)],
    [("5. ", True), ("The sign in is remembered: the next launch opens on the Play screen.", False)],
    [("Without the phone app: ", True), ("open app.puttr.co in any browser, sign in with the test account and enter the 6 character code shown under the QR.", False)],
    [("Note: ", True), ("the phone and the TV do not need to be on the same network to sign in; the link goes through the Puttr cloud (api.puttr.co).", False)],
], size=12)
pic, h = picture(s, shot("signin"), 5.1, 2.1, 4.4)
textbox(s, 5.1, 2.1 + h + 0.05, 4.4, 0.3, ["Sign in screen: the three steps, the QR code and its text code"], size=10, color=GREY)

# 7. Usage scenario 2: play a game
s = slide(L_TITLE_ONLY, "Usage Scenario 2: Play a game")
textbox(s, 0.5, 2.05, 4.4, 4.9, [
    [("1. ", True), ("On the Play screen move the highlight with the arrows over the game tiles and press ENTER on one (for example Major League).", False)],
    [("2. ", True), ("The game setup opens: the Players (1 to 4, ADD PLAYER adds one), the options for that game and its rules. The leaderboard for the game is on the right.", False)],
    [("3. ", True), ("Move DOWN to the green START button and press ENTER.", False)],
    [("4. ", True), ("In play: the screen shows the scoreboard, the distance to putt from and the result of each putt. Each putt hit on the Puttr green is played in the 3D scene. Players take turns in order.", False)],
    [("5. ", True), ("When the game finishes the result and the scores are shown. RETURN goes back to the game setup.", False)],
    [("Without a Puttr green: ", True), ("the game starts and waits for a putt; the status chip at the top right reads \"Looking for your Puttr\". That is expected. Steps 4 and 5 need the green, so leave the game with RETURN.", False)],
    [("Leaving early: ", True), ("press RETURN; a message says \"Press Back again to leave the game\". A second RETURN within 3 seconds leaves the game.", False)],
], size=12)
pic, h = picture(s, shot("game"), 5.1, 2.1, 4.4)
pic2, h2 = picture(s, shot("inplay"), 5.1, 2.1 + h + 0.15, 4.4)
textbox(s, 5.1, 2.1 + h + h2 + 0.2, 4.4, 0.3, ["Major League: setup (top) and in play (bottom)"], size=10, color=GREY)

# 9. Menu: Play
s = slide(L_TITLE_ONLY, "Menu & function 1: Play (home)")
px, py, pw = 0.5, 2.1, 5.7
pic, ph = picture(s, shot("play"), px, py, pw)
for n, (fx, fy) in enumerate([(0.33, 0.05), (0.2, 0.135), (0.25, 0.42), (0.815, 0.05), (0.93, 0.05)], 1):
    callout(s, px, py, pw, ph, fx, fy, n)
table(s, 6.4, 2.1, 3.1, [0.35, 2.75], [
    ["#", "Menu / function"],
    ["1", [("Top row: ", True), ("Local (games on this Puttr), Tracks, Quests, Tournaments, League. The page shows as soon as the highlight rests on its name.", False)]],
    ["2", [("Filters: ", True), ("All, Solo, Together, Line, Pace narrow the game tiles.", False)]],
    ["3", [("Game tiles: ", True), ("one per game, with Players, skill and length under the name and the account's best score. ENTER opens the game setup.", False)]],
    ["4", [("Puttr status: ", True), ("whether the green is connected. ENTER opens the Puttr connection card.", False)]],
    ["5", [("Profile chip: ", True), ("the signed in Player.", False)]],
], size=10, row_h=0.28)

# 10. Menu: Game setup
s = slide(L_TITLE_ONLY, "Menu & function 2: Game setup")
pic, ph = picture(s, shot("game"), px, py, pw)
for n, (fx, fy) in enumerate([(0.205, 0.08), (0.23, 0.38), (0.21, 0.5), (0.2, 0.67), (0.87, 0.13), (0.365, 0.95)], 1):
    callout(s, px, py, pw, ph, fx, fy, n)
table(s, 6.4, 2.1, 3.1, [0.35, 2.75], [
    ["#", "Menu / function"],
    ["1", [("Back: ", True), ("return to the Play screen (same as RETURN).", False)]],
    ["2", [("Players: ", True), ("who is playing. The signed in Player is first.", False)]],
    ["3", [("Add Player: ", True), ("adds a guest or a Profile, up to 4. A name is typed with the TV's on screen keyboard.", False)]],
    ["4", [("Options: ", True), ("per game, for example the number of innings and the difficulty, with the rule for the chosen setting under them.", False)]],
    ["5", [("Leaderboard: ", True), ("Recent / All time scores for this game.", False)]],
    ["6", [("START: ", True), ("starts the game.", False)]],
], size=10, row_h=0.28)

# 11. Menu: In play
s = slide(L_TITLE_ONLY, "Menu & function 3: In play")
pic, ph = picture(s, shot("inplay"), px, py, pw)
for n, (fx, fy) in enumerate([(0.5, 0.11), (0.965, 0.055), (0.06, 0.8), (0.56, 0.93), (0.92, 0.7)], 1):
    callout(s, px, py, pw, ph, fx, fy, n)
table(s, 6.4, 2.1, 3.1, [0.35, 2.75], [
    ["#", "Menu / function"],
    ["1", [("Scoreboard: ", True), ("each Player's score for the game (here runs by inning).", False)]],
    ["2", [("Pause: ", True), ("pauses the game.", False)]],
    ["3", [("Putt from: ", True), ("the distance (feet) and the tee (left, centre, right) to putt the next ball from.", False)]],
    ["4", [("Result: ", True), ("what the last putt did in the game, shown after every putt.", False)]],
    ["5", [("Game guide: ", True), ("how a putt scores in this game (here: the straighter the putt, the better the hit).", False)]],
    ["", [("Every game uses the same frame: ", True), ("game name top left, scoreboard top centre, putt from bottom left.", False)]],
], size=10, row_h=0.28)

# 12. Menu: more
s = slide(L_TITLE_ONLY, "Menu & function 4: More to play")
w3 = 2.95
caps = [
    (shot("tracks"), "Tracks", "Golf courses played hole by hole on the mat. Collection, Community and Leaderboard tabs, a search field and Add a track. A course opens its page, then play."),
    (shot("tournaments"), "Tournaments", "Current, upcoming and past tournaments. A tournament opens its page with the rounds and the leaderboard; a round is played like a game."),
    (shot("connect"), "Puttr connection", "Opened from the status chip. Shows the search for the green on the Wi-Fi, Connect over Wi-Fi and Send Wi-Fi details to Puttr. DONE closes it."),
]
for i, (path, name, text) in enumerate(caps):
    x = 0.5 + i * (w3 + 0.1)
    pic, ph = picture(s, path, x, 2.1, w3)
    textbox(s, x, 2.1 + ph + 0.08, w3, 2.0, [[(name, True)], [(text, False)]], size=11)
textbox(s, 0.5, 5.6, 9.0, 1.2, [
    [("Quests: ", True), ("worlds of stages on a map. LEFT / RIGHT walk the path from stage to stage; ENTER plays the highlighted stage.", False)],
    [("League: ", True), ("the weekly team standings and the Player's match for the week.", False)],
], size=11)

# 13. Key policy
s = slide(L_TITLE_ONLY, "Key Policy")
table(s, 0.5, 2.1, 9.0, [1.6, 5.4, 2.0], [
    ["Button", "Action", "Remarks"],
    ["UP / DOWN / LEFT / RIGHT", "Move the highlight to the next item in that direction. Lists and pages scroll to keep the highlight in view.", ""],
    ["ENTER", "Press the highlighted item: open a game, start it, change an option, open a text field's on screen keyboard.", ""],
    ["RETURN", "Go to the previous screen or close the open card. In a game the first press shows \"Press Back again to leave the game\" and a second press within 3 seconds leaves it. On the first screen (Play, or Sign in) it closes the app and returns to the TV.", "Samsung Mandatory"],
    ["EXIT", "Closes the app and returns to the TV from any screen (the TV's default behaviour).", "Samsung Mandatory"],
    ["Play / Pause / Stop / Rewind / Fast forward, numbers, colour keys", "Not used.", ""],
    ["Text entry", "Player names and the Tracks search use the TV's on screen keyboard, opened with ENTER on the field.", ""],
], size=11, row_h=0.4)
textbox(s, 0.5, 6.3, 9.0, 0.6, ["Focus is always visible as an outline on the highlighted item. Every screen opens with the highlight on its main button (START) or on the showing tab."], size=11, color=GREY)

# 14. Languages
s = slide(L_TITLE_ONLY, "How to change languages")
table(s, 0.5, 2.1, 9.0, [2.4, 6.6], [
    ["Items", "Contents"],
    ["How to change languages", "Not applicable. Puttr is in English only and has no language setting; the TV's menu language does not change the app."],
], size=12, row_h=0.5)

prs.save(OUT)
print("wrote", OUT, "slides:", len(prs.slides))
