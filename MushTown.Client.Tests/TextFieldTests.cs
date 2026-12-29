using Microsoft.Xna.Framework.Input;
using MushTown.Client;
using MushTown.Shared;

namespace MushTown.Client.Tests;

// The input line: the typed characters, the key repeat and the two keys the
// window reads (Enter and Escape). The field holds no art, so a bare layout
// with the defaults is enough.
[TestClass]
public class TextFieldTests
{
    [TestMethod]
    public void TextInput_FocusTransitionsAndNumericPopups_OnlySwitchWhenNeeded()
    {
        using var game = TestGame.Loaded("focus.png", new CharaSlot());
        var chat = TestGame.Get<ChatWindow>(game, "_chatWindow");
        Assert.AreEqual(false, game.TextInputChange(true));
        Assert.IsNull(game.TextInputChange(true));
        chat.FocusInput(default);
        Assert.AreEqual(true, game.TextInputChange(true));
        Assert.IsNull(game.TextInputChange(true));
        Assert.IsNull(game.TextInputChange(false));
        Assert.AreEqual(true, game.TextInputChange(true));
        TestGame.Set(game, "_shopQtyId", 2000005);
        Assert.AreEqual(false, game.TextInputChange(true));
        TestGame.Set(game, "_shopQtyId", 0);
        TestGame.Set(game, "_dropQtyMeso", true);
        Assert.IsNull(game.TextInputChange(true));
        TestGame.Set(game, "_dropQtyMeso", false);
        var vstone = TestGame.Get<VStoneWindow>(game, "_vstoneWindow");
        vstone.Show = true;
        Assert.IsNull(game.TextInputChange(true));
        vstone.Show = false;
        Assert.AreEqual(true, game.TextInputChange(true));
        var modal = new GameObject { Modal = true };
        TestGame.Get<Scene>(game, "_uiScene").Add(modal);
        Assert.AreEqual(false, game.TextInputChange(true));
        modal.Enabled = false;
        Assert.AreEqual(true, game.TextInputChange(true));
        chat.UpdateKeys(new KeyboardState(Keys.Escape), 16);
        Assert.AreEqual(false, game.TextInputChange(true));
        Assert.IsNull(game.TextInputChange(false));
        Assert.AreEqual(false, game.TextInputChange(true));
    }

    [TestMethod]
    public void TextInput_NameAndWorldSearch_FollowTheirScreenAndWindow()
    {
        using var game = TestGame.Loaded("focus.png", new CharaSlot());
        var screen = TestGame.Get<object>(game, "_screen");
        TestGame.Set(game, "_screen", Enum.Parse(screen.GetType(), "Setup"));
        TestGame.Set(game, "_focus", "name");
        Assert.AreEqual(true, game.TextInputChange(true));
        TestGame.Set(game, "_screen", screen);
        Assert.AreEqual(false, game.TextInputChange(true));
        var map = TestGame.Get<WorldMapWindow>(game, "_worldMapWindow");
        map.Show = true;
        TestGame.Call(map, "ToggleSearch");
        Assert.AreEqual(true, game.TextInputChange(true));
        map.Show = false;
        Assert.AreEqual(false, game.TextInputChange(true));

        var field = TestGame.Get<TextField>(game, "_cashUseField");
        TestGame.Set(game, "_showInv", true);
        TestGame.Set(game, "_cashUseId", 5400000);
        var scene = TestGame.Get<Scene>(game, "_uiScene");
        scene.Add((GameObject)TestGame.Call(game, "CashUsePopup")!);
        field.Focus(default);
        Assert.AreEqual(true, game.TextInputChange(true));
        scene.Add(new GameObject { Modal = true });
        Assert.AreEqual(false, game.TextInputChange(true));
    }

