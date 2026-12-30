"""Offline checks for project links that cross toolchain boundaries."""
import json
from pathlib import Path
import re
import unittest
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
MATCH = ROOT / 'unity/FC2026Unity'


class ProjectLinks(unittest.TestCase):
    def test_unity_manifests(self):
        for project in (MATCH, ROOT / 'unity_app'):
            with self.subTest(project=project):
                packages = json.loads((project / 'Packages/manifest.json').read_text())['dependencies']
                self.assertIn('com.unity.modules.physics', packages)
                for name, version in packages.items():
                    self.assertRegex(version, r'^\d+\.\d+\.\d+([-+].+)?$', name)

    def test_bootstrap_scene(self):
        settings = (MATCH / 'ProjectSettings/EditorBuildSettings.asset').read_text()
        scene = MATCH / 'Assets/Scenes/Bootstrap.unity'
        self.assertTrue(scene.is_file())
        guid = re.search(r'^guid: (\w+)', Path(str(scene) + '.meta').read_text(), re.M)[1]
        self.assertRegex(settings, rf'enabled: 1\s+path: Assets/Scenes/Bootstrap\.unity\s+guid: {guid}\b')

    def test_android_build_entry_points(self):
        version = (MATCH / 'ProjectSettings/ProjectVersion.txt').read_text().splitlines()[0].split()[-1]
        builder = (MATCH / 'Assets/Editor/AndroidBuilder.cs').read_text()
        for name in ('unity-android.yml', 'unity-android-release.yml'):
            workflow = (ROOT / '.github/workflows' / name).read_text()
            methods = re.findall(r'buildMethod: FC2026\.EditorTools\.AndroidBuilder\.(\w+)', workflow)
            self.assertTrue(methods)
            self.assertEqual(re.findall(r'unityVersion: (\S+)', workflow), [version] * len(methods))
            self.assertEqual(re.findall(r'projectPath: (\S+)', workflow), ['unity/FC2026Unity'] * len(methods))
            for method in methods:
                self.assertIn(f'public static void {method}()', builder)

    def test_dotnet_tests_link_production_sources(self):
        project = ROOT / 'tests/WorldDeterminism.Tests/WorldDeterminism.Tests.csproj'
        projects = [project] + [(project.parent / item.attrib['Include']).resolve()
                                for item in ET.parse(project).iter('ProjectReference')]
        sources = [(path.parent / item.attrib['Include']).resolve()
                   for path in projects for item in ET.parse(path).iter('Compile')]
        for relative in ('Gameplay/PitchBoundary.cs', 'World/WorldRandom.cs',
                         'Core/CareerMatchReport.cs', 'Core/CareerDevelopmentSystem.cs',
                         'Core/AcademyProspect.cs', 'Core/CareerAcademySystem.cs',
                         'Core/CareerLineup.cs', 'Core/CareerFacilitySystem.cs',
                         'Core/CareerFitnessSystem.cs', 'Core/CareerAgeSystem.cs',
                         'Core/CareerNationalSelection.cs', 'Core/CareerNationsCup.cs',
                         'Core/CareerNationalMatch.cs', 'Core/CareerDivisions.cs',
                         'Core/CareerClubSimulation.cs'):
            self.assertIn(MATCH / 'Assets/Scripts' / relative, sources)
        for source in sources:
            self.assertTrue(source.is_file(), source)

    def test_static_deployment(self):
        output = json.loads((ROOT / 'vercel.json').read_text())['outputDirectory']
        self.assertTrue((ROOT / output / 'index.html').is_file())

    def test_flutter_images(self):
        app = ROOT / 'flutter_app'
        images = re.findall(r"'(assets/images/[^'$]+)'", (app / 'lib/main.dart').read_text())
        self.assertTrue(images)
        for image in images:
            self.assertTrue((app / image).is_file(), image)
