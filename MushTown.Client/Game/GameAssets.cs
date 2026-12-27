using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MushTown.Shared;

namespace MushTown.Client;

// Asset loading for the menu and the game: the file lists the client needs (UiFiles, MenuFiles), the defs read from assets/ at start (items, sets, cash shop, drop tables, shops, skills; each
// proves its file is there and not stale, and fails loud), and LoadMenuContent, which loads the fonts, the textures, the clips and the cursor art once the defs are in.
public partial class MushTownGame
{
    // Must match Export.cs UiFiles: every name here must be exported, or LoadTexture throws.
    // Char-select, job and setup buttons carry real 3-state art (_n/_h/_p); frame sets
    // (cs_ghost/cs_portal/cs_motes) load through LoadUiClip instead.
    private static readonly string[] UiFiles = new[]
    {
        "worldbg.png",
        "selectworld.png",
        "cs_select_n.png", "cs_select_h.png", "cs_select_p.png",
        "cs_new_n.png", "cs_new_h.png", "cs_new_p.png",
        "cs_delete_n.png", "cs_delete_h.png", "cs_delete_p.png",
        "cs_back_n.png", "cs_back_h.png", "cs_back_p.png",
        "wm_pop_top.png", "wm_pop_mid.png", "wm_pop_bottom.png", "wm_pop_yes_n.png", "wm_pop_yes_h.png", "wm_pop_yes_p.png", "wm_pop_no_n.png", "wm_pop_no_h.png", "wm_pop_no_p.png", // the delete confirm is the system popup
        "cs_board.png", "cs_pillar.png", "cs_page_bg.png", "cs_page_base.png", "cs_delglass.png",
        "cs_page_l_n.png", "cs_page_l_h.png", "cs_page_l_p.png",
        "cs_page_r_n.png", "cs_page_r_h.png", "cs_page_r_p.png",
        "cs_page_1_n.png", "cs_page_1_h.png", "cs_page_1_p.png",
        "cs_page_2_n.png", "cs_page_2_h.png", "cs_page_2_p.png",
        "cs_page_3_n.png", "cs_page_3_h.png", "cs_page_3_p.png",
        "cs_page_4_n.png", "cs_page_4_h.png", "cs_page_4_p.png",
        "cs_page_5_n.png", "cs_page_5_h.png", "cs_page_5_p.png",
        "listbg.png", "btn_make_n.png", "btn_make_h.png", "btn_make_p.png",
        "job_bg.png", "job_cover.png",
        "job_page_l.png", "job_page_r.png",
        "setupbg.png", "setup_panel.png", "setup_panel_bot.png",
        "setup_ok_n.png", "setup_ok_h.png", "setup_ok_p.png",
        "setup_cancel_n.png", "setup_cancel_h.png", "setup_cancel_p.png",
    };

    // Wooden sign art (tracked art/menu/*.png, like custom quests/): the menu
    // board plus its pill buttons. Missing file fails loud, same as exports.
    private static readonly string[] MenuFiles = new[]
    {
        "sign_top.png", "sign_mid.png", "sign_bot.png",
        "btn_blank.png", "btn_exit.png",
        "btn_astra.png", "btn_blackveil.png", "btn_crimson.png",
    };

    // Item defs (Initialize phase: the doll art loop needs the roster before
    // LoadContent runs). The scan is the roster: every item/*.json and
    // cashitem/*.json loads, normal consumables slot the USE tab, cash items
    // slot CASH/DEC later, the rest the EQUIP tab, both in id order. Boot
    // checks fail loud on stale jsons.
    private static void RequireExportDir(string dir)
    {
        if (!Directory.Exists(dir))
            throw new FileNotFoundException(
                $"missing exported dir: {Path.GetFullPath(dir)} (run: dotnet run --project MushTown.Exporter -- export)", dir);
    }

    private readonly Dictionary<int, ChairData> _chairs = new();
    internal IReadOnlyDictionary<int, ChairData> Chairs => _chairs;

    // Manifest first: the ship list every scan-loaded def set proves against.
    private void LoadManifest()
    {
        _manifest = LoadJson<ManifestData>(Path.Combine(_assetsDir, "manifest.json"));
    }