    [TestMethod]
    public void TextInput_CashSearch_StopsForNestedModalOrClosedShop()
    {
        using var game = TestGame.Loaded("focus.png", new CharaSlot());
        TestGame.Call(game, "LoadCashShop");
        var shop = TestGame.Get<CashShopWindow>(game, "_cashShopWindow");
        shop.Show = shop.Host.Enabled = true;
        TestGame.Get<Scene>(game, "_uiScene").Add(shop.Host);
        shop.Build();
        var field = (TextField)typeof(CashShopWindow).GetField("_searchField",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(shop)!;
        field.Focus(default);
        Assert.AreEqual(true, game.TextInputChange(true));
        var checkout = new GameObject { Modal = true };
        shop.Host.AddChild(checkout);
        Assert.AreEqual(false, game.TextInputChange(true));
        checkout.Enabled = false;
        Assert.AreEqual(true, game.TextInputChange(true));
        shop.Show = false;
        Assert.AreEqual(false, game.TextInputChange(true));
    }

    private static TextField Focused()
    {
        var field = new TextField(new PanelLayout());
        field.Focus(new KeyboardState());
        return field;
    }

    // One frame per call, 40 ms each, with A held down.
    private static void Hold(TextField field, int frames)
    {
        for (int i = 0; i < frames; i++) field.Read(new KeyboardState(Keys.A), 40);
    }

    [TestMethod]
    public void Read_TypesThePressedKeys()
    {
        var field = Focused();
        field.Read(new KeyboardState(Keys.H, Keys.I), 16);
        Assert.AreEqual("hi", field.Text); // the keys of one frame type in the order the state lists them
    }

    [TestMethod]
    public void Read_TypesUppercaseAndUnderscore()
    {
        var field = Focused();
        field.Read(new KeyboardState(Keys.LeftShift, Keys.A), 16);
        field.Read(new KeyboardState(), 16);
        field.Read(new KeyboardState(Keys.OemMinus), 16);
        field.Read(new KeyboardState(), 16);
        field.Read(new KeyboardState(Keys.LeftShift, Keys.OemMinus), 16);
        Assert.AreEqual("A-_", field.Text);
    }

    [TestMethod]
    public void Type_ReplaceOnTypeReplacesTheDefaultOnce()
    {
        var field = Focused();
        field.SetText("1");
        field.ReplaceOnType = true;
        field.Read(new KeyboardState(Keys.D5), 16);
        Assert.AreEqual("5", field.Text);
        field.Read(new KeyboardState(), 16); // the key comes up
        field.Read(new KeyboardState(Keys.D2), 16);
        Assert.AreEqual("52", field.Text);
    }

    // A held key types once, then waits 400 ms and repeats every 40 ms.
    [TestMethod]
    public void Read_RepeatsAHeldKeyAfterTheDelay()
    {
        var field = Focused();
        Hold(field, 1);
        Assert.AreEqual("a", field.Text);
        Hold(field, 8); // 360 ms in: still one
        Assert.AreEqual("a", field.Text);
        Hold(field, 1); // 400 ms: the second
        Assert.AreEqual("aa", field.Text);
        Hold(field, 1); // 40 ms more: the third
        Assert.AreEqual("aaa", field.Text);
    }

    [TestMethod]
    public void Read_EnterSubmitsAndEscapeLeaves()
    {
        var field = Focused();
        Assert.AreEqual(FieldKey.Submit, field.Read(new KeyboardState(Keys.Enter), 16));
        Assert.AreEqual(FieldKey.Leave, field.Read(new KeyboardState(Keys.Escape), 16));
        Assert.AreEqual("", field.Text); // neither key types
        Assert.AreEqual(FieldKey.None, field.Read(new KeyboardState(Keys.A), 16));
    }

    // The keys held when the field takes the focus are already down: the one
    // that opened the field must not type.
    [TestMethod]
    public void Focus_HeldKeysDoNotType()
    {
        var field = new TextField(new PanelLayout());
        field.Focus(new KeyboardState(Keys.A));
        field.Read(new KeyboardState(Keys.A), 16);
        Assert.AreEqual("", field.Text);
    }

    [TestMethod]
    public void Read_UnfocusedFieldTakesNoKeys()
    {
        var field = Focused();
        field.Unfocus();
        field.Read(new KeyboardState(Keys.A), 16);
        Assert.AreEqual("", field.Text);
    }

    [TestMethod]
    public void Read_BackspaceDeletesTheLastCharacter()
    {
        var field = Focused();
        field.Type('a');
        field.Type('b');
        field.Read(new KeyboardState(Keys.Back), 16);
        Assert.AreEqual("a", field.Text);
        field.Read(new KeyboardState(), 16); // the key comes up: the next press counts again
        field.Read(new KeyboardState(Keys.Back), 16);
        Assert.AreEqual("", field.Text);
        field.Read(new KeyboardState(), 16);
        field.Read(new KeyboardState(Keys.Back), 16); // an empty line loses nothing
        Assert.AreEqual("", field.Text);
    }

    // Leaving and coming back must not carry the old key over: the key held
    // through the change is down, not a press waiting to repeat.
    [TestMethod]
    public void Unfocus_ThenFocus_StopsTheOldRepeat()
    {
        var field = Focused();
        Hold(field, 10); // 400 ms: the repeat has started
        Assert.AreEqual("aa", field.Text);
        field.Unfocus();
        field.Focus(new KeyboardState(Keys.A));
        Hold(field, 1);
        Assert.AreEqual("aa", field.Text);
    }

    [TestMethod]
    public void Type_DigitsOnlyAndShortLimit()
    {
        var field = Focused();
        field.DigitsOnly = true;
        field.Limit = 3;
        field.Type('a');
        field.Type('7');
        field.Type('2');
        field.Type('9');
        field.Type('5');
        Assert.AreEqual("729", field.Text);
        field.SetText("12345");
        Assert.AreEqual("123", field.Text);
    }

    [TestMethod]
    public void Type_StopsAtTheLimit()
    {
        var field = Focused();
        for (int i = 0; i < 120; i++) field.Type('a');
        Assert.AreEqual(100, field.Text.Length);
    }
}
