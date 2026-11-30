using System.Linq;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.World
{
    /// <summary>#966: the theme choice is the one new save line, defaults to
    /// Collar & Tag, and is the only thing a theme switch touches.</summary>
    public class SaveThemeTests
    {
        private const string LegacySave = "version=1\ncoins=250\nonboarded=1\nrewardChain=Done\n";

        [Test]
        public void NewGame_ThemeIsCollarAndTag()
        {
            Assert.That(GameState.CreateNew().Theme, Is.EqualTo(UiThemeId.CollarAndTag));
        }

        [Test]
        public void Codec_RoundTripsTheThemeChoice()
        {
            var state = GameState.CreateNew();
            state.SetTheme(UiThemeId.JellyToybox);

            var loaded = SaveCodec.Load(SaveCodec.Save(state));

            Assert.That(loaded.Theme, Is.EqualTo(UiThemeId.JellyToybox));
        }

        [Test]
        public void SaveWithNoThemeLine_LoadsAsCollarAndTag()
        {
            Assert.That(SaveCodec.Load(LegacySave).Theme, Is.EqualTo(UiThemeId.CollarAndTag));
        }

        [Test]
        public void SaveWithAnUnknownThemeKey_LoadsAsCollarAndTag()
        {
            Assert.That(SaveCodec.Load(LegacySave + "theme=candy-cottage\n").Theme, Is.EqualTo(UiThemeId.CollarAndTag));
        }

        // Invariant — Switching theme never changes gameplay or any saved state other than the theme choice.
        [Test]
        public void SwitchingTheme_ChangesNothingInTheSave_ExceptTheThemeLine()
        {
            var state = GameState.CreateNew();
            var before = SaveCodec.Save(state).Split('\n');

            state.SetTheme(UiThemeId.JellyToybox);
            var after = SaveCodec.Save(state).Split('\n');

            var changed = before.Zip(after, (b, a) => new { b, a }).Where(p => p.b != p.a).ToList();
            Assert.That(after.Length, Is.EqualTo(before.Length));
            Assert.That(changed.Count, Is.EqualTo(1));
            Assert.That(changed[0].b, Does.StartWith("theme="));
            Assert.That(changed[0].a, Does.StartWith("theme="));
        }
    }
}
