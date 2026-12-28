using System.Runtime.InteropServices;
using MushTown.Shared;
using NAudio.Wave;
using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// Writes assets/sound/*.wav: short effects (fixed table), one music track
// per map BGM (deduplicated) and the login theme. The WZ keeps MP3, which
// MonoGame DesktopGL cannot play, so the Windows Media Foundation decoder
// turns it into PCM WAV at export time.
public static class SoundExport
{
    // (file key, path under Sound\). The die sources match the Mobs art
    // twins: the snail uses 0100100's Die node, the orange mushroom 1210102's,
    // the pig 1210100's and the generic boss death sound 6130101's. The blue snail 0100101,
    // spore 0120100, stump 0130100, red snail 0130101 and slime 0210100 have
    // no Die node, so they fall back to the snail's.
    private static readonly (string Key, string Path)[] Sfx = new[]
    {
        ("swing_sword", @"Weapon.img\swordL\Attack"),
        ("swing_pole", @"Weapon.img\poleArm\Attack"),
        ("hit", @"Mob.img\0100100\Damage"),
        ("die_snail", @"Mob.img\0100100\Die"),
        ("die_orange", @"Mob.img\1210102\Die"),
        ("die_pig", @"Mob.img\1210100\Die"),
        ("die_boss", @"Mob.img\6130101\Die"),
        ("pickup", @"Game.img\PickUpItem"),
        ("levelup", @"Game.img\LevelUp"),
        ("portal", @"Game.img\Portal"),
        ("jump", @"Game.img\Jump"),
        ("click", @"UI.img\BtMouseClick"),
        ("over", @"UI.img\BtMouseOver"),
        ("shopbuy", @"UI.img\BuyShopItem"),
        ("questclear", @"Game.img\QuestClear"),
        ("buff", @"Game.img\Buff"),
        ("symbol_enchant", @"UI.img\SymbolEnchant"),
        ("enchant_success", @"Game.img\EnchantSuccess"),
        ("enchant_failure", @"Game.img\EnchantFailure"),
        ("zakum_explosion", @"Mob.img\8800102\Attack4"), // unverified: taken for the explosion's sound by its name
        ("pno_die", @"Mob.img\9450022\Die"),
        ("pno_000_atk", @"MobPattern.img\8000\000\Attack1"),
        ("pno_001_atk", @"MobPattern.img\8000\001\Attack1"),
        ("pno_002_atk", @"MobPattern.img\8000\002\Attack1"),
        ("pno_002_end", @"MobPattern.img\8000\002\End"),
        ("pno_003_pre", @"MobPattern.img\8000\003\Pre"),
        ("pno_003_atk", @"MobPattern.img\8000\003\Attack1"),
        ("pno_004_atk", @"MobPattern.img\8000\004\Attack1"),
        ("cpb_throne_die", @"Mob.img\8820100\Die"),
        ("cpb_body_die", @"Mob.img\8820212\Die"),
        ("cpb_body_atk1", @"Mob.img\8820212\Attack1"),
        ("cpb_body_atk2", @"Mob.img\8820212\Attack2"),
        ("cpb_body_atk3", @"Mob.img\8820212\Attack3"),
        ("cpb_body_atk4", @"Mob.img\8820212\Attack4"),
        ("cpb_solomon_atk", @"Mob.img\8820003\Attack1"),
        ("cpb_solomon_die", @"Mob.img\8820003\Die"),
        ("cpb_rex_atk", @"Mob.img\8820004\Attack1"),
        ("cpb_rex_die", @"Mob.img\8820004\Die"),
        ("cpb_hugin_atk", @"Mob.img\8820005\Attack1"),
        ("cpb_hugin_die", @"Mob.img\8820005\Die"),
        ("cpb_munin_atk", @"Mob.img\8820006\Attack1"),
        ("cpb_munin_die", @"Mob.img\8820006\Die"),
        ("cpb_ariel_atk", @"Mob.img\8820002\Attack1"),
        ("cpb_ariel_die", @"Mob.img\8820002\Die"),
    };

    // The Star Force window-in show sounds (Enchant.img/sound/starForce/...; the leaves point at Sound/Enchant.img). The band an
    // attempt starts from picks the level of the layered sounds (the try, the item light, the banner word, the star-strip burst);
    // bands 0..4 are Level 1..5 and the blue band 5 reuses Level 3, so only levels 1..5 are saved (the client maps band -> level,
    // EnhanceSound.Level). fail / destroy / protected have one file each. See EnhanceSound.Cues for which plays when.
    private static readonly (string Key, string Path)[] EnhanceSfxFiles = BuildEnhanceSfx();

