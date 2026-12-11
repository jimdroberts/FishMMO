"""Run the SwappinessPlanner assertion harness (pure text rewriting; touches no system file)."""
from pathlib import Path
import shutil
import subprocess
import unittest


class SwappinessPlannerTests(unittest.TestCase):
    @unittest.skipUnless(shutil.which('dotnet'), 'dotnet SDK not on PATH')
    def test_harness_passes(self):
        project = Path(__file__).resolve().parent / 'SwappinessTests'
        result = subprocess.run(['dotnet', 'run', '--project', str(project)], capture_output=True, text=True)
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)
        self.assertIn(' 0 failed', result.stdout)


if __name__ == '__main__':
    unittest.main()
