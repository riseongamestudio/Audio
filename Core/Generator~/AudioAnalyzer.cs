using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
namespace RiseOn.Audio.Generator {
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class AudioAnalyzer : DiagnosticAnalyzer {
        private static readonly DiagnosticDescriptor direct = new("AUD001", "Use RiseOn Audio ownership", "Use AudioSdk/handles and SetVolume; pause audio through IAudioPauseHandler.Pause() and dispose its handle instead of {0}", "RiseOn.Audio", DiagnosticSeverity.Warning, true);
        private static readonly ImmutableHashSet<string> exempt = ImmutableHashSet.Create("RiseOn.Audio", "RiseOn.Audio.Editor", "RiseOn.Audio.Debug", "RiseOn.Utils", "RiseOn.Utils.Editor", "RiseOn.Utils.Pause", "RiseOn.Utils.UI", "RiseOn.Utils.Network", "RiseOn.Utils.Renderers", "RiseOn.Utils.LitMotion");
        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(direct);
        public override void Initialize(AnalysisContext context) {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None); context.EnableConcurrentExecution();
            context.RegisterCompilationStartAction(start => {
                if (exempt.Contains(start.Compilation.AssemblyName) || !start.Compilation.ReferencedAssemblyNames.Any(name => name.Name is "RiseOn.Audio")) return;
                start.RegisterOperationAction(CheckCall, OperationKind.Invocation);
                start.RegisterOperationAction(CheckWrite, OperationKind.SimpleAssignment, OperationKind.CompoundAssignment, OperationKind.Increment, OperationKind.Decrement);
            });
        }
        private static void CheckCall(OperationAnalysisContext context) {
            var call = (IInvocationOperation)context.Operation; var method = call.TargetMethod;
            string owner = method.ContainingType.ToDisplayString();
            if (owner is "UnityEngine.AudioSource" && method.Name is "Play" or "PlayOneShot" or "Pause") {
                // A pause adapter owns only the pause seam, not playback or volume.
                if (method.Name is "Pause" && context.ContainingSymbol?.ContainingType?.AllInterfaces.Any(contract => contract.ToDisplayString() is "RiseOn.Utils.Pause.IAudioPauseHandler") is true) return;
                Report(context, method.ToDisplayString());
            }
            else if (owner is "UnityEngine.Audio.AudioMixer" && method.Name is "SetFloat") {
                var name = call.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal is 0)?.Value.ConstantValue;
                if (name?.HasValue is true && name.Value.Value is string parameter && parameter is "UserMaster" or "UserMusic" or "UserSfx") Report(context, "AudioMixer.SetFloat(" + parameter + ")");
            }
        }
        private static void CheckWrite(OperationAnalysisContext context) {
            IOperation target = context.Operation switch { IAssignmentOperation assignment => assignment.Target, IIncrementOrDecrementOperation increment => increment.Target, _ => null };
            if (target is not IPropertyReferenceOperation property) return;
            string owner = property.Property.ContainingType.ToDisplayString(); string name = property.Property.Name;
            if ((owner is "UnityEngine.AudioListener" && name is "volume") || (owner is "UnityEngine.AudioSource" && name is "volume")) Report(context, owner + "." + name);
        }
        private static void Report(OperationAnalysisContext context, string api) { context.ReportDiagnostic(Diagnostic.Create(direct, context.Operation.Syntax.GetLocation(), api)); }
    }
}