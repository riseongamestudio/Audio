using System;
using System.Linq;
using NUnit.Framework;
using RiseOn.Audio.Editor;
namespace RiseOn.Audio.Tests.EditMode {
    public class AiProviderTests {
        [Test] public void ValidConfigurationHasNoInventedIssue() {
            Assert.That(AudioIssueProvider.Describe(Array.Empty<string>()), Is.Empty);
        }
        [Test] public void MissingSetupUsesOriginalBuildPolicy() {
            var issue = AudioIssueProvider.Describe(null).Single();
            Assert.That(issue.id, Is.EqualTo("audio/setup-missing/setup/all"));
            Assert.That(issue.blocking, Is.True);
            Assert.That(issue.edit, Is.Null); Assert.That(issue.fixes, Is.Empty);
        }
        [Test] public void PrivateValidatorDetailsCollapseToStableSafeIssue() {
            var first = AudioIssueProvider.Describe(new[] { "private-key exception profile /private/path", "another" }).Single();
            var second = AudioIssueProvider.Describe(new[] { "changed details" }).Single();
            Assert.That(first.id, Is.EqualTo(second.id)); Assert.That(first.message, Is.EqualTo(second.message));
            Assert.That(first.message, Does.Not.Contain("private"));
            Assert.That(first.edit, Is.Null); Assert.That(first.fixes, Is.Empty);
        }
    }
}