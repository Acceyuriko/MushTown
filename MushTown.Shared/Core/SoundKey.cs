namespace MushTown.Shared;

// File keys under assets/sound/ (*.wav). The exporter writes them, the
// client loads them; a missing file fails loud at client boot.
public static class SoundKey
{
    // Every short effect the client preloads.
    public static readonly string[] Sfx = new[]
    {
        "swing_sword", "swing_pole", "hit", "die_snail", "die_orange",
        "die_pig", "die_boss", "pickup", "levelup", "portal", "jump", "click", "over",
        "shopbuy", "questclear", "buff", "symbol_enchant", "zakum_explosion",
        "enchant_success", "enchant_failure",
        "pno_die", "pno_000_atk", "pno_001_atk", "pno_002_atk", "pno_002_end",
        "pno_003_pre", "pno_003_atk", "pno_004_atk",
        "cpb_throne_die", "cpb_body_die",
        "cpb_body_atk1", "cpb_body_atk2", "cpb_body_atk3", "cpb_body_atk4",
        "cpb_solomon_atk", "cpb_solomon_die",
        "cpb_rex_atk", "cpb_rex_die",
        "cpb_hugin_atk", "cpb_hugin_die",
        "cpb_munin_atk", "cpb_munin_die",
        "cpb_ariel_atk", "cpb_ariel_die",
    };

    // The theme over the login flow (the menus before the game starts).
    // The exporter writes Sound/BgmUI.img/Title under this key.
    public const string Login = "bgm_login";

    // The cash shop scene theme. The exporter writes Sound/BgmUI.img/CashShop
    // under this key.
    public const string CashShop = "bgm_cashshop";

    // Map BGM: the WZ info/bgm looks like "Bgm58/The Beginnig of The
    // Adventure". "" means malformed (the exporter rejects it).
    public static string FromBgm(string bgm)
    {
        var parts = bgm.Split('/');
        if (parts.Length != 2) return "";
        string img = Keep(parts[0]), track = Keep(parts[1]);
        if (img == "" || track == "") return "";
        return img + "_" + track;
    }

    private static string Keep(string s) =>
        new(s.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());

    // Which death cry a mob plays. The snail (100000) uses its own 0100100
    // Die node; the orange mushroom (100004) and the pig (100007) have their
    // own on their art twins, and so does the boss; every other mob's twin
    // has none and falls back to the snail's.
    public static string MobDie(int mobId, bool boss) =>
        boss ? "die_boss" : mobId == 100007 ? "die_pig" : mobId == 100004 ? "die_orange" : "die_snail";
}
