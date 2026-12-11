using Avalonia.Input;
using NUnit.Framework;

namespace GoldenAxe.Tests;

public class KeyboardControllerTests
{
    [Test]
    public void GivenAlternativeActionKeysCheckTapsAndHeldAttack()
    {
        var keyboard = new KeyboardController();
        keyboard.SetKey(Key.A, true);
        keyboard.SetKey(Key.A, false);
        keyboard.SetKey(Key.D, true);
        keyboard.SetKey(Key.D, false);
        keyboard.SetKey(Key.S, true);
        Assert.That(keyboard.Read(), Is.EqualTo(new GameInput(Attack: true, Jump: true, Magic: true, AdvanceDialogue: true)));
        Assert.That(keyboard.Read(), Is.EqualTo(new GameInput(Attack: true)));

        keyboard.SetKey(Key.LeftCtrl, true);
        keyboard.SetKey(Key.S, false);
        keyboard.Read();
        Assert.That(keyboard.Read().Attack, Is.True);
        keyboard.SetKey(Key.LeftCtrl, false);
        keyboard.SetKey(Key.LeftShift, true);
        keyboard.SetKey(Key.D, true);
        Assert.That(keyboard.Read(), Is.EqualTo(new GameInput(Dismount: true)));
    }
}
