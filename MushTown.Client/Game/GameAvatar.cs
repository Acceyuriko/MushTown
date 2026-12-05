using MushTown.Shared;

namespace MushTown.Client;

// Doll asset loading: six skins sharing one body outline, the gear parts,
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
            foreach (int id in artGears) // wearable art: same frames as the body (delays ride the body file)
            {
                string imgId = id.ToString("D8");
                string file = Path.Combine(_assetsDir, "chara", "gear", imgId, $"{action}.json");
                // Old gear exports may predate the hurt and ghost poses. They
                // fall back to stand1 in AddGearParts instead of hiding gear.
                if (!File.Exists(file) && action is "alert" or "ghoststand") continue;
                var gear = LoadJson<CharaData>(file);
                if (gear.Frames.Count != first.Frames.Count)
                    throw new InvalidDataException($"gear {imgId} {action} has {gear.Frames.Count} frames, want {first.Frames.Count}");
                if (gear.Frames.Any(f => f.Parts.Count == 0))
                    throw new InvalidDataException($"gear {imgId} {action} has an empty frame");
                _gear[(imgId, action)] = gear;
            }
        }
        LoadAvatarParts("hair", _hairs);
        LoadAvatarParts("face", _faces);
    }

    private static readonly string[] MenuDollActions = { "stand1", "walk1" };
    private static readonly string[] SetupDollActions = { "stand1" };

    // One look's doll textures for these actions: the body, the worn gear, and the hair / face sets.
    private void AddLookTextures(int skin, List<int>? worn, List<int>? cashWorn, int hair, int face, string[] actions)
    {
        void Add(string image) => LoadTexture(image);
        foreach (string action in actions)
        {
            void Gear(int id)
            {
                if (!_gear.TryGetValue((id.ToString("D8"), action), out var art)) return;
                foreach (var frame in art.Frames)
                    foreach (var part in frame.Parts) Add(part.Image);
            }
            foreach (var frame in _charas[(skin, action)].Frames)
                foreach (var part in frame.Parts) Add(part.Image);
            if (worn != null)
                foreach (int id in worn) Gear(id);
            if (cashWorn != null)
                foreach (int id in cashWorn) Gear(id);
            if (_hairs.TryGetValue((hair.ToString("D8"), action), out var hairArt))
                foreach (var frame in hairArt.Frames)
                    foreach (var part in frame.Parts) Add(part.Image);
            if (_faces.TryGetValue((face.ToString("D8"), action), out var faceArt))
                foreach (var frame in faceArt.Frames)
                    foreach (var part in frame.Parts) Add(part.Image);
        }
    }

    // Menu dolls: the characters on the current page.
    private void LoadMenuAvatarTextures()
    {
        for (int cell = 0; cell < PageSlots; cell++)
            if (_save!.Slots[_page * PageSlots + cell] is { } s)
                AddLookTextures(s.Skin, s.Equips, s.CashWorn, s.Hair, s.Face, MenuDollActions);
    }

    // All avatar textures: every skin's body in every action, plus every gear / hair / face part.
    // Gearing up, meeting a peer or previewing a haircut / face in the cash shop draws looks no save names yet.
    private void SubmitAllAvatarTextures()
    {
        foreach (var chara in _charas.Values)
            foreach (var frame in chara.Frames)
                foreach (var part in frame.Parts) SubmitTexture(part.Image);
        foreach (var gear in _gear.Values.Concat(_hairs.Values).Concat(_faces.Values))
            foreach (var frame in gear.Frames)
                foreach (var part in frame.Parts) SubmitTexture(part.Image);
    }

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

    // One folder per cosmetic id, one json per body action. Every action must
    // have the body's frame count; a face may leave a back-facing frame empty.
    private void LoadAvatarParts(string kind, Dictionary<(string img, string action), CharaData> target)
    {
        string root = Path.Combine(_assetsDir, "chara", kind);
        if (!Directory.Exists(root))
            throw new DirectoryNotFoundException($"missing exported avatar parts: {Path.GetFullPath(root)} (run: export)");
        var dirs = Directory.GetDirectories(root);
        if (dirs.Length == 0)
            throw new InvalidDataException($"no {kind} avatar parts exported");
        foreach (string dir in dirs)
        {
            string id = Path.GetFileName(dir);
            if (!int.TryParse(id, out _))
                throw new InvalidDataException($"bad {kind} folder name {id}");
            foreach (string action in Net.Actions)
            {
                var data = LoadJson<CharaData>(Path.Combine(dir, $"{action}.json"));
                if (data.Frames.Count != _charas[(0, action)].Frames.Count)
                    throw new InvalidDataException(
                        $"{kind} {id} {action} has {data.Frames.Count} frames, want {_charas[(0, action)].Frames.Count}");
                target[(id, action)] = data;
            }
        }
    }
}
