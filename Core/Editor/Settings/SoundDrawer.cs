﻿﻿using System;
using RiseOn.Core.Editor;
using RiseOn.Serialization;
using UnityEngine.Audio;
using Sirenix.OdinInspector.Editor;
using Sirenix.Utilities.Editor;
using UnityEditor;
using UnityEngine;
namespace RiseOn.Audio.Editor {
    internal sealed class SfxDrawer : OdinValueDrawer<Sfx> {
        protected override void DrawPropertyLayout(GUIContent label) {
            SoundDrawer.Draw(Property, label, () => AudioPreview.Play(GUIHelper.CurrentWindow, ValueEntry.SmartValue));
        }
    }
    internal sealed class MusicDrawer : OdinValueDrawer<Music> {
        protected override void DrawPropertyLayout(GUIContent label) {
            SoundDrawer.Draw(Property, label, () => AudioPreview.Play(GUIHelper.CurrentWindow, ValueEntry.SmartValue));
        }
    }
    internal static class SoundDrawer {
        internal static Sfx ReadSfx(SerializedProperty property) {
            var options = property.FindPropertyRelative("overrides");
            var loop = options.FindPropertyRelative("Loop");
            return new Sfx(property.FindPropertyRelative("resource").objectReferenceValue as AudioResource, new SfxOptions {
                Gain = ReadFloat(options, "Gain"), Pitch = ReadFloat(options, "Pitch"), Cooldown = ReadFloat(options, "Cooldown"),
                Loop = loop.FindPropertyRelative("hasValue").boolValue ? new SerNullable<bool>(loop.FindPropertyRelative("value").boolValue) : default
            });
        }
        internal static Music ReadMusic(SerializedProperty property) {
            return new Music(property.FindPropertyRelative("resource").objectReferenceValue as AudioResource, new MusicOptions { Gain = ReadFloat(property.FindPropertyRelative("overrides"), "Gain") });
        }
        private static SerNullable<float> ReadFloat(SerializedProperty options, string name) {
            var value = options.FindPropertyRelative(name);
            return value.FindPropertyRelative("hasValue").boolValue ? new SerNullable<float>(value.FindPropertyRelative("value").floatValue) : default;
        }
        internal static void Preview(EditorWindow owner, SerializedProperty property) {
            if (property.hasMultipleDifferentValues) throw new InvalidOperationException("Select one sound value to preview.");
            if (property.type is "Music") AudioPreview.Play(owner, ReadMusic(property));
            else AudioPreview.Play(owner, ReadSfx(property));
        }
        internal static void Draw(InspectorProperty property, GUIContent label, Action play) {
            property.Children["resource"].Draw(label ?? new GUIContent("Resource"));
            using (new EditorGUILayout.HorizontalScope()) {
                if (GUILayout.Button(Application.isPlaying ? "Runtime preview" : "Preview")) { try { play(); } catch (Exception error) { UnityEngine.Debug.LogError(error.Message); } }
                if (GUILayout.Button("Stop")) AudioPreview.Stop(GUIHelper.CurrentWindow);
            }
            using var section = Section.Foldout(property.Path + ".Options", "Options", "Unchecked fields inherit. Zero and false are real overrides.", open: false, onFold: (expanded, recursive) => { if (recursive) Section.SetExpandedRecursively(property.Children["overrides"], expanded); });
            if (section.Open) foreach (var child in property.Children["overrides"].Children) child.Draw();
        }
    }
    [CustomPropertyDrawer(typeof(Sfx))]
    internal sealed class SfxPropertyDrawer : PropertyDrawer {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) { return SoundPropertyDrawer.Height(property); }
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) { SoundPropertyDrawer.Draw(position, property, label); }
    }
    [CustomPropertyDrawer(typeof(Music))]
    internal sealed class MusicPropertyDrawer : PropertyDrawer {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) { return SoundPropertyDrawer.Height(property); }
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) { SoundPropertyDrawer.Draw(position, property, label); }
    }
    internal static class SoundPropertyDrawer {
        internal static float Height(SerializedProperty property) {
            int rows = 3 + (property.FindPropertyRelative("overrides").isExpanded ? property.type is "Music" ? 1 : 4 : 0);
            return rows * (EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing) - EditorGUIUtility.standardVerticalSpacing;
        }
        internal static void Draw(Rect position, SerializedProperty property, GUIContent label) {
            EditorGUI.BeginProperty(position, label, property);
            try {
                float line = EditorGUIUtility.singleLineHeight, step = line + EditorGUIUtility.standardVerticalSpacing;
                var row = new Rect(position.x, position.y, position.width, line);
                EditorGUI.PropertyField(row, property.FindPropertyRelative("resource"), label);
                row.y += step;
                var button = EditorGUI.IndentedRect(row); button.width = (button.width - 4) / 2;
                using (new EditorGUI.DisabledScope(property.hasMultipleDifferentValues)) {
                    if (GUI.Button(button, Application.isPlaying ? "Runtime preview" : "Preview")) {
                        property.serializedObject.ApplyModifiedProperties();
                        try { SoundDrawer.Preview(GUIHelper.CurrentWindow, property); } catch (Exception error) { UnityEngine.Debug.LogError(error.Message); }
                    }
                }
                button.x += button.width + 4;
                if (GUI.Button(button, "Stop")) AudioPreview.Stop(GUIHelper.CurrentWindow);
                row.y += step;
                var options = property.FindPropertyRelative("overrides");
                bool expanded = EditorGUI.Foldout(row, options.isExpanded, new GUIContent("Options", "Unchecked fields inherit. Zero and false are real overrides."), true);
                if (expanded != options.isExpanded) {
                    options.isExpanded = expanded;
                    if (Event.current.alt) {
                        var child = options.Copy(); var end = options.GetEndProperty();
                        while (child.Next(true) && !SerializedProperty.EqualContents(child, end)) child.isExpanded = expanded;
                    }
                }
                if (!options.isExpanded) return;
                foreach (string name in property.type is "Music" ? new[] { "Gain" } : new[] { "Gain", "Pitch", "Loop", "Cooldown" }) {
                    row.y += step;
                    DrawOption(EditorGUI.IndentedRect(row), options.FindPropertyRelative(name), name);
                }
            } finally { EditorGUI.EndProperty(); }

            static void DrawOption(Rect row, SerializedProperty option, string name) {
                var enabled = option.FindPropertyRelative("hasValue"); var value = option.FindPropertyRelative("value");
                var toggle = new Rect(row.x, row.y, Mathf.Min(EditorGUIUtility.labelWidth, row.width), row.height);
                bool previous = GUI.changed;
                EditorGUI.showMixedValue = enabled.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                bool active = GUI.Toggle(toggle, enabled.boolValue, new GUIContent(name, "Enable to override the inherited value."));
                if (EditorGUI.EndChangeCheck()) {
                    enabled.boolValue = active;
                    if (active) {
                        var initialized = option.FindPropertyRelative("initialized");
                        if (!initialized.boolValue) {
                            if (value.propertyType is SerializedPropertyType.Float) value.floatValue = name is "Cooldown" ? 0.04f : 1;
                            else value.boolValue = false;
                            initialized.boolValue = true;
                        }
                        option.FindPropertyRelative("isNull").boolValue = false;
                    }
                }
                EditorGUI.showMixedValue = false;
                if (enabled.boolValue || enabled.hasMultipleDifferentValues) {
                    var field = new Rect(toggle.xMax + 2, row.y, Mathf.Max(0, row.xMax - toggle.xMax - 2), row.height);
                    int indent = EditorGUI.indentLevel; EditorGUI.indentLevel = 0;
                    try { EditorGUI.PropertyField(field, value, GUIContent.none); } finally { EditorGUI.indentLevel = indent; }
                }
                GUI.changed |= previous;
            }
        }
    }
    [CustomPropertyDrawer(typeof(SfxKey))]
    internal sealed class SfxKeyDrawer : PropertyDrawer {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) { Draw(position, property, label, false); }
        internal static void Draw(Rect position, SerializedProperty property, GUIContent label, bool music) {
            var settings = AudioProjectSettings.Find(); var choices = new System.Collections.Generic.List<(string, string)> { ("None", "") };
            if (settings) {
                var applied = string.IsNullOrEmpty(settings.outputHash) ? null : settings.applied;
                if (applied != null) choices.AddRange(music ? applied.music.SelectEntry() : applied.sfx.SelectEntry());
            }
            var guid = property.FindPropertyRelative("guid");
            ChoiceFieldUtility.Value(EditorGUI.PrefixLabel(position, label), choices, guid.stringValue, value => { property.serializedObject.Update(); guid.stringValue = value; property.serializedObject.ApplyModifiedProperties(); });
        }
    }
    [CustomPropertyDrawer(typeof(MusicKey))]
    internal sealed class MusicKeyDrawer : PropertyDrawer { public override void OnGUI(Rect position, SerializedProperty property, GUIContent label) { SfxKeyDrawer.Draw(position, property, label, true); } }
    internal static class EntryChoices {
        internal static System.Collections.Generic.IEnumerable<(string, string)> SelectEntry(this System.Collections.Generic.List<SfxEntry> entries) { foreach (var entry in entries) yield return (entry.key, entry.guid); }
        internal static System.Collections.Generic.IEnumerable<(string, string)> SelectEntry(this System.Collections.Generic.List<MusicEntry> entries) { foreach (var entry in entries) yield return (entry.key, entry.guid); }
    }
}