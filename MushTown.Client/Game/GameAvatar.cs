using MushTown.Shared;

namespace MushTown.Client;

// Doll asset loading: 43 skins sharing one body outline, the gear parts,
// and the hair / face part sets that replace the baked defaults.
public partial class MushTownGame
{
    private void LoadDollAssets(List<int> artGears)
    {
        foreach (string action in Net.Actions)
        {
            var first = LoadBody(action, 0);
            _charas[(0, action)] = first;
            _delays[(0, action)] = first.Frames.Select(f => f.Delay).ToList();
            for (int skin = 1; skin < CharaSlot.SkinCount; skin++)
            {
                var body = LoadBody(action, skin);
                if (body.Frames.Count != first.Frames.Count)
                    throw new InvalidDataException(
                        $"skin {skin} {action} has {body.Frames.Count} frames, want {first.Frames.Count}");
                _charas[(skin, action)] = body;
                _delays[(skin, action)] = body.Frames.Select(f => f.Delay).ToList();
            }
            foreach (int id in artGears) // tests may preload specific gear ids; startup passes an empty list and loads on demand
                GetGearArt(id, action);
        }
        ScanAvatarPartDirs("hair", _hairDirs);
        ScanAvatarPartDirs("face", _faceDirs);
    }

    private static readonly string[] MenuDollActions = { "stand1", "walk1" };
    private static readonly string[] SetupDollActions = { "stand1" };

    // Lazily loads and caches one exported gear's action JSON. Unknown or icon-only
    // items return null; missing alert/ghoststand files fall back to stand1; any
    // other missing file for a HasArt item fails loud on first demand.
    private CharaData? GetGearArt(int id, string action)
    {
        string imgId = id.ToString("D8");
        var key = (imgId, action);
        if (_gear.TryGetValue(key, out var cached)) return cached;
        if (_gearMissing.Contains(key)) return null;
        if (!_items.TryGetValue(id, out var def) || !def.HasArt || def.Slot == null) return null;

        string file = Path.Combine(_assetsDir, "chara", "gear", imgId, $"{action}.json");
        if (!File.Exists(file))
        {
            // Old gear exports may predate the hurt and ghost poses. They
            // fall back to stand1 in AddGearParts instead of hiding gear.
            if (action is "alert" or "ghoststand" or "sit")
            {
                _gearMissing.Add(key);
                return null;
            }
            throw new FileNotFoundException($"missing exported gear art: {imgId} {action} ({file})", file);
        }

        GearDiskLoads++;
        var gear = LoadJson<CharaData>(file);
        if (_charas.TryGetValue((0, action), out var body) && body.Frames.Count > 0 && gear.Frames.Count != body.Frames.Count)
            throw new InvalidDataException($"gear {imgId} {action} has {gear.Frames.Count} frames, want {body.Frames.Count}");
        if (gear.Frames.Any(f => f.Parts.Count == 0))
            throw new InvalidDataException($"gear {imgId} {action} has an empty frame");
        _gear[key] = gear;
        return gear;
    }

    // Every doll image one look draws in these actions: the body, the worn gear, and the hair / face sets. The caller decides
    // whether they load now (the player's own look, a menu page, a preview) or wait for the background loader (a peer arriving).
    private void EachLookImage(int skin, List<int>? worn, List<int>? cashWorn, int hair, int face, string[] actions, Action<string> add)
    {
        foreach (string action in actions)
        {
            void Gear(int id)
            {
                if (!GearDrawnInAction(id, action)) return;
                var art = GetGearArt(id, action);
                if (art == null && action is "alert" or "ghoststand" or "sit")
                    art = GetGearArt(id, "stand1");
                if (art == null) return;
                foreach (var frame in art.Frames)
                    foreach (var part in frame.Parts) add(part.Image);
            }
            foreach (var frame in _charas[(skin, action)].Frames)
                foreach (var part in frame.Parts) add(part.Image);
            if (worn != null)
                foreach (int id in worn) Gear(id);
            if (cashWorn != null)
                foreach (int id in cashWorn) Gear(id);
            if (GetHairArt(hair, action) is { } hairArt)
                foreach (var frame in hairArt.Frames)
                    foreach (var part in frame.Parts) add(part.Image);
            if (GetFaceArt(face, action) is { } faceArt)
                foreach (var frame in faceArt.Frames)
                    foreach (var part in frame.Parts) add(part.Image);
        }
        foreach (var (_, def) in ActiveMoveEffects(worn, cashWorn))
            foreach (var group in def.Groups)
                foreach (var frame in group.Frames) add(frame.Image);
    }

    // One look's doll textures loaded now (the player's own look, a menu page, a preview).
    internal void AddLookTextures(int skin, List<int>? worn, List<int>? cashWorn, int hair, int face, string[] actions)
        => EachLookImage(skin, worn, cashWorn, hair, face, actions, LoadTexture);

    // The same, handed to the background loader (a peer's look arriving): the peer draws the plain body until they are up.
    private void SubmitLookTextures(int skin, List<int>? worn, List<int>? cashWorn, int hair, int face, string[] actions)
        => EachLookImage(skin, worn, cashWorn, hair, face, actions, SubmitTexture);

