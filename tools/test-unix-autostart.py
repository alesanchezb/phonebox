"""Exercise generated Unix login configuration without touching real services."""
import os
import pathlib
import plistlib
import subprocess
import sys
import tempfile
import unittest

INSTALL = pathlib.Path(__file__).resolve().parents[1] / 'scripts/install.sh'


ASPNET_10 = ('Microsoft.AspNetCore.App 10.0.5 [/usr/share/dotnet/shared/Microsoft.AspNetCore.App]\n'
             'Microsoft.NETCore.App 10.0.5 [/usr/share/dotnet/shared/Microsoft.NETCore.App]\n')
ONLY_11 = ('Microsoft.AspNetCore.App 11.0.1 [/usr/share/dotnet/shared/Microsoft.AspNetCore.App]\n'
           'Microsoft.NETCore.App 11.0.1 [/usr/share/dotnet/shared/Microsoft.NETCore.App]\n')


class AutostartTests(unittest.TestCase):
    def install(self, os_name, root, runtimes=None, flags=()):
        commands = root / 'bin'
        commands.mkdir()

        def executable(name, program):
            path = commands / name
            path.write_text('#!/bin/sh\n' + program, encoding='utf-8')
            path.chmod(0o755)

        executable('uname', f'case "$1" in -s) echo {os_name};; -m) echo arm64;; esac\n')
        for name in ('pkill', 'codesign', 'systemctl', 'launchctl'):
            executable(name, 'exit 0\n')
        executable('dotnet', """
if [ "$1" = --list-runtimes ]; then printf '%s' "$PHONEBOX_TEST_RUNTIMES"; exit 0; fi
printf '%s\\n' "$*" >> "$PHONEBOX_TEST_DOTNET_CALLS"
while [ "$#" -gt 0 ]; do
  if [ "$1" = -o ]; then shift; output="$1"; fi
  shift
done
mkdir -p "$output"
printf '%s\n' '#!/bin/sh' 'printf "%s\\n" "$PHONEBOX_TEST_INSTALL_DIR"' > "$output/PhoneBoxAgent"
chmod +x "$output/PhoneBoxAgent"
""")
        app = root / ('PhoneBox & extras' if os_name == 'Darwin' else 'PhoneBox 100%')
        env = dict(
            os.environ,
            PATH=str(commands) + os.pathsep + os.environ['PATH'],
            HOME=str(root),
            TMPDIR=str(root),
            DOTNET_ROOT=str(root / 'dotnet & runtime'),
            XDG_DATA_HOME=str(root / 'data directory'),
            XDG_CONFIG_HOME=str(root / 'config directory'),
            PHONEBOX_TEST_INSTALL_DIR=str(app),
            PHONEBOX_TEST_RUNTIMES=ASPNET_10 if runtimes is None else runtimes,
            PHONEBOX_TEST_DOTNET_CALLS=str(root / 'dotnet-calls.txt'),
        )
        bash = sys.argv[1] if len(sys.argv) > 1 else '/bin/bash'
        result = subprocess.run(
            [bash, str(INSTALL), '--autostart', *flags],
            env=env, capture_output=True, text=True, timeout=20,
        )
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        return app, env

    def test_linux_service_quotes_paths_and_preserves_xdg(self):
        with tempfile.TemporaryDirectory(prefix='phonebox ') as tmp:
            root = pathlib.Path(tmp)
            app, env = self.install('Linux', root)
            unit = (root / '.config/systemd/user/phonebox.service').read_text(encoding='utf-8')
            self.assertIn(f'ExecStart="{app / "PhoneBoxAgent"}"'.replace('%', '%%'), unit)
            for name in ('DOTNET_ROOT', 'XDG_DATA_HOME', 'XDG_CONFIG_HOME'):
                self.assertIn(f'Environment="{name}={env[name]}"', unit)

    def published(self, root):
        return [line for line in (root / 'dotnet-calls.txt').read_text(encoding='utf-8').splitlines() if line.startswith('publish ')]

    def test_the_agent_carries_its_own_runtime_only_without_aspnetcore_10(self):
        # a rolling distribution that moved on to .NET 11 still builds the .NET 10 agent, which would then never start
        cases = (('with 10', ASPNET_10, (), 'false'), ('only 11', ONLY_11, (), 'true'), ('none', '', (), 'true'),
                 ('asked', ASPNET_10, ('--self-contained',), 'true'))
        for name, runtimes, flags, contained in cases:
            with self.subTest(name), tempfile.TemporaryDirectory(prefix='phonebox ') as tmp:
                root = pathlib.Path(tmp)
                self.install('Linux', root, runtimes, flags)
                [publish] = self.published(root)
                self.assertIn(f'--self-contained {contained} ', publish)

    def test_a_runtime_the_previous_agent_carried_goes_when_the_computer_has_one(self):
        # left behind, libhostfxr.so next to the agent makes the launcher ignore the computer's runtime
        carried = ('libhostfxr.so', 'libcoreclr.so', 'System.Private.CoreLib.dll', 'Microsoft.AspNetCore.dll', 'createdump')
        for name_, runtimes, gone in (('with 10', ASPNET_10, True), ('only 11', ONLY_11, False)):
            with self.subTest(name_), tempfile.TemporaryDirectory(prefix='phonebox ') as tmp:
                root = pathlib.Path(tmp)
                app = root / 'PhoneBox 100%'
                app.mkdir()
                for name in carried + ('scrcpy-server',):
                    (app / name).write_text('old', encoding='utf-8')
                self.install('Linux', root, runtimes)
                for name in carried:
                    self.assertEqual((app / name).exists(), not gone, name)
                self.assertTrue((app / 'scrcpy-server').exists())     # not the runtime's: kept either way
                self.assertTrue((app / 'PhoneBoxAgent').exists())

    def test_macos_launch_agent_keeps_xml_metacharacters_in_paths(self):
        with tempfile.TemporaryDirectory(prefix='phonebox ') as tmp:
            root = pathlib.Path(tmp)
            app, env = self.install('Darwin', root)
            plist = root / 'Library/LaunchAgents/net.oxog.phonebox.agent.plist'
            with plist.open('rb') as stream:
                config = plistlib.load(stream)
            self.assertEqual(config['ProgramArguments'], [str(app / 'PhoneBoxAgent')])
            self.assertEqual(config['EnvironmentVariables']['DOTNET_ROOT'], env['DOTNET_ROOT'])


if __name__ == '__main__':
    unittest.main(argv=[sys.argv[0]])