    private void LoadItemDefs()
    {
        string dir = Path.Combine(_assetsDir, "item");
        RequireExportDir(dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var item = LoadJson<ItemData>(f);
            _items[item.ItemId] = item;
        }
        string setDir = Path.Combine(_assetsDir, "set");
        RequireExportDir(setDir);
        foreach (string f in Directory.GetFiles(setDir, "*.json"))
        {
            var set = LoadJson<SetData>(f);
            _sets[set.Id] = set;
        }
        string cashDir = Path.Combine(_assetsDir, "cashitem");
        RequireExportDir(cashDir);
        foreach (string f in Directory.GetFiles(cashDir, "*.json"))
        {
            var item = LoadJson<ItemData>(f);
            _items[item.ItemId] = item;
        }
        for (int skin = 0; skin < CharaSlot.SkinCount; skin++)
        {
            int id = ItemData.SkinItem(skin);
            _items[id] = new ItemData
            {
                ItemId = id,
                Cash = true,
                Cosmetic = id,
                Name = ItemData.SkinName(skin),
                Desc = "Permanent. Equip from DEC to change skin for free.",
                Image = $"chara/body/stand1/0_{HeadImgId(skin)}_head.png",
            };
        }
        _potions = _items.Values.Where(d => d.Slot == null && !d.Cash && d.DamageSkin == 0 && d.VPoints == 0 && d.Arc == 0 && d.HonorExp == 0 && !d.Chair).Select(d => d.ItemId).OrderBy(id => id).ToList(); // an Arcane Symbol or chair is not a potion
        _equips = _items.Values.Where(d => d.Slot != null && !d.Cash).Select(d => d.ItemId).OrderBy(id => id).ToList();
        foreach (int id in _manifest.Potions.Concat(_manifest.VStones).Concat(_manifest.Equips).Concat(_manifest.CashItems)) // the ship list proves complete: listed but unscanned fails here
            if (!_items.ContainsKey(id))
                throw new InvalidDataException($"manifest lists item {id} with no exported def");
        foreach (int id in SaveStore.NewCharaGemstones.Append(ItemData.Nodestone)) // every new character starts with Nodestones and one of each gemstone: an old assets/ lacks the defs
            if (!_items.ContainsKey(id))
                throw new InvalidDataException($"V point item {id} has no exported def (rerun export)");
        foreach (int id in ItemData.StarterEquips) // the starter kit must be exported: an old assets/ lacks it
            if (!_items.ContainsKey(id))
                throw new InvalidDataException($"starter equip {id} has no exported def (rerun export)");
        foreach (int id in ArcaneSymbol.ItemIds) // the six Arcane Symbols (T-20261114000523): the drop needs their defs
            if (!_items.ContainsKey(id))
                throw new InvalidDataException($"Arcane Symbol {id} has no exported def (rerun: dotnet run --project MushTown.Exporter -- symbols)");
        foreach (int skin in _manifest.DamageSkins) // a listed skin needs its numbers and a coupon that gives it
        {
            if (!File.Exists(Path.Combine(_assetsDir, "effect", $"dmg{skin}.json")))
                throw new InvalidDataException($"manifest lists damage skin {skin} with no effect/dmg{skin}.json");
            if (!_items.Values.Any(d => d.DamageSkin == skin))
                throw new InvalidDataException($"manifest lists damage skin {skin} with no coupon def");
        }
        foreach (var (id, item) in _items)
        {
            if (item.SetId != 0 && !_sets.ContainsKey(item.SetId)) // the tooltip reads the set table
                throw new InvalidDataException($"item {id} names set {item.SetId} with no set/{item.SetId}.json (rerun export)");
            if (item.Slot != null && item.Category == "") // old jsons have no category line
                throw new InvalidDataException($"equip {id} has no category (rerun export)");
            if (item.Slot != null) // equips: every known slot has a box; rings name a plate
            {
                if (!EquipSlots.KnownSlots.Contains(item.Slot))
                    throw new InvalidDataException($"equip {id} has a bad slot");
                if (item.Slot == "Ri" && item.Cash && item.NameTag == 0 && item.ChatBalloon == 0) // cash rings need a plate or balloon; ordinary equip rings (e.g. Gollux) have neither
                    throw new InvalidDataException($"equip {id} has no nametag");
                if (ItemData.BeginnerImgs.ContainsKey(item.Slot) && !item.HasArt &&
                    item is not { ItemId: ItemData.TransparentShoes, Slot: "So", Cash: true } &&
                    item is not { ItemId: ItemData.TransparentWeapon, Slot: "Wp", Cash: true })
                    throw new InvalidDataException($"equip {id} has no art");
            }
            if (item.Name == "") // pre-name jsons would print blank labels
                throw new InvalidDataException($"item {id} has no name");
        }
        LoadChairs();
    }

