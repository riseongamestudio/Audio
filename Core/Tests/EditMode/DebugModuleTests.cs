using NUnit.Framework;
namespace RiseOn.Audio.Tests.EditMode {
    public sealed class DebugModuleTests {
        [TestCase("3.0.0", true), TestCase("3.0.1", true), TestCase("3.1.0-preview.1", true), TestCase("3.0.0-preview.1", false), TestCase("3.0.1+build.1", true), TestCase("2.9.9", false), TestCase("4.0.0", true), TestCase("4.0.0-preview.1", true), TestCase("4.0.1+build.1", true), TestCase("4.99.99", true), TestCase("5.0.0", false), TestCase("5.0.0-preview.1", false), TestCase("2.99.99", false), TestCase("", false), TestCase(null, false), TestCase("04.0.0", false), TestCase("4.01.0", false), TestCase("invalid", false)]
        public void SettingsMatchSupportedDebugRange(string version, bool supported) { Assert.That(global::RiseOn.Audio.Editor.AudioDebugModule.Supports(version), Is.EqualTo(supported)); }
    }
}