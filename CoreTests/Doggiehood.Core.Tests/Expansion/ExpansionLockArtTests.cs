using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Doggiehood.Core.Art;
using Doggiehood.Core.Expansion;
using Doggiehood.Core.Ui;
using Doggiehood.Core.World;
using NUnit.Framework;

namespace Doggiehood.Core.Tests.Expansion
{
    /// <summary>#959 (the invariant): the expansion lock's look is always a
    /// drawn sprite chosen by affordability. An affordable lock is the gold
    /// drawing and an unaffordable one the grey drawing, in both themes; the
    /// game never recolours, tints or dims a lock to show the can't-afford
    /// state, so no colour is part of the choice.</summary>
    public class ExpansionLockArtTests
    {
        private static ExpansionIndicatorState State(bool affordable) =>
            new ExpansionIndicatorState(new GridPoint(0f, 0f), affordable);

        [Test]
        public void AnAffordableLock_IsTheGoldDrawing_AnUnaffordableOne_TheGreyDrawing()
        {
            Assert.That(ExpansionLockArt.MarkerFor(State(true)), Is.EqualTo(UiMarker.LockGold));
            Assert.That(ExpansionLockArt.MarkerFor(State(false)), Is.EqualTo(UiMarker.LockGrey));
        }

        [Test]
        public void InBothThemes_TheChoiceResolvesToThatThemesGoldAndGreyExports()
        {
            foreach (var theme in UiThemeRegistry.All)
            {
                Assert.That(UiChromeKit.Marker(theme, ExpansionLockArt.MarkerFor(State(true))).ResourcePath,
                    Does.EndWith(UiThemeRegistry.SaveKey(theme) + "/lock-gold"), theme.ToString());
                Assert.That(UiChromeKit.Marker(theme, ExpansionLockArt.MarkerFor(State(false))).ResourcePath,
                    Does.EndWith(UiThemeRegistry.SaveKey(theme) + "/lock-grey"), theme.ToString());
            }
        }

        [Test]
        public void TheKenneyLockAndItsTwoTints_AreRetired()
        {
            Assert.That(typeof(Palette).GetField("ExpansionIndicatorAffordableHex"), Is.Null,
                "the gold lock is drawn, not tinted");
            Assert.That(typeof(Palette).GetField("ExpansionIndicatorLockedHex"), Is.Null,
                "the grey lock is drawn, not tinted");

            var kenneyLock = Path.Combine(RepoRoot(), "Assets", "Art", "UI", "ExpansionIndicator", "Resources", "locked.png");
            Assert.That(File.Exists(kenneyLock), Is.False, "nothing loads the Kenney padlock any more");
            Assert.That(File.Exists(kenneyLock + ".meta"), Is.False);
        }

        private static string RepoRoot([CallerFilePath] string f = null) =>
            Path.GetFullPath(Path.Combine(Path.GetDirectoryName(f), "..", "..", ".."));

        [Test]
        public void NoTintValue_IsPartOfTheMapping()
        {
            var colourTypes = new[] { typeof(ColorRgb), typeof(string), typeof(float) };
            var members = typeof(ExpansionLockArt).GetMembers(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);

            foreach (var method in members.OfType<MethodInfo>())
            {
                Assert.That(colourTypes, Does.Not.Contain(method.ReturnType), method.Name + " must not return a colour");
            }

            Assert.That(members.OfType<FieldInfo>(), Is.Empty, "no tint constant lives beside the choice");
            Assert.That(typeof(UiKitSprite).GetProperties().Select(p => p.PropertyType), Has.No.Member(typeof(ColorRgb)),
                "a catalog sprite carries no tint either");
        }
    }
}
