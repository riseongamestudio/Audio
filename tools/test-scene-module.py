"""Compile and test Audio with an optional Scene package in an isolated Unity project."""
import argparse
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys
import xml.etree.ElementTree as ET


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity', type=Path, required=True)
    parser.add_argument('--odin-source', type=Path, required=True)
    parser.add_argument('--hiddendesk', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    parser.add_argument('--scene', choices=['with', 'without'], required=True)
    parser.add_argument('--debug', choices=['with', 'without'], default='without')
    parser.add_argument('--local-root', type=Path)
    parser.add_argument('--extra-source', type=Path, action='append', default=[])
    parser.add_argument('--graphics', action='store_true', help='Run all checking phases with D3D11 on HiddenDesk; use when headless Unity crashes during shutdown')
    parser.add_argument('--timeout', type=int, default=600)
    parser.add_argument('--phase', choices=['all', 'import', 'prepare', 'prepare-dependencies', 'core-edit', 'core-play', 'scene-prepare', 'scene-edit', 'scene-play', 'compile'], default='all')
    parser.add_argument('--resume', action='store_true')
    parser.add_argument('--no-odin', action='store_true', help='Verify the intended Requirements-only failure without installing Odin')
    parser.add_argument('--targets', default='Editor,Android,iOS', help='Comma-separated compile targets')
    args = parser.parse_args()
    sys.path.insert(0, str(args.hiddendesk.resolve().parents[1]))
    from riseon.unity_process import run_unity
    if args.timeout <= 0:
        raise ValueError('A positive timeout is required')
    targets = args.targets.split(',')
    if not targets or any(target not in ('Editor', 'Android', 'iOS') for target in targets):
        raise ValueError('Compile targets must be Editor, Android or iOS')
    root = Path(__file__).resolve().parents[1]
    project = args.output.resolve()
    if project.is_relative_to(root) or root.is_relative_to(project):
        raise ValueError('The test project must be outside the repository')
    if project.exists() and not args.resume:
        raise ValueError('Use a new output directory, or --resume for an owned test project')
    if args.resume and not (project / '.audio-module-matrix').is_file():
        raise ValueError('Resume requires an Audio matrix project marker')
    if args.resume and (project / '.audio-module-matrix').read_text('ascii') != args.scene:
        raise ValueError('Resume cannot change the Scene profile')
    reports = project.parent / (project.name + '-reports')
    reports.mkdir(parents=True, exist_ok=True)
    if not args.resume:
        code = run_unity(args.unity, ['-batchmode', '-nographics', '-job-worker-count', '2', '-createProject', str(project), '-quit'], reports / 'create.log', args.timeout)
        if code:
            raise RuntimeError('Unity could not create the isolated project; inspect create.log.process.json')
    (project / '.audio-module-matrix').write_text(args.scene, encoding='ascii')
    available = {}
    if args.local_root:
        for config in args.local_root.glob('*/riseon-pack.json'):
            for entry in json.loads(config.read_text('utf-8-sig'))['packages']:
                source = config.parent / entry['path']
                if (source / 'package.json').is_file():
                    available[entry['name']] = source
    sources = {'com.riseon.audio': root / 'Core'}
    for source in args.extra_source:
        sources[json.loads((source / 'package.json').read_text('utf-8-sig'))['name']] = source
    if args.scene == 'with' and 'com.riseon.scene' in available:
        sources['com.riseon.scene'] = available['com.riseon.scene']
    if args.debug == 'with':
        if 'com.riseon.debug' in available:
            sources['com.riseon.debug'] = available['com.riseon.debug']
    pending = list(sources)
    while pending:
        data = json.loads((sources[pending.pop()] / 'package.json').read_text('utf-8-sig'))
        for name in data.get('dependencies', {}):
            if name in available and name not in sources:
                sources[name] = available[name]
                pending.append(name)
    if args.scene == 'without' and 'com.riseon.scene' in sources:
        raise ValueError('The without-Scene profile unexpectedly depends on Scene')
    if args.debug == 'without' and 'com.riseon.debug' in sources:
        raise ValueError('A required dependency still pulls Debug; inspect its manifest')
    dependencies = {'com.unity.test-framework': '1.6.0', 'com.unity.mathematics': '1.3.2',
                    'com.unity.modules.audio': '1.0.0', 'com.unity.modules.imgui': '1.0.0',
                    'com.unity.modules.jsonserialize': '1.0.0', 'com.unity.modules.uielements': '1.0.0'}
    for name, source in sources.items():
        destination = project / 'LocalPackages' / name
        copy_source(source, destination)
        dependencies[name] = 'file:' + destination.as_posix()
    if args.scene == 'with' and 'com.riseon.scene' not in dependencies:
        dependencies['com.riseon.scene'] = '4.0.0'
    if args.debug == 'with' and 'com.riseon.debug' not in dependencies:
        dependencies['com.riseon.debug'] = '4.0.0'
    manifest = {'dependencies': dependencies,
                'testables': ['com.riseon.audio', 'com.riseon.bootstrap'] + [name for name in sources if name in ('com.riseon.data', 'com.riseon.achievement')],
                'scopedRegistries': [
                    {'name': 'RiseOn', 'url': 'https://upm.riseongamestudio.com', 'scopes': ['com.riseon']},
                    {'name': 'OpenUPM', 'url': 'https://package.openupm.com', 'scopes': ['com.cysharp', 'com.annulusgames']}]}
    (project / 'Packages').mkdir(exist_ok=True)
    (project / 'Packages/manifest.json').write_text(json.dumps(manifest, indent=2), encoding='utf8')
    (project / 'ProjectSettings').mkdir(exist_ok=True)
    if not args.resume and not args.no_odin:
        shutil.copytree(args.odin_source, project / 'Assets/Plugins/Sirenix')
    # The source project can have optional Odin integrations already enabled.
    # Keep only integrations whose Unity package is in this consumer's graph.
    required = set(dependencies)
    for source in sources.values():
        required.update(json.loads((source / 'package.json').read_text('utf-8-sig')).get('dependencies', {}))
    modules = project / 'Assets/Plugins/Sirenix/Odin Inspector/Modules'
    for module, package in {'Unity.Addressables': 'com.unity.addressables', 'Unity.Localization': 'com.unity.localization'}.items():
        enabled = modules / module
        if package in required or not enabled.exists():
            continue
        destination = project / 'DisabledOdinModules' / module
        assert enabled.resolve().is_relative_to(project) and destination.resolve().is_relative_to(project)
        destination.parent.mkdir(parents=True, exist_ok=True)
        if destination.exists():
            destination = destination.with_name(module + '-' + str(len(list(destination.parent.iterdir()))))
        shutil.move(str(enabled), str(destination))
        meta = enabled.with_name(module + '.meta')
        if meta.exists():
            shutil.move(str(meta), str(destination.with_name(destination.name + '.meta')))
    settings_path = project / 'ProjectSettings/ProjectSettings.asset'
    settings = settings_path.read_text('utf8')
    if args.no_odin and ((project / 'Assets/Plugins/Sirenix').exists() or 'ODIN_INSPECTOR_4_1' in settings):
        raise ValueError('The no-Odin project must contain neither Odin nor its define')
    if not args.no_odin:
        settings = re.sub(r'(?m)^  scriptingDefineSymbols: \{\}$', '  scriptingDefineSymbols:\n    Standalone: ODIN_INSPECTOR_4_1\n    Android: ODIN_INSPECTOR_4_1\n    iPhone: ODIN_INSPECTOR_4_1', settings)
    settings_path.write_text(settings, encoding='utf8')
    editor = project / 'Assets/Editor'
    editor.mkdir(parents=True, exist_ok=True)
    harness = root / 'tools/AudioMatrixChecks.cs'
    shutil.copy2(harness, editor / harness.name)
    summary = []

    def run(label, arguments, graphics=False):
        graphics = graphics or args.graphics
        log = reports / (label + '.log')
        base = ['-batchmode', '-job-worker-count', '2', '-force-d3d11' if graphics else '-nographics', '-projectPath', str(project), *arguments]
        print('RUN', label, flush=True)
        code = run_unity(args.unity, base, log, args.timeout, cwd=project)
        text = log.read_text('utf8', errors='replace') if log.exists() else ''
        errors = re.findall(r'^.*(?:error CS\d+|Failed to load.*asset|YAML parse error|Error while reading).*$' , text, re.M)
        result = {'step': label, 'exit': code, 'log': str(log), 'errors': list(dict.fromkeys(errors))}
        (reports / (label + '.receipt.json')).write_text(json.dumps(result, indent=2), encoding='utf8')
        summary.append(result)
        (reports / 'matrix.json').write_text(json.dumps(summary, indent=2), encoding='utf8')
        if args.no_odin:
            diagnostics = set(re.findall(r'error CS1029: #error: .(RiseOn[.A-Za-z]+) needs Odin Inspector', text))
            expected = set()
            for asmdef in (path for name in sources for path in (project / 'LocalPackages' / name).rglob('*.asmdef')):
                name = json.loads(asmdef.read_text('utf-8-sig'))['name']
                if name.endswith('.Requirements'):
                    expected.add(name.removesuffix('.Requirements'))
            if code != 1 or not errors or any('error CS1029' not in error or 'needs Odin Inspector' not in error for error in errors) or not expected or not expected.issubset(diagnostics):
                raise RuntimeError('Unexpected no-Odin diagnostics: ' + str(result))
        elif code or errors:
            raise RuntimeError(str(result))
        print('PASS', label, flush=True)

    def tests(label, platform, selection):
        xml = reports / (label + '.xml')
        xml.unlink(missing_ok=True)
        run(label, ['-runTests', '-testPlatform', platform, '-testFilter', selection, '-testResults', str(xml)], graphics=True)
        result = ET.parse(xml).getroot()
        if result.get('result') != 'Passed' or int(result.get('passed', '0')) == 0:
            raise RuntimeError('Tests did not pass: ' + str(xml))
        print('TESTS', label, result.attrib, flush=True)

    if args.no_odin:
        run('no-odin', ['-quit'])
        return
    phases = [args.phase] if args.phase != 'all' else ['import', 'compile', 'prepare', 'prepare-dependencies', 'core-edit', 'core-play'] + (['scene-prepare', 'scene-edit', 'scene-play'] if args.scene == 'with' else [])
    for phase in phases:
        if phase == 'import':
            run('import', ['-quit'])
        elif phase == 'compile':
            for target in targets:
                result = reports / ('compile-' + target + '.json')
                result.unlink(missing_ok=True)
                run('compile-' + target, ['-executeMethod', 'AudioMatrixChecks.Run', '-audioSceneExpected', str(args.scene == 'with').lower(), '-audioDebugExpected', str(args.debug == 'with').lower(), '-audioTarget', target, '-audioResult', str(result)])
                if not json.loads(result.read_text('utf8'))['ok']:
                    raise RuntimeError('Player compilation failed: ' + str(result))
        elif phase == 'prepare':
            run('prepare', ['-executeMethod', 'RiseOn.Audio.Tests.AudioTestSetup.Prepare'])
        elif phase == 'prepare-dependencies':
            run(phase, ['-executeMethod', 'AudioMatrixChecks.PrepareDependencies'])
        elif phase == 'core-edit':
            tests(phase, 'EditMode', 'RiseOn.Audio.Tests;RiseOn.Data.Tests;RiseOn.Achievement.Tests')
        elif phase == 'core-play':
            tests(phase, 'PlayMode', 'RiseOn.Audio.Tests;RiseOn.Data.PlayTests;RiseOn.Achievement.PlayTests')
        elif phase == 'scene-prepare':
            run(phase, ['-executeMethod', 'RiseOn.Audio.Scene.Tests.SceneAudioTestSetup.Prepare'])
        elif phase == 'scene-edit':
            tests(phase, 'EditMode', 'RiseOn.Audio.Scene.Tests')
        elif phase == 'scene-play':
            tests(phase, 'PlayMode', 'RiseOn.Audio.Scene.Tests')


def copy_source(source, destination):
    repo = Path(subprocess.check_output(['git', '-C', str(source), 'rev-parse', '--show-toplevel'], text=True).strip())
    prefix = source.resolve().relative_to(repo.resolve()).as_posix()
    prefix = '' if prefix == '.' else prefix + '/'
    files = subprocess.check_output(['git', '-C', str(repo), 'ls-files', '--cached', '--others', '--exclude-standard'], text=True).splitlines()
    expected = set()
    for name in files:
        if not name.startswith(prefix):
            continue
        relative = name[len(prefix):]
        path = repo / name
        if not path.is_file():
            continue
        target = destination / relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, target)
        expected.add(relative)
    if destination.exists():
        for path in destination.rglob('*'):
            if path.is_file() and path.relative_to(destination).as_posix() not in expected:
                path.unlink()


if __name__ == '__main__':
    try:
        main()
    except Exception as error:
        print(type(error).__name__ + ': ' + str(error), file=sys.stderr)
        sys.exit(1)