    private static (string Key, string Path)[] BuildEnhanceSfx()
    {
        var list = new List<(string Key, string Path)>();
        for (int level = 1; level <= 5; level++)
        {
            list.Add(($"ench_sf_try_{level}", $@"Enchant.img\Enchant_StarForcce_ItemIcon_Try_Level_{level}"));
            list.Add(($"ench_sf_succ_item_{level}", $@"Enchant.img\Enchant_Common_ItemIcon_Success_Level_{level}"));
            list.Add(($"ench_sf_succ_text_{level}", $@"Enchant.img\Enchant_Common_TextEffect_Success_Level_{level}"));
            list.Add(($"ench_sf_succ_sum_{level}", $@"Enchant.img\Enchant_StarForcce_SummaryIcon_Success_Level_{level}"));
        }
        list.Add(("ench_sf_fail_item", @"Enchant.img\Enchant_Common_ItemIcon_Fail"));
        list.Add(("ench_sf_fail_text", @"Enchant.img\Enchant_Common_TextEffect_Fail"));
        list.Add(("ench_sf_dest_item", @"Enchant.img\Enchant_Common_ItemIcon_Destroy_Or_MeltDown"));
        list.Add(("ench_sf_dest_text", @"Enchant.img\Enchant_Common_TextEffect_Destroy"));
        list.Add(("ench_sf_prot_item", @"Enchant.img\Enchant_Common_ItemIcon_Protected"));
        list.Add(("ench_sf_prot_text", @"Enchant.img\Enchant_Common_TextEffect_Protected"));
        // The Flame reroll's try (Enchant.img/sound/bonusStat/<flame>/try/itemIcon, T-20261208094042), the only sound of a flame reroll (T-20261209163457). See EnhanceSound.FlameCues.
        list.Add(("ench_bs_try_eternal", @"Enchant.img\Enchant_BonusStat_ItemIcon_Try_Eternal"));
        list.Add(("ench_bs_try_black", @"Enchant.img\Enchant_BonusStat_ItemIcon_Try_Black"));
        // The Trace Restoration transfer's light charge (Enchant.img/sound/traceTransfer/keep/itemIcon, T-20261208093339); its banner word is the common one (ench_sf_succ_text_3). See EnhanceSound.TraceCues.
        list.Add(("ench_tt_item_keep", @"Enchant.img\Enchant_TraceTransfer_ItemIcon_Keep_Try"));
        // The Potential reroll's try (one per grade) and rank-up light (the grade it reaches), Enchant.img/sound/potential/<grade> (T-20261208094043); the banner word of a rank-up is the common one above (ench_sf_succ_text_3). A plain reroll plays only its try (T-20261209163457). See EnhanceSound.PotentialCues.
        foreach (string grade in new[] { "Rare", "Epic", "Unique", "Legendary" })
            list.Add(($"ench_pt_try_{grade.ToLowerInvariant()}", $@"Enchant.img\Enchant_Potential_ItemIcon_Try_{grade}"));
        foreach (string grade in new[] { "Epic", "Unique", "Legendary" })
            list.Add(($"ench_pt_rank_{grade.ToLowerInvariant()}", $@"Enchant.img\Enchant_Potential_ItemIcon_RankUp_{grade}"));
        return list.ToArray();
    }

    // The full-screen high-star show sounds (Enchant.img/sound/fullScreen_starForce; the leaves point at Sound/Enchant.img). The three
    // one-shots (wait start, success end, destroy end) are trimmed like the other effects; the four loop tracks (wait type 0 and 1,
    // success loop, destroy loop) are written untrimmed so their loop seam stays exact. See EnhanceSound.FullWaitStart and EnhanceFullSfx.
    private static readonly (string Key, string Path, bool Trim)[] FullScreenSfx = new[]
    {
        ("ench_fs_wait_start", @"Enchant.img\Enchant_FullScreen_Starforce_Wait_Start", true),
        ("ench_fs_wait_loop_0", @"Enchant.img\Enchant_FullScreen_Starforce_Wait_Loop_Type_0", false),
        ("ench_fs_wait_loop_1", @"Enchant.img\Enchant_FullScreen_Starforce_Wait_Loop_Type_1", false),
        ("ench_fs_succ_end", @"Enchant.img\Enchant_FullScreen_Starforce_Success_End", true),
        ("ench_fs_succ_loop", @"Enchant.img\Enchant_FullScreen_Starforce_Success_Loop", false),
        ("ench_fs_dest_end", @"Enchant.img\Enchant_FullScreen_Starforce_Destroy_End", true),
        ("ench_fs_dest_loop", @"Enchant.img\Enchant_FullScreen_Starforce_Destroy_Loop", false),
    };