    private void LoadChairs()
    {
        _chairs.Clear();
        string dir = Path.Combine(_assetsDir, "chair");
        if (!Directory.Exists(dir))
        {
            if (_items.Values.Any(i => i.Chair))
                throw new FileNotFoundException(
                    $"missing exported chair dir: {Path.GetFullPath(dir)} (run: dotnet run --project MushTown.Exporter -- chairs)", dir);
            return;
        }
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var chair = LoadJson<ChairData>(f);
            if (chair.Layers.Count == 0)
                throw new InvalidDataException($"chair {chair.ItemId} has no layers");
            foreach (var layer in chair.Layers)
                foreach (var frame in layer.Frames)
                {
                    string png = Path.Combine(_assetsDir, frame.Image);
                    if (!File.Exists(png))
                        throw new FileNotFoundException($"chair {chair.ItemId} missing frame art: {png}", png);
                }
            _chairs[chair.ItemId] = chair;
        }
        foreach (var item in _items.Values.Where(i => i.Chair))
            if (!_chairs.ContainsKey(item.ItemId))
                throw new InvalidDataException($"chair item {item.ItemId} has no chair/{item.ItemId}.json (run: dotnet run --project MushTown.Exporter -- chairs)");
    }

    private void LoadCashShop()
    {
        _cashShop = LoadJson<CashShopCatalog>(Path.Combine(_assetsDir, "cashshop", "catalog.json"));
        if (_cashShop.Version != CashShopCatalog.CurrentVersion)
            throw new InvalidDataException("cash shop catalog is old (rerun: dotnet run --project MushTown.Exporter -- panel cashshop)");
        if (!_cashShop.Validate(_items, out string error))
            throw new InvalidDataException(error);
    }

    // Drop tables name real items: the server rolls these ids straight into
    // Pickup, where an unknown id would crash, so boot proves them here.
    private void ValidateDropTables()
    {
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "drops");
        if (!Directory.Exists(dir))
            throw new FileNotFoundException($"missing drop tables: {Path.GetFullPath(dir)} (repo data: restore it from git)", dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var table = LoadJson<DropData>(f);
            foreach (var d in table.Items)
                if (!_items.ContainsKey(d.Item))
                    throw new InvalidDataException($"drop table {table.MobId} names item {d.Item} with no exported def (rerun export, or: MushTown.Exporter -- medals)");
        }
    }

    // Keeper stocks (shops/{npc}.json, repo data): Pio's potions today, more
    // keepers tomorrow. An NPC keeps a shop iff its file exists.
    private void LoadShops()
    {
        string dir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "shops");
        if (!Directory.Exists(dir))
            throw new FileNotFoundException($"missing shops: {Path.GetFullPath(dir)} (repo data: restore it from git)", dir);
        foreach (string f in Directory.GetFiles(dir, "*.json"))
        {
            var shop = LoadJson<ShopData>(f);
            if (shop.Npc == 0)
                throw new InvalidDataException($"shop {f} has no keeper");
            if (shop.CurrencyItemId > 0 && !_items.ContainsKey(shop.CurrencyItemId))
                throw new InvalidDataException($"shop {shop.Npc} uses currency {shop.CurrencyItemId} with no exported def");
            foreach (int id in shop.Stock) // the buy rows index defs by stock id: a missing def fails here
                if (!_items.ContainsKey(id))
                    throw new InvalidDataException($"shop {shop.Npc} stocks {id} with no exported def");
            _shops[shop.Npc] = shop;
        }
    }

    // Skill defs (Initialize phase, same reason). The WZ skills below fail loud when a tabbed skill has no def instead of drawing blank.
    private void LoadSkillDefs()
    {
        string dir = Path.Combine(_assetsDir, "skill");
        RequireExportDir(dir);
        // The Fire/Poison skills read from WZ (skill/wz/<id>.json). An old plain skill file (skill/<id>.json) is not read.
        string wzDir = Path.Combine(dir, "wz");
        RequireExportDir(wzDir);
        foreach (string f in Directory.GetFiles(wzDir, "*.json"))
        {
            var wz = LoadJson<WzSkillData>(f);
            _wzSkills[wz.SkillId] = wz;
        }
        SkillValidator.CheckAll(SkillRegistry.Default, _wzSkills); // every skill of the registry (the job pages and the hidden ones) has its json, and every json has what its skill's ExportSpec says
        // The beginner page: one row per default passive skill, in the order of the
        // Shared table (an old export fails loud).
        _passives = LoadJson<DefaultPassiveSkillData>(Path.Combine(dir, "passive", "passives.json"));
        if (!_passives.Rows.Select(r => r.Label).SequenceEqual(DefaultPassiveSkills.All.Select(p => p.Label)))
            throw new InvalidDataException("skill/passive/passives.json does not match DefaultPassiveSkills: run the exporter (panel passive)");
    }

    private void LoadMenuContent()
    {
        _ui = new UiText(GraphicsDevice, Path.Combine(_assetsDir, "fonts"));
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData(new[] { Color.White });
        foreach (string f in UiFiles) LoadTexture("ui/" + f); // a missing file fails loud here at a normal start; a --shot loads nothing here (LoadTexture returns at once), so it fails at the first read of that texture
        string selectDir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "art", "back");
        string selectBg = Path.Combine(selectDir, "charselect.png");
        if (!File.Exists(selectBg)) // select backdrop: the user's fig2 crop, tracked in art/ (not exporter output)
            throw new FileNotFoundException($"missing select art: {Path.GetFullPath(selectBg)}", selectBg);
        using (var stream = File.OpenRead(selectBg))
            _textures["back/charselect.png"] = Texture2D.FromStream(GraphicsDevice, stream);
        _ghost = LoadUiClip("cs_ghost");
        _portal = LoadUiClip("cs_portal");
        _motes = LoadUiClip("cs_motes");
        string menuDir = Path.Combine(Path.GetDirectoryName(_assetsDir)!, "art", "menu");
        foreach (string f in MenuFiles)
        {
            string path = Path.Combine(menuDir, f);
            if (!File.Exists(path))
                throw new FileNotFoundException($"missing menu art: {Path.GetFullPath(path)}", path);
            using var stream = File.OpenRead(path);
            _textures["menu/" + f] = Texture2D.FromStream(GraphicsDevice, stream);
        }
        foreach (string f in HudFiles) LoadTexture("ui/" + f);
        LoadBalloonStyles(); // the speech bubble over the character
        _jobs = LoadJson<JobListData>(Path.Combine(_assetsDir, "ui", "jobs.json")).Jobs; // class roster
        if (_jobs.Count == 0) throw new InvalidDataException("jobs.json has no classes: re-export");
        if (_shot.Job != 0) // --job <id>: the shot poses that class instead of the page default
        {
            int at = _jobs.FindIndex(j => j.Id == _shot.Job);
            if (at < 0) throw new InvalidDataException($"--job {_shot.Job} is not on the roster");
            _jobPage = at / (JobCols * JobRows);
            _jobPick = at;
        }
        else if (_shot.Screen is "job" or "setup") PickDefaultJob(); // the job and setup shots pose the class the real menu opens on (the roster loads here, after the shot setup)
        foreach (var job in _jobs) { LoadTexture(job.Card); LoadTexture(job.Name); LoadTexture(job.Mark); } // big art loads on pick
        for (int d = 0; d <= 9; d++) { LoadTexture($"ui/hud_lv{d}.png"); LoadTexture($"ui/hud_num{d}.png"); }
        foreach (var item in _items.Values) LoadTexture(item.Image); // icons for the scanned defs
        foreach (var chair in _chairs.Values) // preload all chair layer frames on live startup (no lazy loading)
            foreach (var layer in chair.Layers)
                foreach (var frame in layer.Frames)
                    LoadTexture(frame.Image);
        foreach (string f in MesoImages) LoadTexture(f); // the four ground meso tiers
        LoadNameTags(); // ring plates ride the defs above
        foreach (var wz in _wzSkills.Values)
        {
            LoadTexture(wz.Icon);
            LoadTexture(wz.Disabled);
        }
        _petSets = LoadJson<PetSetsData>(Path.Combine(_assetsDir, "pet", "set", "sets.json")).Sets; // the Buff bar's pet set icons
        foreach (var set in _petSets)
            foreach (int skill in set.Skills) LoadTexture($"pet/set/{skill}.png");
        for (int i = 0; i < MacroBook.Count; i++) LoadTexture($"ui/macro_icon{i}.png"); // the keys and the quick slots draw them
        RoundTopCorners(Tex("hud_stathilong.png"), 2, 3);
        if (_shot.Path != null && _screen == Screen.Chars)
        {
            // frozen mid-motion: Update never runs in shots
            const int ghostPose = 4, portalPose = 2, motesPose = 1;
            if (_ghost.Data.Frames.Count < ghostPose + 1 || _portal.Data.Frames.Count < portalPose + 1 || _motes.Data.Frames.Count < motesPose + 1)
                throw new InvalidDataException("select clips lost frames: re-check shot poses");
            _ghost.Frame = ghostPose;
            _portal.Frame = portalPose;
            _motes.Frame = motesPose; // the mid-cycle flash frame would white out the shot
            _walkFrame = Math.Min(1, Delays("walk1", _save!.Slots[_slot]?.Skin ?? 0).Count - 1);
            PoseMedalShot();
        }
        LoadTexture("ui/cursor.png"); // outside UiFiles (that table is plain pngs; the cursor ships origin jsons too)
        _cursorHot = LoadJson<CursorData>(Path.Combine(_assetsDir, "ui", "cursor.json"));
        LoadCursorSet(_hoverSet, "hover"); // WZ Cursor states 1 (buttons), 12 (pressed), 5 (items)
        LoadCursorSet(_clickSet, "click");
        LoadCursorSet(_itemSet, "item");
        SyncCursor(); // _cursorH starts 0, so this first call always builds
        _gfx = new UiGfx { Sb = _spriteBatch, Ui = _ui, Tex = TexByKey, Pixel = _pixel };
        PoseShotChat(); // the chat shots pose the window before the tree is built
        PoseCraC2Shot();
        BuildScreenScene();
        if (_shot.Screen == "delete") OpenDeleteConfirm();
        _contentLoaded = true;
    }

    // Every png a skill's cast can draw: its frame lists, every named art (effect, hit, ball, special, and the art that only a
    // named entry holds such as Mana Wave's slow fall) and the art of its children (a child's frames live in the child's own
    // folder: Mana Wave's slow fall, Poison Nova's burst). A repeated path is harmless: Submit/Load skip one already there.
    private static IEnumerable<string> SkillFrames(WzSkillData wz)
    {
        foreach (string f in wz.CastFrames) yield return f;
        foreach (string f in wz.HitFrames) yield return f;
        foreach (string f in wz.BallFrames) yield return f;
        foreach (string f in wz.SpecialFrames) yield return f;
        foreach (var art in wz.Art.Values) foreach (string f in art.Frames) yield return f;
        foreach (var child in wz.Children)
            foreach (var art in child.Art.Values)
                foreach (string f in art.Frames) yield return f;
    }

    // Game-only art: the menu never draws skill frames. Menu path: StartGame submits the hotkey skills' frames
    // (HotkeySkillFrames) right after the entry batch; those paths make SubmitTexture a no-op here. CLI path: there is no
    // character, so HotkeySkillFrames is empty and this is where every skill frame is submitted.
    private void SubmitGameSkillTextures()
    {
        foreach (var wz in _wzSkills.Values)
            foreach (string f in SkillFrames(wz)) SubmitTexture(f);
    }

    // The pngs of the skills on the active preset, and the hidden skills they need (Erda Shower's Erda Fountain). StartGame
    // submits them to the background loader right after the entry batch: the progress bar does not wait for them, and they
    // load before the rest of the skill frames (SubmitGameSkillTextures). A first cast the loader has not reached is
    // covered by EnsureSkillFramesLoaded.
    private List<string> HotkeySkillFrames()
    {
        var frames = new List<string>();
        if (Chara is not { } chara) return frames; // CLI sessions carry no character: no hotkeys
        var ids = new HashSet<int>(HotkeySkills(chara.ActivePreset).Keys);
        foreach (int id in ids.ToList())
            if (SkillRegistry.Default.Find(id) is { } def)
                foreach (int dep in def.ArtDependencies) ids.Add(dep);
        foreach (int id in ids)
            if (_wzSkills.TryGetValue(id, out var wz))
                frames.AddRange(SkillFrames(wz));
        return frames;
    }

    // A skill about to draw that the background loader may not have reached yet (one off the keys, a macro, a peer's cast): its
    // frames jump the queue and decode on the spot (TextureResources.LoadFramesNow). A cost only on the first cast; the paths
    // are cached afterwards.
    private void EnsureSkillFramesLoaded(int skill)
    {
        if (_resources.Loader == null) return; // shots: their textures load lazily on the first read
        if (_wzSkills.TryGetValue(skill, out var wz))
            LoadFramesNow(SkillFrames(wz).ToList());
    }

    // Wait for assets needed on the first draw; screenshots load on first read.
    private void LoadFramesNow(List<string> frames) => _resources.LoadFramesNow(frames);
}
