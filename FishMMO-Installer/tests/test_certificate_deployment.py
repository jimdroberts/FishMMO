"""Exercise the actual generated renewal hook with disposable OpenSSL certificates, without root."""
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest


class CertificateDeploymentTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.build = tempfile.TemporaryDirectory(prefix='fishmmo-certificate-tests-')
        cls.project = Path(cls.build.name)
        source = Path(__file__).resolve().parents[1] / 'FishMMO-Installer/GameServerCertificateInstaller.cs'
        if not source.exists():  # Allow validation of a staged change before installation.
            source = Path(__file__).with_name('GameServerCertificateInstaller.cs')
        shutil.copy(source, cls.project / source.name)
        (cls.project / 'HookTests.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
<PropertyGroup><TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable></PropertyGroup></Project>''')
        (cls.project / 'Program.cs').write_text('''
using FishMMO.Installer;
File.WriteAllText(args[1], GameServerCertificateInstaller.GenerateHook(args[0], args[2], args[3]));
namespace FishMMO.Logging {
 public static class Log { public static Task Info(string a,string b)=>Task.CompletedTask;
 public static Task Error(string a,string b)=>Task.CompletedTask; }
}
namespace FishMMO.Installer {
 public static class InstallerProcessHelper {
 public static string? PromptForInput(string s)=>throw new NotSupportedException();
 public static (string,string) GetShellCommand()=>throw new NotSupportedException();
 public static Task<bool> RunShellCommandAsync(string a,string b,string c,string d)=>throw new NotSupportedException(); }
 public static class LinuxConfigHardeningHelper {
 public static Task<bool> SudoInstallAsync(string a,string b,string c,string d,string e)=>throw new NotSupportedException(); }
}
''')
        subprocess.run(['dotnet', 'build', str(cls.project / 'HookTests.csproj'), '--nologo', '-v:q', '-p:NuGetAudit=false'], check=True)
        cls.dll = cls.project / 'bin/Debug/net8.0/HookTests.dll'

    @classmethod
    def tearDownClass(cls):
        cls.build.cleanup()

    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="fishmmo-cert-'quoted-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.lineage = self.root / 'lineage'
        self.destination = self.root / 'certs'
        self.lineage.mkdir()
        self.destination.mkdir(mode=0o750)
        self.hook = self.root / 'deploy.sh'
        import grp
        group = grp.getgrgid(os.getgid()).gr_name
        subprocess.run(['dotnet', str(self.dll), str(self.lineage), str(self.hook), str(self.destination), group], check=True)
        # Renewal tests must not interact with the host's nginx service.
        tools = self.root / 'tools'
        tools.mkdir()
        (tools / 'systemctl').write_text('#!/bin/sh\nexit 3\n')
        (tools / 'systemctl').chmod(0o755)
        self.env = dict(os.environ, PATH=str(tools) + ':' + os.environ['PATH'])
        self.env.pop('RENEWED_LINEAGE', None)
        self.make_certificate()

    def make_certificate(self):
        subprocess.run(['openssl', 'req', '-x509', '-newkey', 'ec', '-pkeyopt', 'ec_paramgen_curve:P-256',
                        '-nodes', '-days', '2', '-subj', '/CN=localhost',
                        '-keyout', str(self.lineage / 'privkey.pem'), '-out', str(self.lineage / 'fullchain.pem')],
                       check=True, capture_output=True)

    def run_hook(self, **extra):
        return subprocess.run(['bash', str(self.hook)], env=dict(self.env, **extra), capture_output=True, text=True)

    def test_deploy_and_renew_pair_with_restricted_permissions(self):
        self.assertEqual(self.run_hook().returncode, 0)
        previous = (self.destination / 'current').readlink()
        first_key = (self.destination / 'privkey.pem').read_bytes()
        self.make_certificate()
        result = self.run_hook(RENEWED_LINEAGE=str(self.lineage))
        self.assertEqual(result.returncode, 0, result.stderr)
        self.assertNotEqual((self.destination / 'current').readlink(), previous)
        self.assertEqual((self.destination / previous / 'privkey.pem').read_bytes(), first_key)
        for name in ('fullchain.pem', 'privkey.pem'):
            f = self.destination / name
            self.assertEqual(f.read_bytes(), (self.lineage / name).read_bytes())
            self.assertEqual(f.stat().st_mode & 0o777, 0o640)
        self.assertEqual((self.destination / 'current').stat().st_mode & 0o777, 0o750)

    def read_pfx(self, *what):
        return subprocess.run(['openssl', 'pkcs12', '-in', str(self.destination / 'fishmmo.pfx'), '-passin', 'pass:', '-nodes', *what],
                              check=True, capture_output=True).stdout

    def assert_pfx_is_the_pair(self):
        """The file the game servers read holds the deployed certificate and its key, opens without a password, and is as private."""
        wanted = subprocess.run(['openssl', 'x509', '-in', str(self.lineage / 'fullchain.pem'), '-noout', '-fingerprint', '-sha256'],
                                check=True, capture_output=True).stdout
        found = subprocess.run(['openssl', 'x509', '-noout', '-fingerprint', '-sha256'], input=self.read_pfx('-nokeys'),
                               check=True, capture_output=True).stdout
        self.assertEqual(found, wanted)
        public = ['openssl', 'pkey', '-pubout']
        self.assertEqual(subprocess.run(public, input=self.read_pfx('-nocerts'), check=True, capture_output=True).stdout,
                         subprocess.run(public, input=(self.lineage / 'privkey.pem').read_bytes(), check=True, capture_output=True).stdout)
        self.assertEqual((self.destination / 'fishmmo.pfx').stat().st_mode & 0o777, 0o640)

    def test_server_file_is_made_on_install_and_on_renewal(self):
        self.assertEqual(self.run_hook().returncode, 0)
        self.assert_pfx_is_the_pair()
        first = (self.destination / 'fishmmo.pfx').read_bytes()
        self.make_certificate()
        self.assertEqual(self.run_hook(RENEWED_LINEAGE=str(self.lineage)).returncode, 0)
        self.assert_pfx_is_the_pair()
        self.assertNotEqual((self.destination / 'fishmmo.pfx').read_bytes(), first)
        self.assertEqual(str((self.destination / 'fishmmo.pfx').readlink()), 'current/fishmmo.pfx')

    def test_server_file_made_by_hand_is_kept(self):
        (self.destination / 'fishmmo.pfx').write_bytes(b'made by hand')
        self.assertEqual(self.run_hook().returncode, 0)
        self.assertEqual((self.destination / 'fishmmo.pfx.manual').read_bytes(), b'made by hand')
        self.assert_pfx_is_the_pair()

    def test_nginx_reload_on_matching_renewal_only(self):
        tools = self.root / 'tools'
        calls = self.root / 'nginx-calls'
        (tools / 'systemctl').write_text('#!/bin/sh\necho "systemctl $*" >> "$FISHMMO_TEST_CALLS"\nexit 0\n')
        (tools / 'nginx').write_text('#!/bin/sh\necho "nginx $*" >> "$FISHMMO_TEST_CALLS"\nexit 0\n')
        (tools / 'nginx').chmod(0o755)
        self.env['FISHMMO_TEST_CALLS'] = str(calls)
        self.assertEqual(self.run_hook().returncode, 0)
        self.assertFalse(calls.exists())
        self.assertEqual(self.run_hook(RENEWED_LINEAGE=str(self.lineage)).returncode, 0)
        self.assertIn('nginx -t', calls.read_text())
        self.assertIn('systemctl reload nginx', calls.read_text())

    def test_unrelated_renewal_is_ignored(self):
        self.assertEqual(self.run_hook(RENEWED_LINEAGE='/another/lineage').returncode, 0)
        self.assertFalse((self.destination / 'current').exists())

    def test_mismatched_key_preserves_previous_pair(self):
        self.assertEqual(self.run_hook().returncode, 0)
        previous = (self.destination / 'current').readlink()
        certificate = (self.lineage / 'fullchain.pem').read_bytes()
        self.make_certificate()
        (self.lineage / 'fullchain.pem').write_bytes(certificate)
        self.assertNotEqual(self.run_hook().returncode, 0)
        self.assertEqual((self.destination / 'current').readlink(), previous)

    def test_missing_certificate_preserves_previous_pair(self):
        self.assertEqual(self.run_hook().returncode, 0)
        previous = (self.destination / 'current').readlink()
        (self.lineage / 'fullchain.pem').unlink()
        self.assertNotEqual(self.run_hook().returncode, 0)
        self.assertEqual((self.destination / 'current').readlink(), previous)


if __name__ == '__main__':
    unittest.main()