    // The Bright Cube keep/replace screen's sounds (T-20261208094915; the leaves point at Sound/Enchant.img). One file for the flip
    // the cards come in with and one per grade for the rank-up burst (the new card's own). All one-shots, trimmed like the others;
    // the WZ's Flip_Loop track is not used (the screen plays the flip once). See EnhanceSound.ChoiceFlip / ChoiceRank.
    private static readonly (string Key, string Path)[] ChoiceSfx = new[]
    {
        ("ench_pc_flip", @"Enchant.img\Enchant_FullScreen_Potential_Flip_Appear"),
        ("ench_pc_rank_epic", @"Enchant.img\Enchant_FullScreen_Potential_RankUp_Epic"),
        ("ench_pc_rank_unique", @"Enchant.img\Enchant_FullScreen_Potential_RankUp_Unique"),
        ("ench_pc_rank_legendary", @"Enchant.img\Enchant_FullScreen_Potential_RankUp_Legendary"),
    };

    // The theme over the login flow: Sound\BgmUI.img\Title.
    private const string LoginPath = @"BgmUI.img\Title";

    // The cash shop scene: Sound\BgmUI.img\CashShop.
    private const string CashShopPath = @"BgmUI.img\CashShop";

    public static bool Run(WzRoot root, IEnumerable<string> bgms, string outDir)
    {
        Directory.CreateDirectory(Path.Combine(outDir, "sound"));
        foreach ((string key, string path) in Sfx)
            if (!Save(root, path, Path.Combine(outDir, "sound", key + ".wav"), true)) return false;
        foreach ((string key, string path) in EnhanceSfxFiles)
            if (!Save(root, path, Path.Combine(outDir, "sound", key + ".wav"), true)) return false;
        foreach ((string key, string path, bool trim) in FullScreenSfx)
            if (!Save(root, path, Path.Combine(outDir, "sound", key + ".wav"), trim)) return false;
        foreach ((string key, string path) in ChoiceSfx)
            if (!Save(root, path, Path.Combine(outDir, "sound", key + ".wav"), true)) return false;
        var tracks = new Dictionary<string, string>(); // file key -> the WZ track
        foreach (string bgm in bgms.Distinct().OrderBy(b => b))
        {
            string key = SoundKey.FromBgm(bgm);
            if (key == "")
            {
                Console.WriteLine($"map bgm '{bgm}' is malformed");
                return false;
            }
            if (key is SoundKey.Login or SoundKey.CashShop)
            {
                Console.WriteLine($"map bgm '{bgm}' wants the file '{key}.wav', the UI theme has it");
                return false;
            }
            var parts = bgm.Split('/');
            string path = $@"{parts[0]}.img\{parts[1]}";
            if (tracks.TryGetValue(key, out string? other))
            {
                if (!string.Equals(other, path, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine($"the tracks '{other}' and '{path}' both want the file '{key}.wav'");
                    return false;
                }
                continue; // the same song written two ways: one file
            }
            tracks[key] = path;
        }
        foreach ((string key, string path) in tracks)
            if (!Save(root, path, Path.Combine(outDir, "sound", key + ".wav"), false)) return false;
        // The menus before the game start play the login theme.
        if (!Save(root, LoginPath, Path.Combine(outDir, "sound", SoundKey.Login + ".wav"), false)) return false;
        // The cash shop scene has its own theme.
        if (!Save(root, CashShopPath, Path.Combine(outDir, "sound", SoundKey.CashShop + ".wav"), false)) return false;
        return true;
    }

    // Export extra boss BGM (if present) and all Mob.img/<id>/* MP3 sounds for the given mob IDs.
    // Written under sound/mob/<id>/<name>.wav so SoundKey.Sfx startup preloads stay unaffected.
    public static bool ExportMobSounds(WzRoot root, IEnumerable<int> mobIds, string outDir, params string[] extraBgms)
    {
        Directory.CreateDirectory(Path.Combine(outDir, "sound"));
        foreach (string bgm in extraBgms)
        {
            var parts = bgm.Split('/');
            if (parts.Length != 2) continue;
            string path = $@"{parts[0]}.img\{parts[1]}";
            if (WzNodeUtil.ResolveUol(root.Find(@"Sound\" + path))?.Value is not Wz_Sound) continue;
            string key = SoundKey.FromBgm(bgm);
            if (!Save(root, path, Path.Combine(outDir, "sound", key + ".wav"), false)) return false;
        }
        int savedCount = 0;
        foreach (int mobId in mobIds)
        {
            var node = root.Find($@"Sound\Mob.img\{mobId}");
            if (node == null) continue;
            string mobDir = Path.Combine(outDir, "sound", "mob", mobId.ToString());
            Directory.CreateDirectory(mobDir);
            foreach (Wz_Node child in node.Nodes)
            {
                var resolved = WzNodeUtil.ResolveUol(child);
                if (resolved?.Value is not Wz_Sound { SoundType: Wz_SoundType.Mp3 }) continue;
                string file = Path.Combine(mobDir, child.Text.ToLowerInvariant() + ".wav");
                if (!Save(root, $@"Mob.img\{mobId}\{child.Text}", file, true)) return false;
                savedCount++;
            }
        }
        Console.WriteLine($"mob sound: exported {savedCount} wav files");
        return true;
    }

    private static bool Save(WzRoot root, string path, string file, bool trim)
    {
        var node = WzNodeUtil.ResolveUol(root.Find(@"Sound\" + path));
        var sound = node?.Value as Wz_Sound;
        if (sound == null)
        {
            Console.WriteLine($"sound {path} not found");
            return false;
        }
        if (sound.SoundType != Wz_SoundType.Mp3)
        {
            Console.WriteLine($"sound {path} is {sound.SoundType}, not Mp3");
            return false;
        }
        byte[]? mp3 = sound.ExtractSound();
        if (mp3 == null || mp3.Length == 0)
        {
            Console.WriteLine($"sound {path} has no data");
            return false;
        }
        byte[] wav;
        try
        {
            wav = ToWav(mp3, trim);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or InvalidDataException) // the decoder failed on this file
        {
            Console.WriteLine($"sound {path} cannot be decoded: {ex.Message}");
            return false;
        }
        File.WriteAllBytes(file, wav);
        Console.WriteLine($"sound {Path.GetFileName(file)} {wav.Length / 1024}KB");
        return true;
    }

    // The Windows Media Foundation decoder turns the MP3 into PCM. The
    // managed NLayer decoder was wrong on these files: it lost the bit
    // reservoir and filled parts of a track with noise.
    private static byte[] ToWav(byte[] mp3, bool trim)
    {
        string tmp = Path.Combine(Path.GetTempPath(), $"mushtown-{Guid.NewGuid():N}.mp3");
        try
        {
            File.WriteAllBytes(tmp, mp3);
            using var reader = new MediaFoundationReader(tmp);
            using var pcm = new MemoryStream();
            reader.CopyTo(pcm);
            byte[] data = pcm.ToArray();
            if (trim) data = TrimLeadingSilence(data, reader.WaveFormat.Channels);
            return Wav(data, reader.WaveFormat.SampleRate, reader.WaveFormat.Channels);
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    // Our own 44-byte header: the client reads the channels and the rate
    // from it and plays the rest as PCM16.
    private static byte[] Wav(byte[] data, int rate, int channels)
    {
        using var wav = new MemoryStream();
        using (var w = new BinaryWriter(wav, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write(new byte[] { 0x52, 0x49, 0x46, 0x46 }); // "RIFF"
            w.Write(data.Length + 36);
            w.Write(new byte[] { 0x57, 0x41, 0x56, 0x45 }); // "WAVE"
            w.Write(new byte[] { 0x66, 0x6d, 0x74, 0x20 }); // "fmt "
            w.Write(16);
            w.Write((short)1); // PCM
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * channels * 2);
            w.Write((short)(channels * 2));
            w.Write((short)16);
            w.Write(new byte[] { 0x64, 0x61, 0x74, 0x61 }); // "data"
            w.Write(data.Length);
            w.Write(data);
        }
        return wav.ToArray();
    }

    // MP3 encoder padding decodes to ~25ms of near-silence up front (1105
    // samples). One-shot effects feel late with it (hover especially), so
    // trim leading frames under -44dB. Music keeps its bytes (loop timing
    // stays untouched).
    private static byte[] TrimLeadingSilence(byte[] data, int channels)
    {
        int frame = channels * 2, at = 0;
        while (at + frame <= data.Length)
        {
            bool quiet = true;
            for (int c = 0; c < channels; c++)
                if (Math.Abs(BitConverter.ToInt16(data, at + c * 2)) >= 200) { quiet = false; break; }
            if (!quiet) break;
            at += frame;
        }
        return at == 0 ? data : data[at..];
    }
}
