"""Validate the optional assembly boundary independently of a Unity installation."""
import json
from pathlib import Path
import unittest


ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return json.loads((ROOT / path).read_text(encoding="utf-8-sig"))


class OptionalModuleTests(unittest.TestCase):
    def test_debug_activation_and_dependencies(self):
        for directory, owner, symbol in MODULES:
            with self.subTest(owner=owner):
                module = read(f"{directory}/Runtime/Debug/{owner}.Debug.asmdef")
                self.assertEqual(module["name"], owner + ".Debug")
                self.assertCountEqual(module["references"], [
                    owner, "RiseOn.Debug", "RiseOn.Debug.Tools",
                ])
                self.assertCountEqual(module["defineConstraints"], [
                    "ODIN_INSPECTOR_4_1", symbol, "UNITY_EDITOR || DEBUG_TOOLS",
                ])
                self.assertEqual(module["versionDefines"], [{
                    "name": "com.riseon.debug", "define": symbol,
                    "expression": "[5.0.0,6.0.0)",
                }])
                self.assertFalse(module.get("includePlatforms"))
                self.assertFalse(module.get("excludePlatforms"))

    def test_base_assemblies_can_load_without_debug(self):
        for directory, owner, _ in MODULES:
            with self.subTest(owner=owner):
                manifest = read(f"{directory}/package.json")
                self.assertEqual(manifest["unity"], "6000.7")
                self.assertNotIn("com.riseon.debug", manifest["dependencies"])
                for folder, suffix in (("Runtime", ""), ("Editor", ".Editor")):
                    assembly = read(f"{directory}/{folder}/{owner}{suffix}.asmdef")
                    self.assertIn("ODIN_INSPECTOR_4_1", assembly["defineConstraints"])
                    for ref in assembly["references"]:
                        self.assertFalse(ref.startswith("RiseOn.Debug") or ref.endswith(".Debug"), ref)

    def test_scene_and_its_tests_are_optional(self):
        self.assertNotIn("com.riseon.scene", read("Core/package.json")["dependencies"])
        for mode in ("EditMode", "PlayMode", None):
            with self.subTest(mode=mode):
                if mode:
                    path = f"Core/Tests/Scene/{mode}/RiseOn.Audio.Scene.Tests.{mode}.asmdef"
                else:
                    path = "Core/Modules/Scene/RiseOn.Audio.Scene.asmdef"
                assembly = read(path)
                expected = ["ODIN_INSPECTOR_4_1", "AUDIO_SUPPORT_SCENE"]
                if mode:
                    expected.append("UNITY_INCLUDE_TESTS")
                    self.assertIn("RiseOn.Audio.Scene", assembly["references"])
                self.assertCountEqual(assembly["defineConstraints"], expected)
                self.assertEqual(assembly["versionDefines"], [{
                    "name": "com.riseon.scene", "define": "AUDIO_SUPPORT_SCENE",
                    "expression": "[6.0.0,7.0.0)",
                }])


MODULES = (("Core", "RiseOn.Audio", "AUDIO_SUPPORT_DEBUG"),)


if __name__ == "__main__":
    unittest.main()
