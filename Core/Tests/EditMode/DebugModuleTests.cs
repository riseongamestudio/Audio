using NUnit.Framework;
namespace RiseOn.Audio.Tests.EditMode {
    public sealed class DebugModuleTests {
        [TestCase("5.0.0", true), TestCase("5.0.14", true), TestCase("5.1.0-preview.1", true), TestCase("5.0.0-preview.1", false), TestCase("5.0.14+build.1", true), TestCase("4.99.99", false), TestCase("3.0.0", false), TestCase("4.0.0", false), TestCase("5.99.99", true), TestCase("6.0.0", false), TestCase("6.0.0-preview.1", false), TestCase("", false), TestCase(null, false), TestCase("05.0.0", false), TestCase("5.01.0", false), TestCase("5.0.01", false), TestCase("invalid", false)]
        public void SettingsMatchSupportedDebugRange(string version, bool supported) { Assert.That(global::RiseOn.Audio.Editor.AudioDebugModule.Supports(version), Is.EqualTo(supported)); }
    }
}