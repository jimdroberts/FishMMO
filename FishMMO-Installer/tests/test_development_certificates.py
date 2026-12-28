"""Validate real dev-certificate generation without sudo or system trust changes."""
from pathlib import Path
import datetime
import hashlib
import os
import ssl
import subprocess
import tempfile
import unittest


class DevelopmentCertificateTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory(prefix="fishmmo-dev-cert-'test-")
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.script = Path(__file__).resolve().parents[1] / 'FishMMO-Installer/Resources/InstallDevelopmentCertificates.sh'
        if not self.script.exists():
            self.script = Path(__file__).with_name('Resources') / 'InstallDevelopmentCertificates.sh'

    def generate(self):
        return subprocess.run(['bash', str(self.script), '--generate-only', str(self.root)], capture_output=True, text=True)

    def openssl(self, *args):
        return subprocess.run(['openssl', *map(str, args)], check=True, capture_output=True, text=True).stdout

    def test_valid_chain_names_key_type_lifetime_and_fingerprint(self):
        result = self.generate()
        self.assertEqual(result.returncode, 0, result.stderr)
        leaf = self.root / 'certs/current/leaf.pem'
        ca = self.root / 'ca/ca.pem'
        for flag, name in [('-verify_hostname', 'localhost'), ('-verify_ip', '127.0.0.1'), ('-verify_ip', '::1')]:
            self.openssl('verify', '-CAfile', ca, '-purpose', 'sslserver', flag, name, leaf)
        text = self.openssl('x509', '-in', leaf, '-noout', '-text')
        self.assertIn('prime256v1', text)
        dates = self.openssl('x509', '-in', leaf, '-noout', '-dates').splitlines()
        start, end = [datetime.datetime.strptime(line.split('=', 1)[1], '%b %d %H:%M:%S %Y %Z') for line in dates]
        self.assertEqual(end - start, datetime.timedelta(days=13))
        digest = hashlib.sha256(ssl.PEM_cert_to_DER_cert(leaf.read_text())).hexdigest().upper()
        self.assertEqual((self.root / 'certs/server-certificate.sha256').read_text().strip(), digest)
        for key in [self.root / 'ca/privkey.pem', self.root / 'certs/privkey.pem']:
            self.assertEqual(key.stat().st_mode & 0o007, 0)
        self.assertEqual((self.root / 'ca/privkey.pem').stat().st_mode & 0o777, 0o600)
        self.assertEqual((self.root / 'certs/privkey.pem').stat().st_mode & 0o777, 0o640)
        server_file = self.root / 'certs/fishmmo.pfx'
        self.assertEqual(server_file.stat().st_mode & 0o777, 0o640)
        inside = self.openssl('pkcs12', '-in', server_file, '-passin', 'pass:', '-nodes', '-clcerts', '-nokeys')
        self.assertEqual(ssl.PEM_cert_to_DER_cert(inside[inside.index('-----BEGIN'):]), ssl.PEM_cert_to_DER_cert(leaf.read_text()))
        self.assertIn('PRIVATE KEY', self.openssl('pkcs12', '-in', server_file, '-passin', 'pass:', '-nodes', '-nocerts'))

    def test_rotation_reuses_ca_and_keeps_previous_leaf(self):
        self.assertEqual(self.generate().returncode, 0)
        ca = (self.root / 'ca/ca.pem').read_bytes()
        old = (self.root / 'certs/current').readlink()
        fingerprint = (self.root / 'certs/server-certificate.sha256').read_bytes()
        self.assertEqual(self.generate().returncode, 0)
        self.assertEqual((self.root / 'ca/ca.pem').read_bytes(), ca)
        self.assertNotEqual((self.root / 'certs/current').readlink(), old)
        self.assertTrue((self.root / 'certs' / old / 'privkey.pem').exists())
        self.assertNotEqual((self.root / 'certs/server-certificate.sha256').read_bytes(), fingerprint)

    def test_existing_unmanaged_certificate_is_preserved(self):
        certs = self.root / 'certs'
        certs.mkdir()
        (certs / 'fullchain.pem').write_text('existing-production-certificate')
        self.assertNotEqual(self.generate().returncode, 0)
        self.assertEqual((certs / 'fullchain.pem').read_text(), 'existing-production-certificate')
        self.assertFalse((self.root / 'ca').exists())

    def test_invalid_ca_preserves_previous_pair(self):
        self.assertEqual(self.generate().returncode, 0)
        old = (self.root / 'certs/current').readlink()
        (self.root / 'ca/privkey.pem').write_text('invalid')
        self.assertNotEqual(self.generate().returncode, 0)
        self.assertEqual((self.root / 'certs/current').readlink(), old)

    def test_generate_only_cannot_install_trust(self):
        result = subprocess.run(['bash', str(self.script), '--generate-only', str(self.root), '--trust'], capture_output=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertFalse((self.root / 'ca').exists())


if __name__ == '__main__':
    unittest.main()
