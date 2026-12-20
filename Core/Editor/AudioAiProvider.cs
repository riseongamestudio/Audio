using System;
using System.Collections.Generic;
using System.Linq;
using RiseOn.Core.Editor;
using UnityEditor;
namespace RiseOn.Audio.Editor {
    [InitializeOnLoad]
    internal static class AudioIssueProviderRegistration {
        static AudioIssueProviderRegistration() {
            Revision.RegisterContext("audio.authoring", AudioSetupAction.AuthoringRevision);
            var actions = new List<ICoreAction>();
            foreach (var id in new[] { AudioSetupAction.SettingsCreate, AudioSetupAction.SettingsValidate, AudioSetupAction.CatalogPreview, AudioSetupAction.CatalogApply })
                ProviderRegistry.Register<EmptyActionInput>(new AudioSetupAction(id), actions);
            ProviderRegistry.Register(new AudioIssueProvider(), actions.ToArray());
        }
    }
    internal sealed class AudioIssueProvider : IIssueProvider {
        public string Id => "audio";
        public string DisplayName => "RiseOn Audio";
        public IEnumerable<IssueDescriptor> Collect(IssueCollectContext context) {
            try {
                var settings = AudioProjectSettings.Find();
                return Describe(settings ? AudioSetupValidation.ConfigurationIssues(settings.data) : null);
            } catch { throw new InvalidOperationException("Audio setup diagnostics could not be collected. Review Audio settings locally."); }
        }
        // Aggregate private validator text. Neither exception text, catalog keys nor asset/profile data leave this boundary.
        internal static IssueDescriptor[] Describe(IEnumerable<string> configurationIssues) {
            SettingsIssue issue;
            if (configurationIssues == null) issue = new SettingsIssue(BuildTarget.NoTarget, true, "Create Audio setup in Project Settings > RiseOn > Audio.")
                .WithIdentity("setup-missing", "setup", "Create Audio setup in Project Settings > RiseOn > Audio.");
            else if (configurationIssues.Any()) issue = new SettingsIssue(BuildTarget.NoTarget, true, "Audio configuration needs attention. Review Audio settings locally.")
                .WithIdentity("configuration-invalid", "setup", "Audio configuration needs attention. Review Audio settings locally.");
            else return Array.Empty<IssueDescriptor>();
            return new[] { SettingsIssueProjection.Describe("audio", issue) };
        }
    }
}