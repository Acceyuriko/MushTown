using System.Text.Json;
using static MushTown.Shared.LayoutJson;

namespace MushTown.Shared;

// layouts/hud-layout.json: HUD widget top-left positions in 1366x768
// space. The game windows (inventory, stat, skill, quest, settings) have
// their own file: layouts/panel-<name>.json. Sizes stay in code (they
// must match the art). Missing keys keep their current values, so the
// file may list only what you tweak.
public static class Layout
{
    public static (int X, int Y) Plate = (0, 723);
    public static (int X, int Y) HpMp = (584, 715);
    public static (int X, int Y) Qslot = (810, 691);
    public static (int X, int Y) QslotCap = (2, 3); // the key cap offset inside a 32x32 quick slot cell
    public static (int X, int Y) QslotPitch = (35, 35); // the step between two cells of the strip: across and down
    public static (int X, int Y) QslotSelect = (-2, -2); // where the 38x38 blue frame of a picked cell sits against the cell (the WZ origin is 2,2)
    public static (int X, int Y) BossIcon = (264, 8); // the MobGage boss bar's icon frame top-left (35x37)
    public static (int X, int Y) BossBar = (299, 8); // the bar band's left end top-left (the 20px MobGage ends/middle)
    public static int BossW = 760; // the bar middle width between the ends (project choice, not a WZ value)
    public static (int X, int Y) BossPct = (264, 47); // the HP percent digits under the icon frame
    public static (int X, int Y) BossTimer = (575, 30); // the time left box of a boss battle map (216x56)
    public static int[] BossTimerX = { 85, 105, 152, 173 }; // in that box: minute tens and units, second tens and units
    public static int BossTimerY = 12;
    public static (int X, int Y) PapulatusClock = (-142, -140); // heal/backgrnd top left relative to map clock/2
    public static (int X, int Y) PapulatusAlarm = (613, 89);
    public static int[] PapulatusAlarmDigits = { 62, 87, 104, 10 }; // minute, second tens and units, y
    public static int[] PapulatusHealDigits = { 148, 157, 22 }; // second tens and units, y on heal/backgrnd
    public static (int X, int Y) Notice = (683, 144); // the prompt frame (FloatNotice): its middle and its top
    public static int NoticeTextY = 20; // the words' top under the frame's (WZ FloatNotice/0/y)
    public static (int X, int Y) BossDeath = (486, 30); // the death count box (89x56)
    public static int[] BossDeathX = { 54, 64 }; // in that box: tens and units
    public static int BossDeathY = 29;
    public static int[] BossDeathDx = { 0, 0, 0, 2, 0, 0, 0, 2, 0, 0 }; // per digit 0..9, the shift its WZ origin gives
    public static int[] BossDeathDy = { 0, 0, 0, 0, 1, 0, 0, 0, 0, 0 };

    public static void Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        // All or nothing: a bad value throws before any field changes.
        var plate = GetPoint(root, "plate", Plate);
        var hpmp = GetPoint(root, "hpmp", HpMp);
        var qslot = GetPoint(root, "qslot", Qslot);
        var qslotCap = GetPoint(root, "qslotcap", QslotCap);
        var qslotPitch = GetPoint(root, "qslotpitch", QslotPitch);
        var qslotSelect = GetPoint(root, "qslotselect", QslotSelect);
        var bossIcon = GetPoint(root, "bossicon", BossIcon);
        var bossBar = GetPoint(root, "bossbar", BossBar);
        int bossW = GetInt(root, "bossw", BossW);
        var bossPct = GetPoint(root, "bosspct", BossPct);
        var bossTimer = GetPoint(root, "bosstimer", BossTimer);
        var bossTimerX = GetInts(root, "bosstimerx", BossTimerX);
        int bossTimerY = GetInt(root, "bosstimery", BossTimerY);
        var papulatusClock = GetPoint(root, "papulatusclock", PapulatusClock);
        var papulatusAlarm = GetPoint(root, "papulatusalarm", PapulatusAlarm);
        var papulatusAlarmDigits = GetInts(root, "papulatusalarmdigits", PapulatusAlarmDigits);
        var papulatusHealDigits = GetInts(root, "papulatushealdigits", PapulatusHealDigits);
        var notice = GetPoint(root, "notice", Notice);
        int noticeTextY = GetInt(root, "noticetexty", NoticeTextY);
        var bossDeath = GetPoint(root, "bossdeath", BossDeath);
        var bossDeathX = GetInts(root, "bossdeathx", BossDeathX);
        int bossDeathY = GetInt(root, "bossdeathy", BossDeathY);
        var bossDeathDx = GetInts(root, "bossdeathdx", BossDeathDx);
        var bossDeathDy = GetInts(root, "bossdeathdy", BossDeathDy);
        Plate = plate; HpMp = hpmp; Qslot = qslot; QslotCap = qslotCap; QslotPitch = qslotPitch; QslotSelect = qslotSelect;
        BossIcon = bossIcon; BossBar = bossBar; BossW = bossW; BossPct = bossPct;
        BossTimer = bossTimer; BossTimerX = bossTimerX; BossTimerY = bossTimerY;
        PapulatusClock = papulatusClock; PapulatusAlarm = papulatusAlarm; PapulatusAlarmDigits = papulatusAlarmDigits; PapulatusHealDigits = papulatusHealDigits;
        Notice = notice; NoticeTextY = noticeTextY;
        BossDeath = bossDeath; BossDeathX = bossDeathX; BossDeathY = bossDeathY; BossDeathDx = bossDeathDx; BossDeathDy = bossDeathDy;
    }
}
