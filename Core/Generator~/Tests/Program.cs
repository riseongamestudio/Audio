﻿using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using RiseOn.Audio.Generation;
using RiseOn.Audio.Generator;
internal static class Program {
    private static int checks;
    private static readonly MetadataReference[] framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")).Split(Path.PathSeparator).Select(path => MetadataReference.CreateFromFile(path)).ToArray();
    private const string Stub = @"
namespace UnityEngine { public class AudioSource { public float volume {get;set;} public void Play(){} public void PlayOneShot(object clip){} public void Pause(){} } public static class AudioListener { public static bool pause {get;set;} public static float volume {get;set;} } }
namespace UnityEngine.Audio { public class AudioMixer { public bool SetFloat(string name, float value){return true;} } }
namespace RiseOn.Audio { public struct SfxKey { public SfxKey(string guid){} } public struct MusicKey { public MusicKey(string guid){} } public static class AudioSdk { public static void PlaySfx(object resource) {} } }
namespace RiseOn.Core.Pause { public interface IAudioPauseHandler { } }";
    private static MetadataReference contract;
    private static int Main(string[] args) {
        try {
            contract = Emit(Compile("RiseOn.Audio", Stub, framework));
            foreach (string body in new[] { "s.Play();", "s.PlayOneShot(null);", "s.Pause();", "s.volume=1;", "s.volume+=1;", "s.volume++;", "UnityEngine.AudioListener.volume=1;", "m.SetFloat(\"UserMaster\",1);", "m.SetFloat(value:1,name:\"UserSfx\");", "const string p=\"UserMusic\"; m.SetFloat(p,1);" }) Check(Analyze(body).Length is 1, "diagnoses " + body);
            foreach (string body in new[] { "UnityEngine.AudioListener.pause=true;", "UnityEngine.AudioListener.pause &= false;", "m.SetFloat(\"EffectWet\",1);", "float v=s.volume;", "RiseOn.Audio.AudioSdk.PlaySfx(new object());" }) Check(Analyze(body).Length is 0, "allows " + body);
            foreach (string assembly in new[] { "RiseOn.Audio", "RiseOn.Audio.Editor", "RiseOn.Audio.Debug", "RiseOn.Core", "RiseOn.Core.Pause" }) Check(Analyze("s.Play();", assembly).Length is 0, "exemption " + assembly);
            Check(Analyze("s.Play();", "RiseOn.Ads").Length is 1, "Ads is not exempt");
            Check(Analyze("s.Play();", "RiseOn.Audio.FakeGame").Length is 1, "unknown assembly suffix is not exempt");
            foreach (string body in new[] { "s.Pause();", "UnityEngine.AudioListener.pause=true;" }) Check(Adapter(body).Length is 0, "adapter owns pause: " + body);
            foreach (string body in new[] { "s.Play();", "s.volume=1;", "UnityEngine.AudioListener.volume=1;" }) Check(Adapter(body).Single().Id is "AUD001", "adapter still diagnoses " + body);
            var pragma = Compile("Game", "#pragma warning disable AUD001\nclass C { void Go(UnityEngine.AudioSource s){s.Play();} }", framework.Concat(new[] { contract }).ToArray());
            Check(pragma.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AudioAnalyzer())).GetAnalyzerDiagnosticsAsync().Result.Length is 0, "local pragma honored");
            var unrelated = Compile("NoAudio", "class AudioSource { public void Play(){} } class C { void Go(AudioSource s){s.Play();} }", framework);
            Check(unrelated.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AudioAnalyzer())).GetAnalyzerDiagnosticsAsync().Result.Length is 0, "unrelated symbols ignored");
            var a = new[] { ("bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "Second"), ("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "First") };
            string generated = AudioCode.Build("Game.Audio", "hash", a, Array.Empty<(string,string)>());
            Check(generated == AudioCode.Build("Game.Audio", "hash", a.Reverse(), Array.Empty<(string,string)>()), "generation stable under reorder");
            Check(!Compile("Keys", generated, framework.Concat(new[] { contract }).ToArray()).GetDiagnostics().Any(item => item.Severity is DiagnosticSeverity.Error), "generated typed keys compile");
            var withoutOdin = CSharpCompilation.Create("NoOdin", new[] { CSharpSyntaxTree.ParseText(generated, new CSharpParseOptions(LanguageVersion.CSharp9)) }, framework, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            Check(!withoutOdin.GetDiagnostics().Any(item => item.Severity is DiagnosticSeverity.Error), "applied output compiles without Odin or Audio references");
            Check(generated.Contains("SfxKeys") && generated.Contains("MusicKeys") && !generated.Contains("static class Sfx {"), "no short aliases");
            if (args.Length > 0) {
                var dll = System.Reflection.Assembly.LoadFile(Path.GetFullPath(args[0]));
                Check(dll.GetType("RiseOn.Audio.Generator.AudioAnalyzer") != null, "shipped DLL contains analyzer");
                var formatter = dll.GetType("RiseOn.Audio.Generation.AudioCode").GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                Check((string)formatter.Invoke(null, new object[] { "Game.Audio", "hash", a, Array.Empty<(string,string)>() }) == generated, "Editor formatter / shipped DLL parity");
                var shipped = (DiagnosticAnalyzer)Activator.CreateInstance(dll.GetType("RiseOn.Audio.Generator.AudioAnalyzer"));
                var test = Compile("Game", "class C { void Go(UnityEngine.AudioSource s){s.Play();} }", framework.Concat(new[] { contract }).ToArray());
                Check(test.WithAnalyzers(ImmutableArray.Create(shipped)).GetAnalyzerDiagnosticsAsync().Result.Single().Id is "AUD001", "shipped analyzer emits AUD001");
            }
            Console.WriteLine("PASS: " + checks + " analyzer/code generation checks"); return 0;
        } catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
    private static void Check(bool condition, string name) { ++checks; if (!condition) throw new Exception("FAIL: " + name); }
    private static ImmutableArray<Diagnostic> Analyze(string body, string name = "Game") {
        var compilation = Compile(name, "class C { void Go(UnityEngine.AudioSource s,UnityEngine.Audio.AudioMixer m){" + body + "} }", framework.Concat(new[] { contract }).ToArray());
        var errors = compilation.GetDiagnostics().Where(item => item.Severity is DiagnosticSeverity.Error).ToArray(); if (errors.Length > 0) throw new Exception(string.Join("\n", errors.Select(item => item.ToString())));
        return compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AudioAnalyzer())).GetAnalyzerDiagnosticsAsync().Result;
    }
    private static ImmutableArray<Diagnostic> Adapter(string body) {
        var compilation = Compile("Game", "class Adapter : RiseOn.Core.Pause.IAudioPauseHandler { void Go(UnityEngine.AudioSource s){" + body + "} }", framework.Concat(new[] { contract }).ToArray());
        return compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AudioAnalyzer())).GetAnalyzerDiagnosticsAsync().Result;
    }
    private static CSharpCompilation Compile(string name, string source, MetadataReference[] references) { return CSharpCompilation.Create(name, new[] { CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp9, preprocessorSymbols: new[] { "ODIN_INSPECTOR_4_1" })) }, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)); }
    private static MetadataReference Emit(CSharpCompilation compilation) { using var stream = new MemoryStream(); var result = compilation.Emit(stream); if (!result.Success) throw new Exception(string.Join("\n", result.Diagnostics)); return MetadataReference.CreateFromImage(stream.ToArray()); }
}