﻿﻿using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEditor.Compilation;
using UnityEngine;

internal static class AudioMatrixChecks {
    [Serializable] private sealed class Result {
        public bool ok;
        public string target;
        public string error;
        public string[] assemblies;
    }
    public static void Run() {
        var result = new Result { target = Argument("-audioTarget") };
        try {
            bool scene = bool.Parse(Argument("-audioSceneExpected"));
            if (result.target is "Editor") {
                result.assemblies = CompilationPipeline.GetAssemblies(AssembliesType.Editor).Select(assembly => assembly.name).ToArray();
            } else {
                var target = (BuildTarget)Enum.Parse(typeof(BuildTarget), result.target);
                var group = BuildPipeline.GetBuildTargetGroup(target);
                if (!BuildPipeline.IsBuildTargetSupported(group, target)) throw new InvalidOperationException("Install the Unity target module: " + target);
                string output = "Library/AudioMatrix/" + target;
                Directory.CreateDirectory(output);
                var compiled = PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = target, group = group }, output);
                var files = compiled.assemblies?.ToArray() ?? Array.Empty<string>();
                foreach (string file in files) if (!File.Exists(Path.Combine(output, Path.GetFileName(file)))) throw new IOException("Missing compiled assembly: " + file);
                result.assemblies = files.Select(Path.GetFileNameWithoutExtension).ToArray();
            }
            if (!result.assemblies.Contains("RiseOn.Audio")) throw new InvalidOperationException("Audio did not compile.");
            if (result.assemblies.Contains("RiseOn.Audio.Scene") != scene) throw new InvalidOperationException("The optional Scene module has the wrong compile state.");
            bool debug = bool.Parse(Argument("-audioDebugExpected"));
            foreach (string owner in new[] { "RiseOn.Audio", "RiseOn.Data", "RiseOn.Achievement" }) {
                if (!result.assemblies.Contains(owner)) continue;
                if (result.assemblies.Contains(owner + ".Debug") != (debug && result.target is "Editor")) throw new InvalidOperationException("Wrong Debug module state for " + owner);
            }
            result.ok = true;
        } catch (Exception error) { result.error = error.ToString(); Debug.LogException(error); }
        try { File.WriteAllText(Argument("-audioResult"), JsonUtility.ToJson(result, true)); }
        catch (Exception error) { result.ok = false; Debug.LogException(error); }
        int exitCode = result.ok ? 0 : 1;
        // Leave the compilation callback before Unity tears down its native compiler workers.
        EditorApplication.delayCall += () => EditorApplication.Exit(exitCode);
    }
    public static void PrepareDependencies() {
        try {
            var assembly = AppDomain.CurrentDomain.GetAssemblies().SingleOrDefault(value => value.GetName().Name is "RiseOn.Debug.Editor");
            if (assembly != null) {
                const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                var type = assembly.GetType("RiseOn.Debug.Editor.DebugProjectSettings", true);
                var settings = type.GetMethod("Find", flags).Invoke(null, null) ?? type.GetMethod("Create", flags).Invoke(null, null);
                assembly.GetType("RiseOn.Debug.Editor.DebugCompiler", true).GetMethod("Apply", flags).Invoke(null, new[] { settings });
                AssetDatabase.SaveAssets();
            }
            EditorApplication.Exit(0);
        } catch (Exception error) { Debug.LogException(error.GetBaseException()); EditorApplication.Exit(1); }
    }
    private static string Argument(string name) {
        var arguments = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(arguments, name);
        if (index < 0 || index + 1 >= arguments.Length) throw new ArgumentException("Missing " + name);
        return arguments[index + 1];
    }
}