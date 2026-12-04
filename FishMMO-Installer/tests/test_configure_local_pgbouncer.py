"""Run: python3 -m unittest discover -s FishMMO-Installer/tests -v"""
import configparser
import importlib.util
import json
import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

SCRIPT = Path(__file__).resolve().parents[1] / 'scripts/configure-local-pgbouncer.py'
if not SCRIPT.exists():
    SCRIPT = Path(__file__).with_name('configure-local-pgbouncer.py')
spec = importlib.util.spec_from_file_location('configure_local_pgbouncer', SCRIPT)
setup = importlib.util.module_from_spec(spec)
spec.loader.exec_module(setup)


class LocalPgBouncerTests(unittest.TestCase):
    def test_config_keeps_backend_separate_and_auth_file_parseable(self):
        ini, users = setup.config_text('fishmmo', 'SCRAM-SHA-256$test-verifier')
        config = configparser.ConfigParser(interpolation=None)
        config.read_string(ini)
        self.assertEqual(config['pgbouncer']['listen_port'], '6432')
        self.assertIn('port=5432', config['databases']['fishmmo'])
        self.assertNotIn('user=', config['databases']['fishmmo'])
        self.assertNotIn('logfile', config['pgbouncer'])
        self.assertNotIn('pidfile', config['pgbouncer'])
        self.assertEqual(users, '"fishmmo" "SCRAM-SHA-256$test-verifier"\n')

    def test_service_readiness_retries_a_connection_refused_at_startup(self):
        with patch.object(setup, 'query', side_effect=[RuntimeError('not ready'), None]) as query, \
             patch.object(setup.time, 'sleep') as sleep:
            setup.wait_for_pool({})
            self.assertEqual(query.call_count, 2)
            sleep.assert_called_once_with(0.25)

    def test_service_readiness_stops_after_repeated_failure(self):
        with patch.object(setup, 'query', side_effect=RuntimeError('not ready')) as query, \
             patch.object(setup.time, 'sleep'):
            with self.assertRaises(RuntimeError):
                setup.wait_for_pool({})
            self.assertEqual(query.call_count, 20)

    def test_missing_scram_verifier_is_rejected(self):
        for value in ('', 'md5bad', 'SCRAM-SHA-256$invalid\nline', 'SCRAM-SHA-256$invalid"quote'):
            with self.subTest(value=value), self.assertRaises(RuntimeError):
                setup.config_text('fishmmo', value)

    def test_plaintext_scram_fallback_escapes_quotes_and_rejects_line_breaks(self):
        _, users = setup.config_text('fishmmo', 'test-"quoted"-password', is_verifier=False)
        self.assertEqual(users, '\"fishmmo\" \"test-\"\"quoted\"\"-password\"\n')
        with self.assertRaises(RuntimeError):
            setup.config_text('fishmmo', 'bad\npassword', is_verifier=False)

    def test_runtime_update_retains_other_settings_and_is_repeatable(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            path = root / 'appsettings.json'
            original = {'WebServer': {'HttpPort': 8080}, 'Npgsql': {'Database': 'fishmmo', 'Schema': 'game', 'Port': '5432'},
                        'ConnectionStrings': {'NpgsqlConnection': 'Host=localhost;Port=5432;Database=fishmmo;'}}
            path.write_text(json.dumps(original))
            backups = root / 'backups'
            setup.update_runtime(path, backups)
            first = path.read_bytes()
            setup.update_runtime(path, backups)
            self.assertEqual(path.read_bytes(), first)
            result = json.loads(first)
            self.assertEqual(result['Npgsql']['Port'], '6432')
            self.assertEqual(result['Npgsql']['Schema'], 'game')
            self.assertEqual(result['WebServer'], original['WebServer'])
            self.assertIn('Port=6432;', result['ConnectionStrings']['NpgsqlConnection'])
            self.assertEqual(json.loads((backups / path.relative_to(path.anchor)).read_text()), original)
            self.assertFalse(path.with_name(path.name + '.pre-pgbouncer.bak').exists())

    def test_failed_service_test_restores_original_files_and_does_not_switch_runtimes(self):
        credentials = {'FISHMMO_DB_USERNAME': 'fishmmo', 'FISHMMO_DB_PASSWORD': 'fixture-only'}
        stat = type('Stat', (), {'st_mode': 0o640, 'st_uid': 1, 'st_gid': 2})()
        account = type('Account', (), {'pw_uid': 3, 'pw_gid': 4})()
        result = type('Result', (), {'returncode': 0, 'stdout': 'SCRAM-SHA-256$fixture'})()
        with patch.object(setup.os, 'geteuid', return_value=0), \
             patch.object(setup, 'read_secrets', return_value=credentials), \
             patch.object(setup, 'query'), \
             patch.object(setup, 'wait_for_pool', side_effect=RuntimeError('test connection failed')), \
             patch.object(setup, 'runtime_paths', return_value=[]), \
             patch.object(setup.subprocess, 'run', return_value=result), \
             patch.object(setup.pwd, 'getpwnam', return_value=account), \
             patch.object(setup.Path, 'exists', return_value=True), \
             patch.object(setup.Path, 'read_bytes', return_value=b'original config'), \
             patch.object(setup.Path, 'stat', return_value=stat), \
             patch.object(setup, 'atomic_write') as write, \
             patch.object(setup, 'update_runtime') as update:
            with self.assertRaisesRegex(RuntimeError, 'test connection failed'):
                setup.apply(Path('/fixture'))
            update.assert_not_called()
            self.assertEqual(write.call_count, 4)
            self.assertEqual(write.call_args_list[-1].args[1], 'original config')

    def test_discord_bot_is_never_moved_onto_the_pool(self):
        # Its verification listener holds a LISTEN, which transaction pooling drops.
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)
            built = repo / 'Builds/FishMMO-DiscordBot/Release/net8.0/appsettings.json'
            built.parent.mkdir(parents=True)
            built.write_text('{}')
            paths = setup.runtime_paths(repo)
            self.assertFalse([p for p in paths if 'DiscordBot' in str(p)])
            self.assertIn(repo / 'FishMMO-Setup/Development/appsettings.json', paths)


if __name__ == '__main__':
    unittest.main()
