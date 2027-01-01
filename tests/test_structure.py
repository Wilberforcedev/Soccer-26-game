"""Offline checks for project links that cross toolchain boundaries."""

import json
from pathlib import Path
import re
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MATCH = ROOT / "unity/FC2026Unity"
FLUTTER = ROOT / "flutter_app"


def read(path):
    return path.read_text(encoding="utf-8")


def project_paths(project, element):
    """Resolve MSBuild paths relative to the project that declares them."""
    for item in ET.parse(project).iter(element):
        yield (project.parent / item.attrib["Include"]).resolve()


class ProjectLinks(unittest.TestCase):
    def test_unity_manifests(self):
        for project in (MATCH, ROOT / "unity_app"):
            with self.subTest(project=project):
                manifest = json.loads(read(project / "Packages/manifest.json"))
                packages = manifest["dependencies"]
                self.assertIn("com.unity.modules.physics", packages)
                for name, version in packages.items():
                    self.assertRegex(version, r"^\d+\.\d+\.\d+([-+].+)?$", name)

    def test_bootstrap_scene(self):
        settings = read(MATCH / "ProjectSettings/EditorBuildSettings.asset")
        scene = MATCH / "Assets/Scenes/Bootstrap.unity"
        self.assertTrue(scene.is_file())
        metadata = read(scene.with_suffix(".unity.meta"))
        # A recreated scene can keep its path but get a new GUID. Compare the .meta file with the
        # enabled build entry.
        guid = re.search(r"^guid: (\w+)", metadata, re.MULTILINE)
        self.assertIsNotNone(guid, "Bootstrap scene metadata has no GUID")
        self.assertRegex(
            settings,
            rf"enabled: 1\s+path: Assets/Scenes/Bootstrap\.unity\s+guid: {guid[1]}\b",
        )

    def test_android_build_entry_points(self):
        settings = read(MATCH / "ProjectSettings/ProjectVersion.txt")
        version = settings.splitlines()[0].split()[-1]
        builder = read(MATCH / "Assets/Editor/AndroidBuilder.cs")
        project = MATCH.relative_to(ROOT).as_posix()
        for name in ("unity-android.yml", "unity-android-release.yml"):
            with self.subTest(workflow=name):
                workflow = read(ROOT / ".github/workflows" / name)
                # These method names are strings in the workflows. A C# rename can compile successfully
                # and still leave the Android job pointing at a missing entry point.
                methods = re.findall(r"buildMethod: FC2026\.EditorTools\.AndroidBuilder\.(\w+)", workflow)
                self.assertTrue(methods)
                self.assertEqual(re.findall(r"unityVersion: (\S+)", workflow), [version] * len(methods))
                self.assertEqual(re.findall(r"projectPath: (\S+)", workflow), [project] * len(methods))
                for method in methods:
                    self.assertIn(f"public static void {method}()", builder)

    def test_dotnet_tests_link_production_sources(self):
        tests = ROOT / "tests/WorldDeterminism.Tests/WorldDeterminism.Tests.csproj"
        projects = [tests, *project_paths(tests, "ProjectReference")]
        sources = [path for project in projects for path in project_paths(project, "Compile")]
        self.assertEqual(len(sources), len(set(sources)), "Duplicate production source link")
        for path in sources:
            with self.subTest(source=path):
                self.assertTrue(path.is_file(), path)

        # The formation coordinates, kit renderer and save adapter depend on Unity.
        unity_only = {"CareerFormationSystem.cs", "CareerKitSystem.cs", "CareerSaveSystem.cs"}
        scripts = MATCH / "Assets/Scripts"
        core = scripts / "Core"
        required = set((scripts / "World").glob("*.cs"))
        required.update(scripts / "Gameplay" / file for file in ("GoalAttribution.cs", "PitchBoundary.cs", "ShotFlight.cs"))
        required.update(core / file for file in ("AcademyProspect.cs", "MatchGoalLog.cs"))
        for path in core.glob("Career*.cs"):
            if path.name.startswith("CareerHubManager") or path.name in unity_only:
                continue
            required.add(path)
        for path in sorted(required):
            with self.subTest(script=path.name):
                self.assertIn(path, sources)

    def test_static_deployments(self):
        pages = []
        for project in (ROOT, FLUTTER):
            with self.subTest(project=project):
                output = json.loads(read(project / "vercel.json"))["outputDirectory"]
                page = project / output / "index.html"
                self.assertTrue(page.is_file())
                pages.append(read(page))
        # Deploying from the repo root and from flutter_app reads separate copies of the same
        # page. Check both when only one deployment shows a fix.
        if len(pages) == 2:
            self.assertEqual(pages[0], pages[1], "The two Vercel deployments should serve the same game")

    def test_browser_player_art(self):
        # Vercel serves only the configured public directory. A relative path into
        # the Flutter sources can work locally and still leave a blank screen online.
        for project in (ROOT, FLUTTER):
            public = project / "public"
            paths = set(re.findall(r'images/[\w-]+\.webp', read(public / "index.html")))
            self.assertTrue(paths)
            for image in paths:
                with self.subTest(project=project, image=image):
                    self.assertEqual((public / image).read_bytes(), (FLUTTER / "assets" / image).read_bytes())

    def test_readme_previews(self):
        # A failed navigation once left the Home screenshot in the Squad slot.
        images = re.findall(r"!\[[^\]]*\]\((ui-previews/[^)]+)\)", read(ROOT / "README.md"))
        self.assertTrue(images, "Missing README previews")
        seen = {}
        for image in images:
            with self.subTest(image=image):
                data = (ROOT / image).read_bytes()
                self.assertTrue(data, "Empty preview")
                self.assertFalse(data in seen, f"Same preview as {seen.get(data)}")
                seen[data] = image

    def test_flutter_images(self):
        pattern = re.compile(r"""['"](assets/images/[^'"$\n]+)['"]""")
        images = set()
        for source in (FLUTTER / "lib").rglob("*.dart"):
            images.update(pattern.findall(read(source)))
        self.assertTrue(images, "No Flutter image references found")
        for image in sorted(images):
            with self.subTest(image=image):
                self.assertTrue((FLUTTER / image).is_file(), image)
