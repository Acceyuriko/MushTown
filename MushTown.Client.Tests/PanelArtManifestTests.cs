using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// T-20261221233534 A4: a panel that loads its own art in Build must load every key it draws.
// Live play reads only the loaded cache (a miss is the invisible 1x1 fallback), while a shot
// loads on first read and would hide a missing load — the mobgage bug. These build the windows
// in the live-frame environment (empty ShotOptions, quiet) and assert the cache holds each key.
[TestClass]
public sealed class PanelArtManifestTests
{
    private static string AssetsDir()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); ; d = d.Parent!)
        {
            if (File.Exists(Path.Combine(d.FullName, "assets", "ui", "enchfx", "fx.json"))) return Path.Combine(d.FullName, "assets");
            if (d.Parent == null) Assert.Inconclusive("no exported assets above the test output: this check needs the repo");
        }
    }

    private static TextureCache Textures(MushTownGame game) =>
        TestGame.Get<TextureResources>(game, "_resources").Textures;

    // The party HP panel (HudPartyHp): its Build list is inline and its rows draw the bar,
    // graduation, gauge and leader marks as separate literals — all must be loaded.
    [TestMethod]
    public void PartyHpWindow_Build_LoadsEveryKeyItDraws()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        TestGame.Get<PartyHpWindow>(game, "_partyHpWindow").Build();
        var tex = Textures(game);
        foreach (string f in new[]
        {
            "party_hp_nw.png", "party_hp_ne.png", "party_hp_sw.png", "party_hp_se.png",
            "party_hp_n.png", "party_hp_s.png", "party_hp_w.png", "party_hp_e.png", "party_hp_c.png",
            "party_hp_bar.png", "party_hp_graduation.png", "party_hp_gauge.png",
            "party_hp_leader0.png", "party_hp_leader1.png",
        })
            Assert.IsTrue(tex.ContainsKey("ui/" + f), $"party HP art not loaded by Build: ui/{f}");
    }

    // The boss window (HudBoss): LoadArt's fixed list and the five difficulty pairs must all
    // be in the cache after Build. (The per-row and selected-mob keys load in the same method
    // for exactly the rows drawn; the fixed list is what drifts silently.)
    [TestMethod]
    public void BossWindow_Build_LoadsItsFixedAndDiffArt()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        TestGame.Get<BossWindow>(game, "_bossWindow").Build();
        var tex = Textures(game);
        foreach (string f in new[]
        {
            "boss_bg.png", "boss_move_bg.png", "boss_tab.png", "boss_tab_recruit_n.png",
            "boss_match_n.png", "boss_match_h.png", "boss_match_p.png",
            "boss_close_n.png", "boss_close_h.png", "boss_close_p.png",
            "boss_up_n.png", "boss_up_h.png", "boss_up_p.png", "boss_up_d.png",
            "boss_down_n.png", "boss_down_h.png", "boss_down_p.png", "boss_down_d.png",
            "boss_entry_n.png", "boss_entry_h.png", "boss_entry_p.png", "boss_entry_d.png",
            "boss_enter_bottom.png",
            "chat_scroll_base_t.png", "chat_scroll_base_c.png", "chat_scroll_base_b.png",
            "chat_scroll_off_base_t.png", "chat_scroll_off_base_c.png", "chat_scroll_off_base_b.png",
            "chat_scroll_thumb0.png", "chat_scroll_thumb1.png", "chat_scroll_thumb2.png",
        })
            Assert.IsTrue(tex.ContainsKey("ui/" + f), $"boss window art not loaded by Build: ui/{f}");
        for (int n = 0; n <= 4; n++)
        {
            Assert.IsTrue(tex.ContainsKey($"ui/boss_enter_diff_{n}.png"), $"boss window art not loaded by Build: ui/boss_enter_diff_{n}.png");
            Assert.IsTrue(tex.ContainsKey($"ui/boss_enter_diff_off_{n}.png"), $"boss window art not loaded by Build: ui/boss_enter_diff_off_{n}.png");
        }
    }

    // The V Matrix window (HudVMatrix): Build loads its base art, every stem x state
    // button, the burst frames, the cell art and the digits from arrays, and each node's
    // two icons in the cell loop. This environment has no character, and the window builds
    // anyway (0 points, level 0 from a null character).
    [TestMethod]
    public void VMatrixWindow_Build_LoadsItsArrayArt()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();

        UiWindow.List.OfType<VMatrixWindow>().Last().Build();
        var tex = Textures(game);
        foreach (string art in new[] { "bg", "transform_d", "over", "box_n", "box_h", "pop_bg", "pop_cover", "res_bg" })
            Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_{art}.png"), $"vmatrix art not loaded by Build: ui/vmatrix_{art}.png");
        foreach (string stem in new[] { "close", "help", "special", "reset", "transform", "plus", "max", "init", "enhance", "cancel", "done" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" })
                Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_{stem}{state}.png"), $"vmatrix art not loaded by Build: ui/vmatrix_{stem}{state}.png");
        for (int i = 0; i < 10; i++)
            Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_fx_{i}.png"), $"vmatrix fx not loaded by Build: ui/vmatrix_fx_{i}.png");
        foreach (string cell in new[] { "job", "jobLocked", "enforce", "enforceLocked", "common", "commonLocked" })
            Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_cell_{cell}.png"), $"vmatrix cell art not loaded by Build: ui/vmatrix_cell_{cell}.png");
        foreach (string digit in new[] { "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "slash" })
            Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_num_{digit}.png"), $"vmatrix digit art not loaded by Build: ui/vmatrix_num_{digit}.png");
        foreach (var node in game.VMatrix.Nodes)
        {
            Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_node_{node.Id}.png"), $"vmatrix node icon not loaded by Build: ui/vmatrix_node_{node.Id}.png");
            Assert.IsTrue(tex.ContainsKey($"ui/vmatrix_node_{node.Id}_g.png"), $"vmatrix locked node icon not loaded by Build: ui/vmatrix_node_{node.Id}_g.png");
        }
    }

    // The world map window (HudWorldMap): Build loads its Files array. (The region picture,
    // node icons and link plates load in the same Build for the region shown; the fixed
    // array is what drifts silently.) This environment has no map committed, so a bare map
    // stands up first: the window reads its id for the left column.
    [TestMethod]
    public void WorldMapWindow_Build_LoadsItsFilesArt()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        game.RunOneFrame();
        TestGame.Get<MapSession>(game, "_mapSession").StandUp(999999999, new MapData { MapId = 999999999 });

        TestGame.Get<WorldMapWindow>(game, "_worldMapWindow").Build();
        var tex = Textures(game);
        foreach (string f in new[]
        {
            "ui/wm_frame.png", "ui/wm_info_top.png", "ui/wm_info_body.png",
            "ui/wm_cur.png", "ui/wm_select.png", "ui/wm_life_npc.png", "ui/wm_life_mob.png",
            "ui/wm_tip_line.png", "ui/wm_tip_mob.png", "ui/wm_tip_npc.png",
            "ui/tip_nw.png", "ui/tip_ne.png", "ui/tip_sw.png", "ui/tip_se.png",
            "ui/tip_n.png", "ui/tip_s.png", "ui/tip_w.png", "ui/tip_e.png", "ui/tip_c.png",
            "ui/wm_combo_n0.png", "ui/wm_combo_n1.png", "ui/wm_combo_n2.png",
            "ui/wm_combo_h0.png", "ui/wm_combo_h1.png", "ui/wm_combo_h2.png",
            "ui/wm_combo_p0.png", "ui/wm_combo_p1.png", "ui/wm_combo_p2.png",
            "ui/wm_btn_upper_n.png", "ui/wm_btn_upper_h.png", "ui/wm_btn_upper_p.png",
            "ui/wm_btn_locate_n.png", "ui/wm_btn_locate_h.png", "ui/wm_btn_locate_p.png",
            "ui/wm_btn_search_n.png", "ui/wm_btn_search_h.png", "ui/wm_btn_search_p.png",
            "ui/wm_btn_bookmark_d.png", "ui/wm_btn_navi_d.png",
            "ui/wm_premium_d.png", "ui/wm_teleport_d.png", "ui/wm_navi_d.png",
            "ui/map_x_n.png", "ui/map_x_h.png", "ui/map_x_p.png",
            "ui/wm_s_back.png",
            "ui/wm_s_go_n.png", "ui/wm_s_go_h.png", "ui/wm_s_go_p.png", "ui/wm_s_row.png",
            "ui/wm_s_map.png", "ui/wm_s_npc.png", "ui/wm_s_mob.png",
        })
            Assert.IsTrue(tex.ContainsKey(f), $"world map art not loaded by Build: {f}");
    }

    // The Use Nodestones box (HudVStone): Build's first loads are the gem animation frames
    // of the item the box is open on, so a bare Build reads Items[0] and throws — the box
    // must be opened on an item first, as a double-click in the bag opens it. A save
    // character is hung on the game and the box opens on a plain Nodestone.
    [TestMethod]
    public void VStoneWindow_Build_LoadsItsArrayArt()
    {
        _ = AssetsDir();
        UiWindow.List.Clear();
        using var game = new MushTownGame(new ShotOptions(), false, null, quiet: true);
        TestGame.EmptyInput(game);
        var chara = new SaveStore().CreateChara(0, 0, "hero", StatTables.FirePoisonMage);
        var save = new SaveData();
        save.Slots[0] = chara;
        TestGame.Get<CharaSession>(game, "_session").Save = save;
        TestGame.Get<CharaSession>(game, "_session").Slot = 0;
        Inventory.Add(chara, "use", ItemData.Nodestone, 37);
        chara.VPoints = 4875;
        game.RunOneFrame();

        var window = TestGame.Get<VStoneWindow>(game, "_vstoneWindow");
        window.Open(ItemData.Nodestone);
        window.Build();
        var tex = Textures(game);
        foreach (string art in new[] { "open_bg", "res_bg", "res_text", "res_icon", "res_unlock", "res_cover" })
            Assert.IsTrue(tex.ContainsKey($"ui/vgem_{art}.png"), $"vstone art not loaded by Build: ui/vgem_{art}.png");
        int anim = TestGame.Get<Dictionary<int, ItemData>>(game, "_items")[ItemData.Nodestone].GemAnim;
        for (int i = 0; i < VMatrixData.GemFxFrames; i++)
            Assert.IsTrue(tex.ContainsKey($"ui/vgem_fx{anim}_{i}.png"), $"vstone fx not loaded by Build: ui/vgem_fx{anim}_{i}.png");
        foreach (string stem in new[] { "confirm", "cancel", "up", "down", "max", "done" })
            foreach (string state in new[] { "_n", "_h", "_p", "_d" })
                Assert.IsTrue(tex.ContainsKey($"ui/vgem_{stem}{state}.png"), $"vstone art not loaded by Build: ui/vgem_{stem}{state}.png");
    }
}