    // Skin cards draw only frame zero. Trying a tone loads the moving actor separately.
    internal void LoadSkinStand1(int skin)
    {
        foreach (var part in _charas[(skin, "stand1")].Frames[0].Parts) LoadTexture(part.Image);
    }

    // One hair or face coupon's stand1 art: the cash shop's beauty cards each draw a small doll wearing it.
    internal void LoadCosmeticStand1(int cosmetic, bool face)
    {
        var art = face ? GetFaceArt(cosmetic, "stand1") : GetHairArt(cosmetic, "stand1");
        if (art == null) return;
        foreach (var frame in art.Frames)
            foreach (var part in frame.Parts) LoadTexture(part.Image);
    }

    // Menu dolls: the characters on the current page.
    private void LoadMenuAvatarTextures()
    {
        for (int cell = 0; cell < PageSlots; cell++)
            if (_save!.Slots[_page * PageSlots + cell] is { } s)
                AddLookTextures(s.Skin, s.WornIds(), s.CashWorn, s.Hair, s.Face, MenuDollActions);
    }

    // The most frames any doll has in an action: a State's frame and --frame stay below it.
    private int FrameCount(string action) => _hairDelays.Where(h => h.Key.action == action)
        .Select(h => h.Value.Count).Append(_charas[(0, action)].Frames.Count).Max();

    private CharaData LoadBody(string action, int skin)
    {
        string file = skin == 0 ? $"{action}.json" : $"{action}_s{skin}.json";
        var chara = LoadJson<CharaData>(Path.Combine(_assetsDir, "chara", "body", file));
        if (chara.Frames.Count == 0)
            throw new InvalidDataException($"character {file} has no frames");
        if (chara.Frames.Any(f => f.Delay <= 0))
            throw new InvalidDataException($"character {file} has a bad delay");
        if (chara.Frames.Any(f => f.Parts.Count == 0))
            throw new InvalidDataException($"character {file} has an empty frame");
        return chara;
    }

    // One folder per cosmetic id, validated at startup without reading any action JSON.
    private void ScanAvatarPartDirs(string kind, HashSet<string> target)
    {
        string root = Path.Combine(_assetsDir, "chara", kind);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"missing exported avatar parts: {Path.GetFullPath(root)} (run: export)");
        var dirs = Directory.GetDirectories(root);
        if (dirs.Length == 0)
            throw new InvalidDataException($"no {kind} avatar parts exported");
        target.Clear();
        foreach (string dir in dirs)
        {
            string id = Path.GetFileName(dir);
            if (!int.TryParse(id, out _))
                throw new InvalidDataException($"bad {kind} folder name {id}");
            target.Add(id);
        }
    }

    private CharaData? GetHairArt(int id, string action) =>
        GetAvatarPart("hair", id, action, _hairs, _hairDirs);

    private CharaData? GetFaceArt(int id, string action) =>
        GetAvatarPart("face", id, action, _faces, _faceDirs);

    // Lazily loads and caches one exported hair or face action JSON. Unknown ids
    // (not present in the scanned folders) return null; a known id whose action
    // file is missing or malformed fails loud on first demand. Every action must
    // match the body's frame count (or for hair, have extra frames); a face may
    // leave a back-facing frame empty.
    private CharaData? GetAvatarPart(string kind, int id, string action,
        Dictionary<(string img, string action), CharaData> target, HashSet<string> dirs)
    {
        string imgId = id.ToString("D8");
        var key = (imgId, action);
        if (target.TryGetValue(key, out var cached)) return cached;
        if (!dirs.Contains(imgId)) return null;

        string file = Path.Combine(_assetsDir, "chara", kind, imgId, $"{action}.json");
        if (!File.Exists(file))
        {
            if (action == "sit")
            {
                var fallback = GetAvatarPart(kind, id, "stand1", target, dirs);
                if (fallback != null) target[key] = fallback;
                return fallback;
            }
            throw new FileNotFoundException($"missing exported {kind} art: {imgId} {action} ({file})", file);
        }

        if (kind == "hair") HairDiskLoads++;
        else FaceDiskLoads++;

        var data = LoadJson<CharaData>(file);
        if (data.Frames.Count == 0)
            throw new InvalidDataException($"{kind} {imgId} {action} has no frames");
        if (_charas.TryGetValue((0, action), out var body) && body.Frames.Count > 0)
        {
            int bodyFrames = body.Frames.Count, frames = data.Frames.Count;
            if (frames < bodyFrames || frames > bodyFrames && kind != "hair")
                throw new InvalidDataException($"{kind} {imgId} {action} has {frames} frames, want {bodyFrames}");
            // Extra jump frames run round in the air, from 0 at the take-off: each for its exported delay, or less, so
            // that one flat jump shows them all. In any other action the extra frames are not drawn.
            if (kind == "hair" && frames > bodyFrames && action == "jump")
                _hairDelays[key] = data.Frames
                    .Select(f => Math.Min(f.Delay, (int)MathF.Round(PlayerMover.FlatJumpMs / frames))).ToList();
        }
        target[key] = data;
        return data;
    }
}
