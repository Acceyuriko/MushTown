using WzComparerR2.WzLib;

namespace MushTown.Exporter;

// The equipment window art (UIEquip.img): the two 366x444 frames, the
// Equipment / Pet tabs, the Decoration tabs, the five page canvases and the
// buttons. The file names match MushTown.Client/Panels/HudEquip.cs.
public static partial class Export
{
    public static bool ExportEquipUi(WzRoot ui, string outDir)
    {
        var files = new List<(string node, string file)>
        {
            ("UIEquip.img/Equip/main/backgrnd", "equip_bg.png"),
            ("UIEquip.img/Deco/main/backgrnd", "deco_bg.png"),
            ("UIEquip.img/Equip/EquipTab/canvas:equip", "equip_panel.png"),
            ("UIEquip.img/Equip/PetTab/canvas:pet", "equip_pet.png"),
            // The Pet page's three empty-slot parts (42x42; the 14 SlotName nodes share these three pictures).
            ("UIEquip.img/Equip/PetTab/SlotName/Pet1", "equip_petlabel_pet.png"),
            ("UIEquip.img/Equip/PetTab/SlotName/114", "equip_petlabel_acc.png"),
            ("UIEquip.img/Equip/PetTab/SlotName/Skill1_1", "equip_petlabel_skill.png"),
            ("UIEquip.img/Deco/CoordiTab/canvas:coordi", "deco_panel.png"),
            ("UIEquip.img/Deco/AndroidTab/canvas:and", "deco_android.png"),
            ("UIEquip.img/Deco/DamageSkinTab/canvas:and", "deco_damage.png"),
            ("UIEquip.img/Equip/EquipTab/canvas:disabled", "equip_disabled.png"), // the red lock over a blocked Bottom box
            // The part-name art on every empty slot (42x42, same cell art).
            ("UIEquip.img/Equip/EquipTab/SlotName/1", "equip_slot_hat.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/2", "equip_slot_face_acc.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/3", "equip_slot_eye_acc.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/4", "equip_slot_earrings.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/5", "equip_slot_top.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/6", "equip_slot_bottom.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/7", "equip_slot_shoes.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/8", "equip_slot_gloves.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/9", "equip_slot_cape.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/10", "equip_slot_secondary.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/11", "equip_slot_weapon.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/12", "equip_slot_ring.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/17", "equip_slot_pendant.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/21", "equip_slot_medal.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/22", "equip_slot_belt.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/23", "equip_slot_shoulder.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/26", "equip_slot_pocket.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/27", "equip_slot_android.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/28", "equip_slot_heart.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/29", "equip_slot_badge.png"),
            ("UIEquip.img/Equip/EquipTab/SlotName/30", "equip_slot_emblem.png"),
            // The totem window (T-20261208121122): its 198x127 canvas (the TOTEM title and three empty cells baked in) and the part-name art of the three cells.
            ("UIEquip.img/Equip/EquipTab/totemEquip/canvas:totem", "equip_totem.png"),
            ("UIEquip.img/Equip/EquipTab/totemEquip/SlotName/5000", "equip_slot_totem1.png"),
            ("UIEquip.img/Equip/EquipTab/totemEquip/SlotName/5001", "equip_slot_totem2.png"),
            ("UIEquip.img/Equip/EquipTab/totemEquip/SlotName/5002", "equip_slot_totem3.png"),
            ("UIEquip.img/Deco/CoordiTab/SlotName/hair", "equip_slot_hair.png"),
            ("UIEquip.img/Deco/CoordiTab/SlotName/face", "equip_slot_face.png"),
            ("UIEquip.img/Deco/CoordiTab/SlotName/skin", "equip_slot_skin.png"),
            // Damage Skins page: the current-skin frame, the empty-cell cover
            // and the three bottom/right buttons.
            ("UIEquip.img/Deco/DamageSkinTab/Activated", "deco_dmg_activated.png"),
            ("UIEquip.img/Deco/DamageSkinTab/disabled", "deco_dmg_disabled.png"),
        };
        foreach ((string button, string file) in new[]
        {
            ("button:regist", "deco_dmg_regist"),
            ("button:gather", "deco_dmg_gather"),
            ("button:faq", "deco_dmg_faq"),
        })
        {
            foreach ((string state, string suffix) in new[]
            {
                ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"), ("disabled", "_d"),
            })
                files.Add(($"UIEquip.img/Deco/DamageSkinTab/{button}/{state}/0", $"{file}{suffix}.png"));
        }
        // The DamageSkinTab/scroll:list only points at Basic.img/VScr22 (path node).
        // The SYMBOL button at the bottom right of the page opens the Arcane Equipment window (T-20261114000522). It is never
        // disabled, so its disabled art is not exported.
        foreach ((string state, string suffix) in new[]
        {
            ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p"),
        })
        {
            files.Add(($"UIEquip.img/Equip/EquipTab/button:symbol/{state}/0", $"equip_symbol{suffix}.png"));
            // The other buttons have the three states too (T-20261211092222): the Decorations / Equipment switch and the close X (the Deco page shares the Equip close art: the WZ
            // files are byte for byte the same), and the totem button (the art says VALUABLE). The disabled art is not exported.
            files.Add(($"UIEquip.img/Equip/EquipTab/button:DecoUI/{state}/0", $"equip_deco{suffix}.png"));
            files.Add(($"UIEquip.img/Deco/CoordiTab/button:EquipUI/{state}/0", $"deco_equip{suffix}.png"));
            files.Add(($"UIEquip.img/Equip/main/button:close/{state}/0", $"equip_close{suffix}.png"));
            files.Add(($"UIEquip.img/Equip/EquipTab/button:totem/{state}/0", $"equip_totem_btn{suffix}.png"));
        }
        // The buttons the pages have in the WZ and the project gives no job (T-20261211110132): they draw and change with the mouse, a click does nothing. The names match
        // the keys of layouts/panel-equip.json (<name>X/Y/W/H) and the art equip_btn_<name>_n/_h/_p.png; the three preset buttons also carry the checked art (_c). The Pet page's
        // PetCureClose shares PetCureOpen's place (one or the other) and is not exported. The disabled art is not exported.
        foreach ((string node, string name) in new[]
        {
            ("Equip/EquipTab/button:titleSkin", "titleSkin"),
            ("Equip/EquipTab/button:preset1", "preset1"),
            ("Equip/EquipTab/button:preset2", "preset2"),
            ("Equip/EquipTab/button:preset3", "preset3"),
            ("Equip/EquipTab/button:presetApplication", "presetApply"),
            ("Equip/PetTab/button:Exception", "petPouch"),
            ("Equip/PetTab/button:HpUP", "hpUp"),
            ("Equip/PetTab/button:HpDown", "hpDown"),
            ("Equip/PetTab/button:MpUP", "mpUp"),
            ("Equip/PetTab/button:MpDown", "mpDown"),
            ("Equip/PetTab/button:PetCureOpen", "petCure"),
            ("Deco/CoordiTab/button:CoordiPreset", "coordiPreset"),
            ("Deco/CoordiTab/button:BeautyRoom", "beautySalon"),
            ("Deco/CoordiTab/button:EffectSetting", "effectSetting"),
            ("Deco/AndroidTab/button:Shop", "androidShop"),
        })
        {
            foreach ((string state, string suffix) in new[] { ("normal", "_n"), ("mouseOver", "_h"), ("pressed", "_p") })
                files.Add(($"UIEquip.img/{node}/{state}/0", $"equip_btn_{name}{suffix}.png"));
            if (name.StartsWith("preset") && name != "presetApply")
                files.Add(($"UIEquip.img/{node}/checked/0", $"equip_btn_{name}_c.png"));
        }
        files.Add(("Basic.img/VScr22/enabled/base", "deco_dmg_scroll_base.png"));
        for (int t = 0; t < 3; t++)
            files.Add(($"Basic.img/VScr22/enabled/thumb{t}", $"deco_dmg_scroll_thumb{t}.png"));
        for (int t = 0; t < 2; t++)
        {
            files.Add(($"UIEquip.img/Equip/main/tab:detailTab/normal/{t}", $"equip_tab_n{t}.png"));
            files.Add(($"UIEquip.img/Equip/main/tab:detailTab/selected/{t}", $"equip_tab_s{t}.png"));
        }
        for (int t = 0; t < 3; t++)
        {
            files.Add(($"UIEquip.img/Deco/main/tab:detailTab/normal/{t}", $"deco_tab_n{t}.png"));
            files.Add(($"UIEquip.img/Deco/main/tab:detailTab/selected/{t}", $"deco_tab_s{t}.png"));
        }
        foreach ((string node, string file) in files)
            if (!UiPng.Save(ui, node, Path.Combine(outDir, "ui", file)))
                return false;
        // The two pet skill icons shown in the two PET SKILL cells (Item/Cash/0519.img, 32x32, drawn at +5,+5).
        var items = WzRoot.LoadCategory(ExporterPaths.DataDir, "Item");
        if (!UiPng.Save(items, "Item", "Cash/0519.img/05190001/info/icon", Path.Combine(outDir, "ui", "equip_petskill_autohp.png")) ||
            !UiPng.Save(items, "Item", "Cash/0519.img/05190002/info/icon", Path.Combine(outDir, "ui", "equip_petskill_longrange.png")))
            return false;
        Console.WriteLine($"equipment: {files.Count + 2} files");
        return true;
    }
}
